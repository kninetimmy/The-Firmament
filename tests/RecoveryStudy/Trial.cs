using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;

internal static class Trial
{
    internal const string Database = "copy.sqlite3";
    internal const string Observed = "observed.sqlite3";
    internal const int FollowUpHours = 48;
    private static readonly RecoveryCache Cache = new(Path.Combine(Environment.CurrentDirectory, "recovery"));

    internal static IncidentArchive Archive(string folder, StorageBudget budget)
    {
        FileStream Temporary() => new(Path.Combine(folder, Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        return new() { Open = Temporary, Replay = new(open: Temporary, diskBudget: budget.ReplayBytes) };
    }

    internal static void RequireClosed(string path)
    {
        if (new FileInfo(path).LinkTarget != null)
            throw new IOException("The study save cannot be a symbolic link.");
        if (File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal"))
            throw new InvalidDataException("Cannot fingerprint a save with SQLite sidecars.");
    }

    private static string Hash(Stream stream) => Convert.ToHexString(SHA256.HashData(stream));

    private static string SaveHash()
    {
        using var db = File.Open(Database, FileMode.Open, FileAccess.Read, FileShare.None);
        RequireClosed(Database);
        return Hash(db);
    }

    internal static void Write(WorldStore store, Snapshot state) => Cache.Write(store, state);

    internal static (World World, ClockMode Mode, int? Replayed) Open(WorldStore store, bool useCache)
    {
        if (useCache) return Cache.Open(store, Console.Out, refresh: false);
        var result = store.Load(new RecoveryProgress(Console.Error, TimeProvider.System));
        return (result.World, result.Mode, null);
    }

    private static (World World, ClockMode Mode, int? Replayed) Reopen()
    {
        using var store = new WorldStore(Database, create: false);
        return Open(store, true);
    }

    // Exercise the fallback on the small generated control only, after the timed run.
    internal static void CheckFailures()
    {
        var retold = new Incident(0, 0, Act.Saw, "A test observation.") { Kind = "Noticed" };
        var encoded = JsonSerializer.SerializeToUtf8Bytes(retold, RecoveryCache.CacheJson);
        if (JsonSerializer.Deserialize<Incident>(encoded, RecoveryCache.CacheJson) != retold)
            throw new InvalidDataException("The cache lost a nonstandard incident label.");

        var original = File.ReadAllBytes(Cache.PathName);
        foreach (int offset in new[] { sizeof(int), original.Length - 1 })
        {
            var damagedCache = original.ToArray();
            damagedCache[offset] ^= 1;
            File.WriteAllBytes(Cache.PathName, damagedCache);
            var replay = Reopen();
            if (replay.Replayed != null || replay.World.ReadJournal().Tick != 170 || replay.Mode != ClockMode.Paused)
                throw new InvalidDataException($"Cache damage at byte {offset} did not fall back to a verified replay.");
            File.WriteAllBytes(Cache.PathName, original);
        }
        var clean = File.ReadAllBytes(Database);
        using (var changed = new WorldStore(Database, create: false))
        {
            changed.Load();
            changed.Record(ClockMode.Suspended);
        }
        var current = Reopen();
        if (current.Replayed != 0 || current.Mode != ClockMode.Suspended || current.World.ReadJournal().Tick != 170)
            throw new InvalidDataException("A clock-only append must reuse hour 170 and restore the new mode.");

        // Damage only the journal of the originally authenticated control.
        File.WriteAllBytes(Database, clean);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Database,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "DELETE FROM history WHERE hour = 1";
            command.ExecuteNonQuery();
        }
        var damaged = SaveHash();
        try
        {
            Reopen();
            throw new InvalidOperationException("A damaged journal was accepted.");
        }
        catch (InvalidDataException e) when (e.Message.Contains("Unexpected history", StringComparison.Ordinal))
        {
            if (damaged != SaveHash()) throw new InvalidDataException("Recovery modified the rejected source.");
        }
        Console.WriteLine("Reused the verified hour on suspension; rejected altered receipt, payload and damaged journal.");
    }
}
