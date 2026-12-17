using System.Text.Json;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

public enum ClockMode { Running = 0, Paused = 1, Suspended = 2 }

// One connection owns the save for the lifetime of the host. Each checkpoint
// includes the whole causal state, but only this hour's incidents are appended.
public sealed class WorldStore : IDisposable
{
    // Derived observer fields such as the season are reconstructed from the rules and hour.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Strict) { IgnoreReadOnlyProperties = true };
    private readonly SqliteConnection db;
    private bool journalReady;
    private int hour = -1;
    private int eventCount;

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

    public void Dispose() => db.Dispose();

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

    public void Initialize(Snapshot start, ClockMode mode)
    {
        if (start.Tick != 0) throw new ArgumentException("A new world must start at hour zero.");
        using var transaction = BeginWrite();
        Execute(transaction, """
            PRAGMA user_version = 1;
            CREATE TABLE checkpoint (
                id INTEGER PRIMARY KEY CHECK (id = 1), world_id TEXT NOT NULL,
                state BLOB NOT NULL, event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
            ) STRICT;
            CREATE TABLE history (hour INTEGER PRIMARY KEY, events BLOB NOT NULL) STRICT;
            CREATE TABLE inputs (id INTEGER PRIMARY KEY, hour INTEGER NOT NULL, mode INTEGER NOT NULL) STRICT;
            INSERT INTO inputs VALUES (1, 0, $mode);
            INSERT INTO checkpoint VALUES (1, $world, X'', 0, 1);
            """, ("$mode", (int)mode), ("$world", Guid.NewGuid().ToString("D")));
        if (Frontier.HasAges(start.Rules))
            Execute(transaction, """
                CREATE TABLE age_checkpoints (
                    hour INTEGER PRIMARY KEY, founded INTEGER NOT NULL, state BLOB NOT NULL,
                    event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
                ) STRICT;
                """);
        Commit(transaction, start);
    }

    public void Save(Snapshot next)
    {
        using var transaction = BeginWrite();
        Commit(transaction, next);
    }

    private void Commit(SqliteTransaction transaction, Snapshot next)
    {
        if (next.Events.Length < eventCount)
            throw new InvalidOperationException("The checkpoint cannot drop recorded incidents.");
        if (next.Tick != hour + 1)
        {
            if (!Frontier.HasAges(next.Rules) || next.NewAges?.LastOrDefault() is not { } age ||
                age.RequestedAt != hour || age.FoundedAt != next.Tick || next.Tick <= hour)
                throw new InvalidOperationException("The checkpoint must follow the last committed hour.");

            // Retain the previous checkpoint and both journal cursors in the same
            // transaction as the founding. History through the old hour stays put.
            if (Execute(transaction, """
                INSERT INTO age_checkpoints
                SELECT $hour, $founded, state, event_count, input_id FROM checkpoint WHERE id = 1;
                """, ("$hour", hour), ("$founded", next.Tick)) != 1)
                throw new IOException("Could not archive the extinct age.");
        }
        byte[] state = JsonSerializer.SerializeToUtf8Bytes(next with { Events = [] }, Json);
        byte[] batch = JsonSerializer.SerializeToUtf8Bytes(next.Events[eventCount..], Json);
        int written = Execute(transaction, """
            INSERT INTO history VALUES ($hour, $events);
            UPDATE checkpoint SET state = $state, event_count = $count WHERE id = 1;
            """, ("$hour", next.Tick), ("$events", batch), ("$state", state), ("$count", next.Events.Length));
        if (written != 2) throw new IOException("Could not commit both history and checkpoint.");
        transaction.Commit();
        hour = next.Tick;
        eventCount = next.Events.Length;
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

    public (World World, ClockMode Mode) Load()
    {
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        if (command.ExecuteScalar() is not 1L)
            throw new InvalidDataException("Missing or unsupported save format. Expected version 1.");
        command.CommandText = "PRAGMA quick_check";
        if (command.ExecuteScalar() is not "ok")
            throw new InvalidDataException("SQLite integrity check failed.");

        command.CommandText = "SELECT world_id, state, event_count, input_id FROM checkpoint WHERE id = 1";
        Snapshot state;
        long cursor;
        long count;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || !Guid.TryParseExact(reader.GetString(0), "D", out _))
                throw new InvalidDataException("Missing checkpoint or world identity.");
            state = JsonSerializer.Deserialize<Snapshot>((byte[])reader[1], Json)
                ?? throw new InvalidDataException("Empty checkpoint.");
            count = reader.GetInt64(2);
            cursor = reader.GetInt64(3);
            if (state.Events.Length != 0 || state.Tick < 0 || count < 0 || cursor < 1)
                throw new InvalidDataException("Invalid checkpoint metadata.");
        }

        var ages = state.NewAges ?? [];
        if (!Frontier.HasAges(state.Rules) && state.NewAges != null)
            throw new InvalidDataException("Unexpected new age journal.");
        if (Frontier.HasAges(state.Rules))
        {
            command.CommandText = "SELECT hour, founded FROM age_checkpoints ORDER BY hour";
            using var reader = command.ExecuteReader();
            foreach (var age in ages)
                if (age == null || !reader.Read() || reader.GetInt64(0) != age.RequestedAt ||
                    reader.GetInt64(1) != age.FoundedAt)
                    throw new InvalidDataException("Missing or inconsistent pre-founding checkpoint.");
            if (reader.Read()) throw new InvalidDataException("Unexpected pre-founding checkpoint.");
        }

        var history = new List<Incident>();
        command.CommandText = "SELECT hour, events FROM history ORDER BY hour";
        using (var reader = command.ExecuteReader())
        {
            int expected = 0;
            int transition = 0;
            while (reader.Read())
            {
                // One batch spans an empty interval, including any camp spoilage
                // at its actual hour. All ordinary hours still require their own row.
                int first = expected;
                if (transition < ages.Length && ages[transition].RequestedAt == expected - 1)
                    expected = ages[transition++].FoundedAt;
                if (reader.GetInt64(0) != expected || expected > state.Tick)
                    throw new InvalidDataException($"Unexpected history at hour {expected}.");
                var batch = JsonSerializer.Deserialize<Incident[]>((byte[])reader[1], Json);
                if (batch is null || batch.Any(e => e is null || e.Tick < first || e.Tick > expected))
                    throw new InvalidDataException($"Invalid incidents at hour {expected}.");
                history.AddRange(batch);
                expected++;
            }
            if (transition != ages.Length || expected - 1 != state.Tick || history.Count != count)
                throw new InvalidDataException("Missing history at the checkpoint.");
        }

        var mode = ClockMode.Paused;
        command.CommandText = "SELECT id, hour, mode FROM inputs ORDER BY id";
        using (var reader = command.ExecuteReader())
        {
            long lastId = 0;
            long lastHour = 0;
            while (reader.Read())
            {
                long tick = reader.GetInt64(1);
                long value = reader.GetInt64(2);
                if (reader.GetInt64(0) != ++lastId || tick < lastHour || tick > state.Tick ||
                    ages.Any(a => tick > a.RequestedAt && tick < a.FoundedAt) ||
                    (lastId == 1 && tick != 0) || value is < 0 or > 2)
                    throw new InvalidDataException($"Invalid clock input {lastId}.");
                mode = (ClockMode)value;
                lastHour = tick;
            }
            if (lastId != cursor) throw new InvalidDataException("Incomplete clock journal.");
        }
        var world = World.Restore(state with { Events = [.. history] });
        hour = state.Tick;
        eventCount = history.Count;
        return (world, mode);
    }
}
