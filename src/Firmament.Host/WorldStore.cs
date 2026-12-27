using System.Text.Json;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

public enum ClockMode { Running = 0, Paused = 1, Suspended = 2 }

// One connection owns the save for the lifetime of the host. Each checkpoint
// includes the whole causal state, but only this hour's incidents are appended.
public sealed partial class WorldStore : IDisposable
{
    // Derived observer fields such as the season are reconstructed from the rules and hour.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Strict) { IgnoreReadOnlyProperties = true };
    private JsonSerializerOptions format = Facts;
    internal const int Week = 7 * 24;
    private bool weekly;
    private Snapshot? extinct;
    private readonly SqliteConnection db;
    private bool journalReady;
    private int hour = -1;
    private long eventCount;
    internal IncidentArchive? Archive { get; init; }
    internal StorageBudget? Budget { get; init; }

    internal long CacheBytes { get; set; }
    internal (long Count, IReadOnlyList<Incident> Events)? RecoveredTrail { get; set; }

    internal StorageStatus Storage(long extra = 0) =>
        Budget?.Check(db.DataSource, checked((Archive?.DiskBytes ?? 0) + CacheBytes + extra)) ?? default;

    internal void RequireStorage(long extra = 0)
    {
        if (Storage(extra) is { Pause: true } status) throw new IOException(status.Message);
    }

