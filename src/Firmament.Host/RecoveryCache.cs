using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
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
    private sealed record CachedState(Snapshot State, IReadOnlyList<Incident> Recent,
        World.BoatWithdrawals Withdrawals);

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
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OmitStandardLabel, IncludeHomeRoofSighting } }
    };

    private static void OmitStandardLabel(JsonTypeInfo type)
    {
        if (type.Type != typeof(Incident)) return;
        var kind = type.Properties.Single(p => p.Name == nameof(Incident.Kind));
        kind.ShouldSerialize = (incident, label) => !Equals(label, ((Incident)incident).Code.Label());
    }

    // A full audit reconstructs this private sighting. Starting at a shortcut
    // must preserve what the resident last saw, even if the roof has changed.
    private static void IncludeHomeRoofSighting(JsonTypeInfo type)
    {
        if (type.Type != typeof(Person)) return;
        var roof = typeof(Person).GetProperty(nameof(Person.SawHomeRoof), BindingFlags.Instance | BindingFlags.NonPublic)!;
        var sighting = type.CreateJsonPropertyInfo(typeof(bool), roof.Name);
        sighting.Get = roof.GetValue;
        sighting.Set = roof.SetValue;
        sighting.ShouldSerialize = (_, value) => value is true;
        type.Properties.Add(sighting);
    }

    internal static void CheckLink(FileSystemInfo item)
    {
        if (item.LinkTarget != null)
            throw new IOException("Recovery files cannot be symbolic links.");
    }

    private void CheckPaths()
    {
        var folder = new DirectoryInfo(directory);
        CheckLink(folder.Parent!);
        CheckLink(folder);
        CheckLink(new FileInfo(PathName));
    }

    internal static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private IDataProtector Protector() => ProtectorFor(directory, "Firmament.RecoveryCache.v2");

    internal static IDataProtector ProtectorFor(string directory, string purpose)
    {
        var keys = new DirectoryInfo(Path.Combine(directory, "keys"));
        CheckLink(keys);
        CreatePrivateDirectory(keys.FullName);
        foreach (var key in keys.EnumerateFiles("*.xml")) CheckLink(key);
        var provider = DataProtectionProvider.Create(keys, builder =>
        {
            if (OperatingSystem.IsWindows()) builder.ProtectKeysWithDpapi();
        });
        return provider.CreateProtector(purpose, typeof(World).Module.ModuleVersionId.ToString(),
            typeof(WorldStore).Module.ModuleVersionId.ToString(), $"culture={CultureInfo.CurrentCulture.Name}");
    }

    internal static bool CacheError(Exception error) => error is CryptographicException or InvalidDataException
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
            CheckPaths();
            FileStream? file = File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.Delete);
            try
            {
                var (start, recent) = Read(file, progress, store);
                long count = PagedJournal.LengthOf(start.World.ReadJournal().Events);
                result = store.LoadAfter(start, progress);
                replayed = start.Advances;
                replace = result.World.ReadJournal().Tick - start.Prefix.Hour >= WorldStore.Week;
                log.WriteLine($"Verified cache at hour {start.Prefix.Hour}; replayed {replayed} hours.");
                store.RecoveredTrail = (count, recent);
                if (store.Archive != null && count >= PagedJournal.PageSize)
                {
                    store.Archive.KeepCache(file);
                    file = null;
                }
            }
            finally
            {
                file?.Dispose();
            }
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
                Write(store, result.World);
            }
            catch (Exception error) when (CacheError(error))
            {
                log.WriteLine($"Could not write recovery cache ({error.GetType().Name}); continuing with the verified save.");
            }
        }
        return (result.World, result.Mode, replayed);
    }

    internal void Write(WorldStore store, World world)
    {
        var state = world.Observe();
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
                    var seed = store.RecoveredTrail;
                    var recent = ValleyClock.RecentTrail(state, seed?.Count ?? 0, seed?.Events ?? []);
                    store.RecoveredTrail = (state.IncidentCount, recent);
                    using var pages = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
                    var tail = IncidentArchive.WritePages(pages, state.Events);
                    var cached = new CachedState(state with { Events = tail }, recent, world.CaptureBoatWithdrawals());
                    JsonSerializer.Serialize(output, cached, CacheJson);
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
            // Windows can replace a delete-shared file while old views still
            // read it by handle. Move with overwrite fails on an open target.
            if (File.Exists(PathName)) File.Replace(temp, PathName, null);
            else File.Move(temp, PathName);
            store.Archive?.CacheReplaced();
            store.CacheBytes = new FileInfo(PathName).Length;
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    private (WorldStore.ReplayStart Start, IReadOnlyList<Incident> Recent) Read(
        FileStream file, RecoveryProgress progress, WorldStore store)
    {
        store.CacheBytes = file.Length;
        store.RequireStorage();
        using var reader = new BinaryReader(file, System.Text.Encoding.UTF8, leaveOpen: true);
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
        file.Position = HeaderSize;
        int count = reader.ReadInt32();
        if (count < 0) throw new InvalidDataException("Invalid cached page count.");
        progress.Begin($"Indexing {count} cached journal pages");
        using var detached = store.Archive == null ? new IncidentArchive() : null;
        var archive = store.Archive ?? detached!;
        var pages = ImmutableList.CreateBuilder<IIncidentPage>();
        for (int i = 0; i < count; i++) pages.Add(archive.ReadPage(reader));
        progress.Begin($"Decoding cached state at hour {signed.Prefix.Hour}");
        var cached = JsonSerializer.Deserialize<CachedState>(file, CacheJson)
            ?? throw new InvalidDataException("Missing cached state.");
        var state = cached.State;
        if (state.Events.Count >= PagedJournal.PageSize)
            throw new InvalidDataException("Invalid cached journal tail.");
        if (count > 0)
        {
            var journal = new PagedJournal(pages.ToImmutable(), state.Events.ToImmutableList());
            // Callers without a host archive return an independent in-memory world.
            state = state with { Events = detached == null ? journal : journal.ToImmutableList() };
        }
        progress.Begin("Restoring cached world");
        var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level, state.PopulationLimit);
        World.ReplayIndex.Resume(world, state, verified: true);
        world.RestoreBoatWithdrawals(cached.Withdrawals);
        return (new(world, signed.Prefix), cached.Recent);
    }
}
