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

    private void CreateSchema(SqliteTransaction transaction, bool ages)
    {
        Execute(transaction, format == Facts ? "PRAGMA user_version = 2" : "PRAGMA user_version = 1");
        Execute(transaction, """
            CREATE TABLE checkpoint (
                id INTEGER PRIMARY KEY CHECK (id = 1), world_id TEXT NOT NULL,
                state BLOB NOT NULL, event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
            ) STRICT;
            CREATE TABLE history (hour INTEGER PRIMARY KEY, events BLOB NOT NULL) STRICT;
            CREATE TABLE inputs (id INTEGER PRIMARY KEY, hour INTEGER NOT NULL, mode INTEGER NOT NULL) STRICT;
            """);
        if (ages)
            Execute(transaction, """
                CREATE TABLE age_checkpoints (
                    hour INTEGER PRIMARY KEY, founded INTEGER NOT NULL, state BLOB NOT NULL,
                    event_count INTEGER NOT NULL, input_id INTEGER NOT NULL
                ) STRICT;
                """);
    }

    public void Initialize(Snapshot start, ClockMode mode) => Initialize(start, mode, legacy: false);

    internal void Initialize(Snapshot start, ClockMode mode, bool legacy)
    {
        if (start.Tick != 0) throw new ArgumentException("A new world must start at hour zero.");
        format = legacy ? Json : Facts;
        using var transaction = BeginWrite();
        CreateSchema(transaction, start.Level.HasAges);
        Execute(transaction, """
            INSERT INTO inputs VALUES (1, 0, $mode);
            INSERT INTO checkpoint VALUES (1, $world, X'', 0, 1);
            """, ("$mode", (int)mode), ("$world", Guid.NewGuid().ToString("D")));
        Commit(transaction, start);
    }

    private byte[] Checkpoint(Snapshot state) =>
        JsonSerializer.SerializeToUtf8Bytes(state with { Events = [] }, format);

    public void Save(Snapshot next)
    {
        using var transaction = BeginWrite();
        Commit(transaction, next);
    }

    private void Commit(SqliteTransaction transaction, Snapshot next)
    {
        if (next.Events.Count < eventCount)
            throw new InvalidOperationException("The checkpoint cannot drop recorded incidents.");
        if (next.Tick != hour + 1)
        {
            if (!next.Level.HasAges || next.NewAges?.LastOrDefault() is not { } age ||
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
        byte[] state = Checkpoint(next);
        byte[] batch = JsonSerializer.SerializeToUtf8Bytes(next.Events.Skip(eventCount), format);
        int written = Execute(transaction, """
            INSERT INTO history VALUES ($hour, $events);
            UPDATE checkpoint SET state = $state, event_count = $count WHERE id = 1;
            """, ("$hour", next.Tick), ("$events", batch), ("$state", state), ("$count", next.Events.Count));
        if (written != 2) throw new IOException("Could not commit both history and checkpoint.");
        transaction.Commit();
        hour = next.Tick;
        eventCount = next.Events.Count;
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
