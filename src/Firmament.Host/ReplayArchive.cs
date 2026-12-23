using System.Buffers;
using System.Collections.Immutable;
using System.IO.Compression;
using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

namespace Firmament.Host;

// One writer (the clock or recovery) owns the list. Each shortcut shares
// the journal's immutable pages and stores only the unpaged tail with its state.
internal sealed class ReplayArchive : IDisposable
{
    internal const long DefaultDiskBudget = 4_000_000_000;
    private const int ChunkSize = 256 * 1024;
    private static readonly JsonSerializerOptions WriteJson = new(RecoveryCache.CacheJson)
    {
        DefaultBufferSize = 2 * ChunkSize,
        Converters = { new CellWriter(), new SightingWriter() }
    };
    private readonly List<Entry> entries = [];
    private readonly long budget;
    private readonly long diskBudget;
    internal long DiskBytes { get; private set; }
    internal Action<long>? CheckSpace { get; set; }
    private readonly Func<FileStream> open;
    internal long CachedBytes { get; private set; }

    internal ReplayArchive(long? budget = null, Func<FileStream>? open = null, long diskBudget = DefaultDiskBudget)
    {
        this.budget = budget ?? Math.Min(512L << 20, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 8);
        ArgumentOutOfRangeException.ThrowIfNegative(diskBudget);
        this.diskBudget = diskBudget;
        this.open = open ?? TemporaryStorage.Open;
    }

    internal World.ReplayPoint? Store(Snapshot state)
    {
        if (diskBudget == 0) return null;
        FileStream? file = null;
        try
        {
            file = open();
            var journal = state.Events as PagedJournal;
            using var hash = SHA256.Create();
            using (var sink = new CryptoStream(file, hash, CryptoStreamMode.Write, leaveOpen: true))
            using (var output = new BlockStream((_, block) =>
            {
                long length = file.Position + block.Length;
                if (length > diskBudget) throw new IOException("Replay snapshot exceeds its disk budget.");
                while (DiskBytes > diskBudget - length) Remove(entries[0]);
                CheckSpace?.Invoke(length);
                sink.Write(block.Span);
            }))
            {
                using (var compressed = new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true))
                    WriteSnapshot(compressed, journal == null ? state : state with { Events = journal.Tail });
                output.Finish();
            }
            var entry = new Entry(file, hash.Hash!, journal?.Pages);
            // Large points stream directly from disk. Never allocate a checkpoint-sized
            // buffer, even if there is room in the aggregate cache.
            if (file.Length <= Math.Min(budget, 32L << 20))
            {
                foreach (var earlier in entries)
                {
                    if (CachedBytes + file.Length <= budget) break;
                    CachedBytes -= earlier.Evict();
                }
                CachedBytes += entry.Cache();
            }
            entries.Add(entry);
            DiskBytes += entry.Length;
            file = null; // ownership transferred
            return new(state.Tick, entry.Read, () => Remove(entry));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not store replay shortcut at hour {state.Tick}: {error.Message}");
            return null;
        }
        finally
        {
            file?.Dispose();
        }
    }

    private static void WriteSnapshot(Stream target, Snapshot state)
    {
        if (state.People.Length < 1024 || Environment.ProcessorCount == 1)
        {
            JsonSerializer.Serialize(target, state, WriteJson);
            return;
        }

        // Only JSON encoding runs ahead. Compression, disk limits and writes
        // stay on the clock thread. Fixed chunks keep the file size repeatable.
        var pipe = new Pipe(new PipeOptions(pauseWriterThreshold: 4 * ChunkSize,
            resumeWriterThreshold: 2 * ChunkSize, minimumSegmentSize: ChunkSize, useSynchronizationContext: false));
        using var stop = new CancellationTokenSource();
        using var source = pipe.Reader.AsStream();
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        var producer = Task.Run(async () =>
        {
            try
            {
                await JsonSerializer.SerializeAsync(pipe.Writer, state, WriteJson, stop.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            finally
            {
                pipe.Writer.Complete();
            }
        });
        try
        {
            int count;
            while ((count = source.ReadAtLeast(buffer.AsSpan(0, ChunkSize), ChunkSize, throwOnEndOfStream: false)) > 0)
                target.Write(buffer, 0, count);
        }
        finally
        {
            // A failed disk write must release a producer waiting for space.
            ArrayPool<byte>.Shared.Return(buffer);
            stop.Cancel();
            producer.GetAwaiter().GetResult();
        }
    }

    private void Remove(Entry entry)
    {
        // The replay index may later prune a point already retired for disk space.
        if (!entries.Remove(entry)) return;
        DiskBytes -= entry.Length;
        CachedBytes -= entry.Evict();
        entry.Retire();
    }

    public void Dispose()
    {
        while (entries.Count > 0) Remove(entries[^1]);
    }

    private sealed class Entry(FileStream file, byte[] digest, ImmutableList<IIncidentPage>? pages)
    {
        internal long Length { get; } = file.Length;
        private volatile byte[]? cached;
        private readonly Lock gate = new();
        private int readers;
        private bool retired;

        internal int Cache()
        {
            var bytes = new byte[(int)file.Length];
            file.Position = 0;
            file.ReadExactly(bytes);
            cached = bytes;
            return bytes.Length;
        }

        internal int Evict()
        {
            int length = cached?.Length ?? 0;
            cached = null;
            return length;
        }

        // Pruning releases the file as soon as the last outstanding reader finishes.
        internal void Retire()
        {
            lock (gate)
            {
                retired = true;
                if (readers == 0) file.Dispose();
            }
        }

        internal Snapshot? Read()
        {
            lock (gate)
            {
                if (retired) return null;
                readers++;
            }
            try
            {
                if (cached is { } bytes)
                {
                    using var memory = new MemoryStream(bytes, writable: false);
                    return Decode(memory);
                }
                lock (file) return Decode(file);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or JsonException)
            {
                Console.Error.WriteLine($"Replay shortcut unavailable; replaying from founding: {error.Message}");
                return null;
            }
            finally
            {
                lock (gate)
                {
                    if (--readers == 0 && retired) file.Dispose();
                }
            }
        }

        private Snapshot Decode(Stream source)
        {
            source.Position = 0;
            if (!SHA256.HashData(source).AsSpan().SequenceEqual(digest))
                throw new InvalidDataException("The temporary replay shortcut changed.");
            source.Position = 0;
            using var compressed = new BrotliStream(source, CompressionMode.Decompress, leaveOpen: true);
            var state = JsonSerializer.Deserialize<Snapshot>(compressed, RecoveryCache.CacheJson)
                ?? throw new InvalidDataException("Empty replay shortcut.");
            return pages == null ? state : state with { Events = new PagedJournal(pages, state.Events.ToImmutableList()) };
        }
    }
}
