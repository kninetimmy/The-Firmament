using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

// Disposable, local to this user and build. Only a successful recovery may
// publish a replacement, while WorldStore still has exclusive access.
internal sealed class RecoveryCache(string directory)
{
    // Reserve space for the protected receipt so large snapshots can be
    // streamed and replaced as one file without buffering the entire journal.
    private const int HeaderSize = 4096;
    internal string PathName { get; } = Path.Combine(directory, "snapshot.cache");
    private sealed record Fingerprints(WorldStore.JournalPrefix Prefix, string Snapshot);

    internal static RecoveryCache ForWorld(string name)
    {
        WorldStore.ValidateName(name);
        return new(Path.Combine(WorldStore.DataDirectory(), "Recovery", $"world-{name.ToLowerInvariant()}"));
    }

    // Keep the full account. The Incident constructor already supplies the
    // standard label, so only an override needs its own string on disk.
    internal static readonly JsonSerializerOptions CacheJson = new()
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

    private static void CheckLink(FileSystemInfo item)
    {
        if (item.LinkTarget != null)
            throw new IOException("Recovery cache paths cannot be symbolic links.");
    }

    private void CheckPaths()
    {
        var folder = new DirectoryInfo(directory);
        CheckLink(folder.Parent!);
        CheckLink(folder);
        CheckLink(new FileInfo(PathName));
    }

    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private IDataProtector Protector()
    {
        var keys = new DirectoryInfo(Path.Combine(directory, "keys"));
        CheckLink(keys);
        CreatePrivateDirectory(keys.FullName);
        foreach (var key in keys.EnumerateFiles("*.xml")) CheckLink(key);
        var provider = DataProtectionProvider.Create(keys, builder =>
        {
            if (OperatingSystem.IsWindows()) builder.ProtectKeysWithDpapi();
        });
        return provider.CreateProtector("Firmament.RecoveryCache.v1", typeof(World).Module.ModuleVersionId.ToString(),
            typeof(WorldStore).Module.ModuleVersionId.ToString(), $"culture={CultureInfo.CurrentCulture.Name}");
    }

    private static bool CacheError(Exception error) => error is CryptographicException or InvalidDataException
        or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException
        or NotSupportedException or ArgumentException or SqliteException or System.Xml.XmlException;

    internal (World World, ClockMode Mode, int? Replayed) Open(WorldStore store, TextWriter log, bool refresh = true)
    {
        var progress = new RecoveryProgress(log, TimeProvider.System);
        (World World, ClockMode Mode) result;
        int? replayed = null;
        bool replace;
        try
        {
            progress.Begin("Checking recovery cache");
            var start = Read(progress, store);
            result = store.LoadAfter(start, progress);
            replayed = start.Advances;
            replace = result.World.ReadJournal().Tick - start.Prefix.Hour >= WorldStore.Week;
            log.WriteLine($"Verified cache at hour {start.Prefix.Hour}; replayed {replayed} hours.");
        }
        catch (Exception error) when (CacheError(error))
        {
            var reason = error is FileNotFoundException or DirectoryNotFoundException ? "missing" : error.GetType().Name;
            log.WriteLine($"Recovery cache unavailable ({reason}); auditing from founding.");
            result = store.Load(new RecoveryProgress(log, TimeProvider.System));
            replace = true;
        }

        if (refresh && replace)
        {
            try
            {
                log.WriteLine("Writing verified recovery cache.");
                Write(store, result.World.Observe());
            }
            catch (Exception error) when (CacheError(error))
            {
                log.WriteLine($"Could not write recovery cache ({error.GetType().Name}); continuing with the verified save.");
            }
        }
        return (result.World, result.Mode, replayed);
    }

