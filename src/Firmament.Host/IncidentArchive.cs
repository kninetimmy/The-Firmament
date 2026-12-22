using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

namespace Firmament.Host;

// One private, disposable file per host. SQLite remains the sole saved history.
internal sealed class IncidentArchive : IDisposable
{
    internal ReplayArchive Replay { get; init; } = new();
    internal Func<FileStream> Open { get; init; } = TemporaryStorage.Open;
    internal long DiskBytes => (file?.Length ?? 0) + Replay.DiskBytes;

    internal void Bind(World.ReplayIndex? index, Action<long> checkSpace)
    {
        Replay.CheckSpace = checkSpace;
        if (index != null) index.Store = Replay.Store;
    }

    private readonly Lock gate = new();
    private FileStream? file;
    private sealed record Loaded(Page Page, Incident[] Entries);
    private volatile Loaded? latest;

    // The membership list can be read without decoding 4,096 incident descriptions.
    private readonly record struct Block(long Offset, int Length, int RawLength, byte[] Digest);
    private sealed record Page(IncidentArchive Archive, Block Index, Block Events) : IIncidentPage
    {
        public IReadOnlyList<int> People => Archive.ReadPeople(Index);
        public IReadOnlyList<Incident> Read() => Archive.Read(this);
    }

    internal void Trim(World world) => world.ArchiveJournal(Write);

    private IIncidentPage Write(Incident[] entries) =>
        Store(JsonSerializer.SerializeToUtf8Bytes(entries, RecoveryCache.CacheJson), entries);

    internal IIncidentPage Store(byte[] bytes, Incident[] entries)
    {
        var people = entries.Select(e => e.PersonId).Distinct().ToArray();
        // The index is local to this process and has no portable on-disk representation.
        return new Page(this, Append(MemoryMarshal.AsBytes(people.AsSpan())), Append(bytes));
    }

    private Block Append(ReadOnlySpan<byte> raw)
    {
        var bytes = JournalCompression.Pack(raw);
        var digest = SHA256.HashData(bytes);
        lock (gate)
        {
            file ??= Open();
            long offset = file.Length;
            file.Position = offset;
            file.Write(bytes);
            return new(offset, bytes.Length, raw.Length, digest);
        }
    }

    private void ReadBlock(Block block, Span<byte> result)
    {
        var bytes = new byte[block.Length];
        lock (gate)
        {
            file!.Position = block.Offset;
            file.ReadExactly(bytes);
        }
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(block.Digest))
            throw new InvalidDataException("The temporary journal changed. Reopen the saved world.");
        JournalCompression.Unpack(bytes, result);
    }

    private int[] ReadPeople(Block index)
    {
        var ids = new int[index.RawLength / sizeof(int)];
        ReadBlock(index, MemoryMarshal.AsBytes(ids.AsSpan()));
        return ids;
    }

    private Incident[] Read(Page page)
    {
        // Recent trails walk backward by index. Keep at most one decoded page
        // here, and let simultaneous readers finish enumerating their own page.
        var cached = latest;
        if (cached?.Page == page) return cached.Entries;
        var bytes = new byte[page.Events.RawLength];
        ReadBlock(page.Events, bytes);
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