    internal static void ValidateName(string? name)
    {
        if (name is not { Length: >= 1 and <= 48 } || !char.IsAsciiLetterOrDigit(name[0]) ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ArgumentException("Use a save name of 1–48 letters, digits or hyphens, starting with a letter or digit.");
    }

    internal static string DataDirectory()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!Path.IsPathFullyQualified(local)) throw new IOException("Local application data is unavailable.");
        return Path.Combine(local, "The Firmament");
    }

    public static string NamedPath(string? name, bool create)
    {
        ValidateName(name);
        string root = Path.Combine(DataDirectory(), "Worlds");
        if (create) Directory.CreateDirectory(root);
        string path = Path.Combine(root, $"world-{name!.ToLowerInvariant()}.sqlite3");
        if (new FileInfo(path).LinkTarget != null)
            throw new IOException("The world file must not be a symbolic link.");
        if (!create && !File.Exists(path)) throw new FileNotFoundException($"No saved world at {path}.");
        return path;
    }

    public WorldStore(string path, bool create)
    {
        if (create) File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None).Dispose();
        db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString());
        try
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                PRAGMA trusted_schema = OFF;
                PRAGMA synchronous = FULL;
                PRAGMA locking_mode = EXCLUSIVE;
                BEGIN EXCLUSIVE;
                COMMIT;
                """;
            command.ExecuteNonQuery();
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Keyframes?.Dispose();
        journalHash?.Dispose();
        db.Dispose();
    }

    private SqliteTransaction BeginWrite()
    {
        // WAL is persistent. Wait for the first write so inspecting an older
        // save (including one that fails validation) doesn't change its mode.
        if (!journalReady)
        {
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA journal_mode = WAL";
            if (command.ExecuteScalar() is not "wal")
                throw new IOException("SQLite could not enable the write-ahead log for this save.");
            journalReady = true;
        }
        return db.BeginTransaction();
    }

    private void CreateSchema(SqliteTransaction transaction, bool ages)
    {
        Execute(transaction, keyed ? "PRAGMA user_version = 5" : compressed ? "PRAGMA user_version = 4" : weekly ? "PRAGMA user_version = 3" :
            format == Facts ? "PRAGMA user_version = 2" : "PRAGMA user_version = 1");
        // Keep the large blob on separate pages so advancing the clock never rewrites it.
        Execute(transaction, weekly ? """
            CREATE TABLE checkpoint (
                id INTEGER PRIMARY KEY CHECK (id = 1), world_id TEXT NOT NULL,
                hour INTEGER NOT NULL, event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
            ) STRICT;
            CREATE TABLE weekly_state (id INTEGER PRIMARY KEY CHECK (id = 1), state BLOB NOT NULL) STRICT;
            """ : """
            CREATE TABLE checkpoint (
                id INTEGER PRIMARY KEY CHECK (id = 1), world_id TEXT NOT NULL,
                state BLOB NOT NULL, event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
            ) STRICT;
            """);
        Execute(transaction, compressed ? """
            CREATE TABLE history (
                hour INTEGER NOT NULL CHECK (hour >= 0), part INTEGER NOT NULL, size INTEGER NOT NULL, events BLOB NOT NULL,
                PRIMARY KEY (hour, part)
            ) STRICT;
            CREATE TABLE state_parts (
                hour INTEGER NOT NULL, part INTEGER NOT NULL, size INTEGER NOT NULL, state BLOB NOT NULL,
                PRIMARY KEY (hour, part)
            ) STRICT;
            """ : "CREATE TABLE history (hour INTEGER PRIMARY KEY, events BLOB NOT NULL) STRICT;");
        Execute(transaction, """
            CREATE TABLE inputs (id INTEGER PRIMARY KEY, hour INTEGER NOT NULL, mode INTEGER NOT NULL) STRICT;
            """);
        if (keyed) Execute(transaction, KeyframeTable);
        if (ages)
            Execute(transaction, """
                CREATE TABLE age_checkpoints (
                    hour INTEGER PRIMARY KEY, founded INTEGER NOT NULL, state BLOB NOT NULL,
                    event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
                ) STRICT;
                """);
    }

    public void Initialize(Snapshot start, ClockMode mode) => Initialize(start, mode, legacy: false);

    internal void Initialize(Snapshot start, ClockMode mode, bool legacy, bool weekly = false, bool compressed = false,
        bool keyed = false)
    {
        if (start.Tick != 0) throw new ArgumentException("A new world must start at hour zero.");
        this.keyed = keyed;
        compressed |= keyed;
        if (keyed)
        {
            Keyframes!.Prepare();
            Keyframes.RemoveUnrecorded([]);
            Archive!.OpenLog(Keyframes.LogPath, 0, null);
            start.History!.HostKeepsPoints = true;
            ring.Seed(start.IncidentCount, start.Events);
            RestartJournalHash();
        }
        this.compressed = compressed;
        weekly |= compressed;
        if (legacy && weekly) throw new ArgumentException("Weekly checkpoints require numeric actions.");
        Archive?.Bind(start.History, RequireStorage);
        this.weekly = weekly;
        format = legacy ? Json : Facts;
        using var transaction = BeginWrite();
        CreateSchema(transaction, start.Level.HasAges);
        Execute(transaction, "INSERT INTO inputs VALUES (1, 0, $mode)", ("$mode", (int)mode));
        InsertCheckpoint(transaction, Guid.NewGuid().ToString("D"), 0, 0, 1, null);
        Commit(transaction, start);
    }

    private void InsertCheckpoint(SqliteTransaction transaction, string identity, int tick, long count, long cursor, Snapshot? state)
    {
        Execute(transaction, "INSERT INTO checkpoint VALUES (1, $world, $value, $count, $cursor)",
            ("$world", identity), ("$value", weekly ? tick : state == null ? Array.Empty<byte>() : Checkpoint(state)),
            ("$count", count), ("$cursor", cursor));
        if (weekly)
        {
            Execute(transaction, "INSERT INTO weekly_state VALUES (1, zeroblob(0))");
            if (state != null) WriteWeeklyState(transaction, state);
        }
    }

    private void WriteWeeklyState(SqliteTransaction transaction, Snapshot state)
    {
        if (compressed)
        {
            Execute(transaction, "DELETE FROM state_parts WHERE hour = $slot", ("$slot", Current));
            WriteBlocks(transaction, Current, state with { Events = [] }, history: false);
            if (Execute(transaction, "UPDATE weekly_state SET state = $header WHERE id = 1",
                ("$header", StartingConditions(state, omitLabels: keyed))) != 1)
                throw new IOException("Could not store the checkpoint header.");
            return;
        }

        // SQLite needs the final length before opening a writable blob. Stage the
        // projection once, then fill the reserved bytes inside this hour's transaction.
        using var staged = TemporaryStorage.Open();
        JsonSerializer.Serialize(staged, state with { Events = [] }, format);
        staged.Position = 0;
        if (Execute(transaction, "UPDATE weekly_state SET state = zeroblob($size) WHERE id = 1",
            ("$size", staged.Length)) != 1)
            throw new IOException("Could not reserve the weekly checkpoint.");
        using var blob = new SqliteBlob(db, "weekly_state", "state", 1, readOnly: false);
        staged.CopyTo(blob);
        if (blob.Position != staged.Length) throw new IOException("Incomplete weekly checkpoint.");
    }

    private byte[] Checkpoint(Snapshot state) =>
        JsonSerializer.SerializeToUtf8Bytes(state with { Events = [] }, format);

    internal Snapshot Save(World world, Snapshot? captured = null) => Save(world, captured, out _);

    internal Snapshot Save(World world, Snapshot? captured, out Incident[]? committed)
    {
        int last = hour;
        var batch = keyed ? CaptureBatch(world) : null;
        Archive?.Trim(world);
        // The shortcut predates trimming. Publish the new page boundaries
        // and the live history index with the same detached state.
        var next = captured == null ? world.Observe() :
            captured with { Events = world.ReadJournal().Events, History = world.History };
        using (var transaction = BeginWrite()) Commit(transaction, next, batch);
        // The hour is durable. Its keyframe can take as long as it needs.
        if (keyed && (next.Tick % Week == 0 || next.Tick != last + 1)) OfferKeyframe(world);
        committed = batch;
        return next;
    }

    private Incident[]? CaptureBatch(World world)
    {
        var events = world.ReadJournal().Events;
        // Snapshot-only saves can leave the ring behind. Keep independent cursors
        // for those saves and never materialize an already paged backlog.
        if (ring.Count != eventCount || events is PagedJournal journal && eventCount < journal.Archived)
        {
            world.VisitSince(ring.Count, ring.Add);
            return null;
        }
        var batch = PagedJournal.Since(events, eventCount).ToArray();
        foreach (var incident in batch) ring.Add(incident);
        return batch;
    }

    public void Save(Snapshot next)
    {
        using var transaction = BeginWrite();
        Commit(transaction, next);
    }

    private void Commit(SqliteTransaction transaction, Snapshot next, Incident[]? batch = null)
    {
        if (next.IncidentCount < eventCount)
            throw new InvalidOperationException("The checkpoint cannot drop recorded incidents.");
        bool founding = next.Tick != hour + 1;
        if (founding)
        {
            if (!next.Level.HasAges || next.NewAges?.LastOrDefault() is not { } age ||
                age.RequestedAt != hour || age.FoundedAt != next.Tick || next.Tick <= hour)
                throw new InvalidOperationException("The checkpoint must follow the last committed hour.");

            // Retain the previous checkpoint and both journal cursors in the same
            // transaction as the founding. History through the old hour stays put.
            if (weekly && extinct?.Tick != hour)
                throw new InvalidOperationException("Missing the last extinct hour before founding.");
            if (Execute(transaction, weekly ? """
                INSERT INTO age_checkpoints
                SELECT $hour, $founded, $before, event_count, input_id FROM checkpoint WHERE id = 1;
                """ : """
                INSERT INTO age_checkpoints
                SELECT $hour, $founded, state, event_count, input_id FROM checkpoint WHERE id = 1;
                """, ("$hour", hour), ("$founded", next.Tick), ("$before", weekly ? StoreAge(transaction, extinct!) : Array.Empty<byte>())) != 1)
                throw new IOException("Could not archive the extinct age.");
        }
        WriteHistory(transaction, next.Tick, batch ?? next.IncidentsFrom(eventCount));
        int written = Execute(transaction, weekly
            ? "UPDATE checkpoint SET hour = $value, event_count = $count WHERE id = 1"
            : "UPDATE checkpoint SET state = $value, event_count = $count WHERE id = 1",
            ("$value", weekly ? next.Tick : Checkpoint(next)), ("$count", next.IncidentCount));
        if (written != 1) throw new IOException("Could not commit both history and checkpoint.");
        bool due = founding || next.Tick % Week == 0;
        // Format 5 keeps just the starting state here. Its keyframes hold the rest.
        if (weekly && due && (!keyed || founding || next.Tick == 0)) WriteWeeklyState(transaction, next);
        var receipt = keyed ? Keyframes!.Take(wait: due) : null;
        if (receipt != null) InsertReceipt(transaction, receipt);
        transaction.Commit();
        extinct = weekly && next.ExtinctAt != null ? next : null;
        hour = next.Tick;
        eventCount = next.IncidentCount;
        if (founding) agesHash = baseHash = null;
        if (receipt != null) Received(receipt);
    }

    public void Record(ClockMode mode)
    {
        using var transaction = BeginWrite();
        int written = Execute(transaction, """
            INSERT INTO inputs (hour, mode) VALUES ($hour, $mode);
            UPDATE checkpoint SET input_id = last_insert_rowid() WHERE id = 1;
            """, ("$hour", hour), ("$mode", (int)mode));
        if (written != 2) throw new IOException("Could not commit the clock input and cursor.");
        transaction.Commit();
    }

    private int Execute(SqliteTransaction transaction, string sql, params (string Key, object Value)[] args)
    {
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (key, value) in args) command.Parameters.AddWithValue(key, value);
        return command.ExecuteNonQuery();
    }
}
