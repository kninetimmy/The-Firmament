using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

namespace Firmament.Host;

// New pages go to a private temporary file. Verified pages stay in the
// cache file that was opened, even if a refresh replaces its directory entry.
internal sealed partial class IncidentArchive : IDisposable
{
    internal ReplayArchive Replay { get; init; } = new();
    internal Func<FileStream> Open { get; init; } = TemporaryStorage.Open;
    internal long DiskBytes => (file?.Length ?? 0) + Replay.DiskBytes + retainedBytes;
    private FileStream? cache;
    private long retainedBytes;

    internal void KeepCache(FileStream source) => cache = source;
    internal void CacheReplaced() => retainedBytes = cache?.Length ?? 0;

    internal void Bind(World.ReplayIndex? index, Action<long> checkSpace)
    {
        Replay.CheckSpace = checkSpace;
        if (index != null) index.StoreDetached = Replay.Store;
    }

    private readonly Lock gate = new();
    private FileStream? file;
    private sealed record Loaded(Page Page, Incident[] Entries);
    private volatile Loaded? latest;

    // The membership list can be read without decoding 4,096 incident descriptions.
    private readonly record struct Block(long Offset, int Length, int RawLength, byte[] Digest);
    private sealed record Page(IncidentArchive Archive, FileStream Source, Block Index, Block Events) : IIncidentPage
    {
        public IReadOnlyList<int> People => Archive.ReadPeople(Source, Index);
        public IReadOnlyList<Incident> Read() => Archive.Read(this);
    }

    private readonly record struct Packed(int RawLength, byte[] Bytes, byte[] Digest);
    private readonly record struct PackedPage(Packed Index, Packed Events);

    internal void Trim(World world) =>
        world.ArchiveJournal(Math.Min(Environment.ProcessorCount, 4), static page => Prepare(page), Store);

    private static PackedPage Prepare(Incident[] entries, byte[]? bytes = null)
    {
        bytes ??= JsonSerializer.SerializeToUtf8Bytes(entries, RecoveryCache.CacheJson);
        return new(Pack(PeopleIndex(entries)), Pack(bytes));
    }

    internal IIncidentPage Store(byte[] bytes, Incident[] entries) => Store(Prepare(entries, bytes));

    private IIncidentPage Store(PackedPage packed)
    {
        var index = Append(packed.Index);
        var page = new Page(this, file!, index, Append(packed.Events));
        logged++;
        return page;
    }

    private static ReadOnlySpan<byte> PeopleIndex(Incident[] entries) =>
        MemoryMarshal.AsBytes(entries.Select(e => e.PersonId).Distinct().ToArray().AsSpan());

    private static Packed Pack(ReadOnlySpan<byte> raw)
    {
        var bytes = JournalCompression.Pack(raw);
        return new(raw.Length, bytes, SHA256.HashData(bytes));
    }

    private Block Append(Packed packed)
    {
        var (rawLength, bytes, digest) = packed;
        lock (gate)
        {
            file ??= Open();
            long offset = file.Length;
            file.Position = offset;
            if (chain != null) offset = WriteFrame(file, rawLength, bytes.Length, digest);
            file.Write(bytes);
            return new(offset, bytes.Length, rawLength, digest);
        }
    }

    private byte[] ReadPacked(FileStream source, Block block)
    {
        var bytes = new byte[block.Length];
        lock (gate)
        {
            source.Position = block.Offset;
            source.ReadExactly(bytes);
        }
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(block.Digest))
            throw new InvalidDataException(chain == null ? "The journal page changed. Reopen the saved world."
                : "The journal page changed. Reopen the saved world with --full-audit to rebuild it.");
        return bytes;
    }

    private int[] ReadPeople(FileStream source, Block index)
    {
        var ids = new int[index.RawLength / sizeof(int)];
        JournalCompression.Unpack(ReadPacked(source, index), MemoryMarshal.AsBytes(ids.AsSpan()));
        return ids;
    }

    private Incident[] Read(Page page)
    {
        // Recent trails walk backward by index. Keep at most one decoded page
        // here, and let simultaneous readers finish enumerating their own page.
        var cached = latest;
        if (cached?.Page == page) return cached.Entries;
        var bytes = new byte[page.Events.RawLength];
        JournalCompression.Unpack(ReadPacked(page.Source, page.Events), bytes);
        var entries = JsonSerializer.Deserialize<Incident[]>(bytes, RecoveryCache.CacheJson);
        if (entries?.Length != PagedJournal.PageSize)
            throw new InvalidDataException("Incomplete temporary journal page. Reopen the saved world.");
        latest = new(page, entries);
        return entries;
    }

    // Each complete page has two independently readable blocks. Reuse the
    // compressed bytes on refresh, including pages written since the last open.
    internal static IReadOnlyList<Incident> WritePages(BinaryWriter writer, IReadOnlyList<Incident> events)
    {
        writer.Write(checked((int)(PagedJournal.LengthOf(events) / PagedJournal.PageSize)));
        if (events is PagedJournal journal)
        {
            foreach (var page in journal.Pages)
            {
                if (page is Page stored)
                {
                    Copy(stored, stored.Index);
                    Copy(stored, stored.Events);
                }
                else WriteBatch(page.Read().ToArray());
            }
            events = journal.Tail;
        }
        foreach (var batch in events.Chunk(PagedJournal.PageSize))
        {
            if (batch.Length < PagedJournal.PageSize) return batch;
            WriteBatch(batch);
        }
        return [];

        void WriteBatch(Incident[] batch)
        {
            Pack(PeopleIndex(batch));
            Pack(JsonSerializer.SerializeToUtf8Bytes(batch, RecoveryCache.CacheJson));
        }

        void Pack(ReadOnlySpan<byte> raw)
        {
            var bytes = JournalCompression.Pack(raw);
            WriteBlock(raw.Length, SHA256.HashData(bytes), bytes);
        }

        void Copy(Page page, Block block) =>
            WriteBlock(block.RawLength, block.Digest, page.Archive.ReadPacked(page.Source, block));

        void WriteBlock(int rawLength, byte[] digest, byte[] bytes)
        {
            writer.Write(rawLength);
            writer.Write(bytes.Length);
            writer.Write(digest);
            writer.Write(bytes);
        }
    }

    internal IIncidentPage ReadPage(BinaryReader reader)
    {
        var source = (FileStream)reader.BaseStream;
        var index = Locate();
        if (index.RawLength % sizeof(int) != 0 || index.RawLength > PagedJournal.PageSize * sizeof(int))
            throw new InvalidDataException("Invalid cached person index.");
        return new Page(this, source, index, Locate());

        Block Locate()
        {
            int raw = reader.ReadInt32();
            int size = reader.ReadInt32();
            var digest = new byte[SHA256.HashSizeInBytes];
            source.ReadExactly(digest);
            long offset = source.Position;
            if (raw <= 0 || size <= 0 || size >= source.Length - offset)
                throw new InvalidDataException("Invalid cached journal block length.");
            source.Position += size;
            return new(offset, size, raw, digest);
        }
    }

    public void Dispose()
    {
        Replay.Dispose();
        cache?.Dispose();
        CloseLog();
    }
}
