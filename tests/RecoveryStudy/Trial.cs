using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Firmament.Host;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

// Authenticate the snapshot and the journal prefix under one receipt.
// Neither the key ring nor any of these files belongs to the source world.
internal static class Trial
{
    internal const string Database = "copy.sqlite3";
    private const string Payload = "snapshot.json";
    private const string Receipt = "receipt";
    private sealed record Fingerprints(WorldStore.JournalPrefix Prefix, string Snapshot);

    // Keep the full account. The Incident constructor already supplies the
    // standard label, so only an override needs its own string on disk.
    private static readonly JsonSerializerOptions CacheJson = new()
    {
        Converters = { new JsonNumberEnumConverter<Act>() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OmitStandardLabel } }
    };

    private static void OmitStandardLabel(JsonTypeInfo type)
    {
        if (type.Type != typeof(Incident)) return;
        var kind = type.Properties.Single(p => p.Name == nameof(Incident.Kind));
        kind.ShouldSerialize = (incident, label) => !Equals(label, ((Incident)incident).Code.Label());
    }

    private static IDataProtector Protector()
    {
        var provider = DataProtectionProvider.Create(new DirectoryInfo("keys"), builder =>
        {
            if (OperatingSystem.IsWindows()) builder.ProtectKeysWithDpapi();
        });
        return provider.CreateProtector("Firmament.RecoveryStudy.v2",
            typeof(World).Module.ModuleVersionId.ToString(), typeof(WorldStore).Module.ModuleVersionId.ToString(),
            typeof(Trial).Module.ModuleVersionId.ToString());
    }

    internal static void RequireClosed(string path)
    {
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

    internal static void Write(WorldStore store, Snapshot state)
    {
        using var payload = File.Open(Payload, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        JsonSerializer.Serialize(payload, state, CacheJson);
        payload.Position = 0;
        var fingerprints = new Fingerprints(store.CapturePrefix(state), Hash(payload));
        byte[] protectedData = Protector().Protect(JsonSerializer.SerializeToUtf8Bytes(fingerprints));
        using var receipt = File.Open(Receipt, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        receipt.Write(protectedData);
    }

    internal static (World World, ClockMode Mode, int? Replayed) Open(WorldStore store, bool useCache)
    {
        if (useCache)
        {
            try
            {
                var timer = Stopwatch.StartNew();
                var start = Read(timer);
                var restored = timer.Elapsed;
                var resumed = store.LoadAfter(start);
                Console.WriteLine($"Verify saved history and replay new hours: {(timer.Elapsed - restored).TotalMilliseconds:F1} ms");
                return (resumed.World, resumed.Mode, start.Advances);
            }
            catch (Exception e) when (e is CryptographicException or InvalidDataException or
                IOException or JsonException or UnauthorizedAccessException)
            {
                Console.WriteLine($"Cache rejected ({e.GetType().Name}); auditing from founding.");
            }
        }
        var result = store.Load();
        return (result.World, result.Mode, null);
    }

    private static WorldStore.ReplayStart Read(Stopwatch timer)
    {
        using var receipt = File.OpenRead(Receipt);
        if (receipt.Length is 0 or > 4096) throw new InvalidDataException("Invalid cache receipt size.");
        var protectedData = new byte[receipt.Length];
        receipt.ReadExactly(protectedData);
        byte[] data = Protector().Unprotect(protectedData);
        var expected = JsonSerializer.Deserialize<Fingerprints>(data);
        using var payload = File.Open(Payload, FileMode.Open, FileAccess.Read, FileShare.None);
        if (expected == null || expected.Snapshot != Hash(payload))
            throw new InvalidDataException("The cached snapshot changed.");
        payload.Position = 0;
        var verified = timer.Elapsed;
        var state = JsonSerializer.Deserialize<Snapshot>(payload, CacheJson) ?? throw new InvalidDataException("Missing cached state.");
        var decoded = timer.Elapsed;
        var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level);
        World.ReplayIndex.Resume(world, state);
        Console.WriteLine($"Check cache: {verified.TotalMilliseconds:F1} ms, decode: {(decoded - verified).TotalMilliseconds:F1} ms, " +
            $"restore world: {(timer.Elapsed - decoded).TotalMilliseconds:F1} ms");
        return new(world, expected.Prefix);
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
        var encoded = JsonSerializer.SerializeToUtf8Bytes(retold, CacheJson);
        if (JsonSerializer.Deserialize<Incident>(encoded, CacheJson) != retold)
            throw new InvalidDataException("The cache lost a nonstandard incident label.");

        foreach (string path in new[] { Receipt, Payload })
        {
            var original = File.ReadAllBytes(path);
            File.WriteAllBytes(path, original[..^1]);
            var replay = Reopen();
            if (replay.Replayed != null || replay.World.ReadJournal().Tick != 170 || replay.Mode != ClockMode.Paused)
                throw new InvalidDataException($"Damaged {path} did not fall back to a verified replay.");
            File.WriteAllBytes(path, original);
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
