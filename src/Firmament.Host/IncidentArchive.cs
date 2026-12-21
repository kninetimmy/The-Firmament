using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

namespace Firmament.Host;

// One private, disposable file per host. SQLite remains the sole saved history.
internal sealed class IncidentArchive : IDisposable
{
    internal ReplayArchive Replay { get; init; } = new();

    internal void Bind(World.ReplayIndex? index)
    {
        if (index != null) index.Store = Replay.Store;
    }

    private readonly Lock gate = new();
    private FileStream? file;
    private sealed record Loaded(Page Page, Incident[] Entries);
    private volatile Loaded? latest;

    private sealed record Page(IncidentArchive Archive, long Offset, int Length, byte[] Digest,
        IReadOnlyList<int> People) : IIncidentPage
    {
        public IReadOnlyList<Incident> Read() => Archive.Read(this);
    }

    internal void Trim(World world) => world.ArchiveJournal(Write);

    private IIncidentPage Write(Incident[] entries) =>
        Store(JsonSerializer.SerializeToUtf8Bytes(entries, RecoveryCache.CacheJson), entries);

    internal IIncidentPage Store(byte[] bytes, Incident[] entries)
    {
        var digest = SHA256.HashData(bytes);
        var people = entries.Select(e => e.PersonId).Distinct().ToArray();
        lock (gate)
        {
            file ??= TemporaryStorage.Open();
            var page = new Page(this, file.Length, bytes.Length, digest, people);
            file.Position = page.Offset;
            file.Write(bytes);
            return page;
        }
    }

    private Incident[] Read(Page page)
    {
        // Recent trails walk backward by index. Keep at most one decoded page
        // here, and let simultaneous readers finish enumerating their own page.
        var cached = latest;
        if (cached?.Page == page) return cached.Entries;
        var bytes = new byte[page.Length];
        lock (gate)
        {
            file!.Position = page.Offset;
            file.ReadExactly(bytes);
        }
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(page.Digest))
            throw new InvalidDataException("The temporary journal changed. Reopen the saved world.");
        var entries = JsonSerializer.Deserialize<Incident[]>(bytes, RecoveryCache.CacheJson);
        if (entries?.Length != PagedJournal.PageSize)
            throw new InvalidDataException("Incomplete temporary journal page. Reopen the saved world.");
        latest = new(page, entries);
        return entries;
    }

    public void Dispose()
    {
        Replay.Dispose();
        file?.Dispose();
    }
}