    internal void Write(WorldStore store, Snapshot state)
    {
        CheckPaths();
        CreatePrivateDirectory(directory);
        var protector = Protector();
        var temp = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        var file = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            {
                file.Position = HeaderSize;
                using var hash = SHA256.Create();
                using (var sink = new CryptoStream(file, hash, CryptoStreamMode.Write, leaveOpen: true))
                using (var output = new BlockStream((_, block) =>
                {
                    store.RequireStorage(file.Position + block.Length);
                    sink.Write(block.Span);
                }))
                {
                    WriteSnapshot(output, state);
                    output.Finish();
                }
                var fingerprints = new Fingerprints(store.CapturePrefix(state), Convert.ToHexString(hash.Hash!));
                byte[] receipt = protector.Protect(JsonSerializer.SerializeToUtf8Bytes(fingerprints));
                if (receipt.Length > HeaderSize - sizeof(int))
                    throw new InvalidDataException("Recovery cache receipt is too large.");
                file.Position = 0;
                using var writer = new BinaryWriter(file, System.Text.Encoding.UTF8, leaveOpen: true);
                writer.Write(receipt.Length);
                writer.Write(receipt);
                file.Flush(flushToDisk: true);
            }
            File.Move(temp, PathName, overwrite: true);
            store.CacheBytes = new FileInfo(PathName).Length;
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    // A single JSON array forces the decoder to hold the entire journal before
    // returning the snapshot. Frame each page inside the authenticated payload.
    private static void WriteSnapshot(Stream sink, Snapshot state)
    {
        using var writer = new BinaryWriter(sink, System.Text.Encoding.UTF8, leaveOpen: true);
        foreach (var batch in state.Events.Chunk(PagedJournal.PageSize))
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(batch, CacheJson);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
        writer.Write(0);
        JsonSerializer.Serialize(sink, state with { Events = [] }, CacheJson);
    }

    private static Snapshot ReadSnapshot(BinaryReader reader, WorldStore store)
    {
        var pages = ImmutableList.CreateBuilder<IIncidentPage>();
        var tail = ImmutableList.CreateBuilder<Incident>();
        var stream = reader.BaseStream;
        while (true)
        {
            int size = reader.ReadInt32();
            if (size == 0) break;
            if (size < 0 || size >= stream.Length - stream.Position)
                throw new InvalidDataException("Invalid cached journal page length.");
            var bytes = new byte[size];
            stream.ReadExactly(bytes);
            var batch = JsonSerializer.Deserialize<Incident[]>(bytes, CacheJson);
            if (batch == null || batch.Length is 0 or > PagedJournal.PageSize)
                throw new InvalidDataException("Invalid cached journal page.");
            if (store.Archive is { } archive && tail.Count == 0 && batch.Length == PagedJournal.PageSize)
            {
                if (pages.Count % 64 == 0) store.RequireStorage();
                pages.Add(archive.Store(bytes, batch));
            }
            else tail.AddRange(batch);
        }
        var state = JsonSerializer.Deserialize<Snapshot>(stream, CacheJson)
            ?? throw new InvalidDataException("Missing cached state.");
        return state with
        {
            Events = pages.Count == 0 ? tail.ToImmutable() : new PagedJournal(pages.ToImmutable(), tail.ToImmutable())
        };
    }

    private WorldStore.ReplayStart Read(RecoveryProgress progress, WorldStore store)
    {
        CheckPaths();
        using var file = File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.None);
        store.CacheBytes = file.Length;
        store.RequireStorage();
        using var reader = new BinaryReader(file);
        int size = reader.ReadInt32();
        if (size is <= 0 or > HeaderSize - sizeof(int) || file.Length <= HeaderSize)
            throw new InvalidDataException("Invalid cache receipt size.");
        var receipt = new byte[size];
        file.ReadExactly(receipt);
        var data = Protector().Unprotect(receipt);
        var signed = JsonSerializer.Deserialize<Fingerprints>(data);
        file.Position = HeaderSize;
        if (signed == null || signed.Snapshot != Convert.ToHexString(SHA256.HashData(file)))
            throw new InvalidDataException("The cached snapshot changed.");
        progress.Begin("Decoding cached history");
        file.Position = HeaderSize;
        var state = ReadSnapshot(reader, store);
        progress.Begin("Restoring cached world");
        var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level);
        World.ReplayIndex.Resume(world, state);
        return new(world, signed.Prefix);
    }
}
