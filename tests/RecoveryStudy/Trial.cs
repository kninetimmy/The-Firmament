using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

// This study only reuses an exact, closed image of the audited database.
// Neither the key ring nor any of these files belongs to the source world.
internal static class Trial
{
    internal const string Database = "copy.sqlite3";
    private const string Payload = "snapshot.json";
    private const string Receipt = "receipt";
    private sealed record Image(Snapshot State, ClockMode Mode);
    private sealed record Fingerprints(string Save, string Snapshot);

    private static IDataProtector Protector()
    {
        var provider = DataProtectionProvider.Create(new DirectoryInfo("keys"), builder =>
        {
            if (OperatingSystem.IsWindows()) builder.ProtectKeysWithDpapi();
        });
        return provider.CreateProtector("Firmament.RecoveryStudy.v1",
            typeof(World).Module.ModuleVersionId.ToString(), typeof(WorldStore).Module.ModuleVersionId.ToString(),
            typeof(Trial).Module.ModuleVersionId.ToString());
    }

    internal static void RequireClosed(string path)
    {
        if (File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal"))
            throw new InvalidDataException("Cannot fingerprint a save with SQLite sidecars.");
    }

    private static string Hash(Stream stream) => Convert.ToHexString(SHA256.HashData(stream));

    internal static string SaveHash()
    {
        using var db = File.Open(Database, FileMode.Open, FileAccess.Read, FileShare.None);
        RequireClosed(Database);
        return Hash(db);
    }

    internal static void Write(string beforeAudit, Snapshot state, ClockMode mode)
    {
        using var payload = File.Open(Payload, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        JsonSerializer.Serialize(payload, new Image(state, mode));
        payload.Position = 0;
        if (SaveHash() != beforeAudit) throw new InvalidDataException("The save changed during the audit.");
        var fingerprints = new Fingerprints(beforeAudit, Hash(payload));
        byte[] protectedData = Protector().Protect(JsonSerializer.SerializeToUtf8Bytes(fingerprints));
        using var receipt = File.Open(Receipt, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        receipt.Write(protectedData);
    }

    internal static (World World, ClockMode Mode, bool Hit) Open(bool useCache)
    {
        if (useCache)
        {
            try
            {
                var image = Read();
                var state = image.State;
                var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level);
                World.ReplayIndex.Resume(world, state);
                return (world, image.Mode, true);
            }
            catch (Exception e) when (e is CryptographicException or InvalidDataException or
                IOException or JsonException or UnauthorizedAccessException)
            {
                Console.WriteLine($"Cache rejected ({e.GetType().Name}); auditing from founding.");
            }
        }
        using var store = new WorldStore(Database, create: false);
        var result = store.Load();
        return (result.World, result.Mode, false);
    }

    private static Image Read()
    {
        using var receipt = File.OpenRead(Receipt);
        if (receipt.Length is 0 or > 4096) throw new InvalidDataException("Invalid cache receipt size.");
        var protectedData = new byte[receipt.Length];
        receipt.ReadExactly(protectedData);
        byte[] data = Protector().Unprotect(protectedData);
        var expected = JsonSerializer.Deserialize<Fingerprints>(data);
        using var payload = File.Open(Payload, FileMode.Open, FileAccess.Read, FileShare.None);
        if (expected == null || expected.Save != SaveHash() || expected.Snapshot != Hash(payload))
            throw new InvalidDataException("The audited save or snapshot changed.");
        payload.Position = 0;
        return JsonSerializer.Deserialize<Image>(payload) ?? throw new InvalidDataException("Missing cached state.");
    }

    // Exercise the fallback on the small generated control only, after the timed run.
    internal static void CheckFailures()
    {
        foreach (string path in new[] { Receipt, Payload })
        {
            var original = File.ReadAllBytes(path);
            File.WriteAllBytes(path, original[..^1]);
            var replay = Open(true);
            if (replay.Hit || replay.World.ReadJournal().Tick != 170 || replay.Mode != ClockMode.Paused)
                throw new InvalidDataException($"Damaged {path} did not fall back to a verified replay.");
            File.WriteAllBytes(path, original);
        }
        var clean = File.ReadAllBytes(Database);
        using (var changed = new WorldStore(Database, create: false))
        {
            changed.Load();
            changed.Record(ClockMode.Suspended);
        }
        var current = Open(true);
        if (current.Hit || current.Mode != ClockMode.Suspended)
            throw new InvalidDataException("A stale cache hid a new clock input.");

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
            Open(true);
            throw new InvalidOperationException("A damaged journal was accepted.");
        }
        catch (InvalidDataException e) when (e.Message.Contains("Unexpected history", StringComparison.Ordinal))
        {
            if (damaged != SaveHash()) throw new InvalidDataException("Recovery modified the rejected source.");
        }
        Console.WriteLine("Rejected altered receipt, payload, stale clock and damaged journal.");
    }
}
