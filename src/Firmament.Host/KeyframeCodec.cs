using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Microsoft.Win32.SafeHandles;

namespace Firmament.Host;

// One hour of the whole world: everything a resident knows, including what the
// public account leaves out. The digest covers the contents before compression,
// so a replay can check it without writing a file or matching a compressor.
// Version describes the disposable file. Keep the original receipt projection
// frozen. Changing replay evidence requires a new Keyframes.ReceiptVersion
// and a verified upgrade path for the previous receipts.
internal static class KeyframeCodec
{
    internal const int Version = 2;
    private const int FrameSize = 1 + 4 * sizeof(int) + SHA256.HashSizeInBytes;
    private static readonly byte[] Magic = System.Text.Encoding.ASCII.GetBytes($"FIRMKEY{Version}");
    // Keep the existing receipt prefix independent of the disposable file header.
    private static readonly byte[] ReceiptPrefix = "FIRMKEY1"u8.ToArray();

    private enum Part : byte { World = 1, People, Patches, Camps, Shelters, Fellings, Tail, Recent }

    private sealed record Summary(string Rules, int Seed, int Tick, long Incidents, int Pages, int People, int Patches,
        int? Camps, int? Shelters, int? Fellings, int Tail, int Recent, Hearth? Fire, Hearth[]? Kindled,
        NewAge[]? NewAges, Excavation[]? Excavations, Ecology? Ecology, World.BoatWithdrawals? Withdrawals,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Footpath[]? Footpaths,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PopulationLimit);

    private readonly record struct Chunk(Part Part, int Count, int Json, int Raw, byte[] Digest, byte[] Packed);

    internal static readonly JsonSerializerOptions Json = new(RecoveryCache.CacheJson)
    {
        Converters = { new CellColumn(), new CellListColumn(), new CellArrayColumn(), new SightingColumn() }
    };

    // The original check included every word and predated the structured sleep record.
    internal static readonly JsonSerializerOptions Original = new(Json)
    {
        TypeInfoResolver = Json.TypeInfoResolver!.WithAddedModifier(type =>
        {
            if (type.Type == typeof(Goal))
                type.Properties.Single(p => p.Name == nameof(Goal.GlazedAt)).ShouldSerialize = (_, _) => false;
        })
    };

    private static readonly JsonSerializerOptions Decisions = new(Json)
    {
        TypeInfoResolver = Json.TypeInfoResolver!.WithAddedModifier(WorldStore.ProjectDecisions)
    };

    private static readonly JsonSerializerOptions Checkpoint = new(Json)
    {
        TypeInfoResolver = Json.TypeInfoResolver!.WithAddedModifier(KeyframeProse.Mark)
    };

    private static readonly JsonSerializerOptions PreviousDecisions = new(Original)
    {
        TypeInfoResolver = Original.TypeInfoResolver!.WithAddedModifier(WorldStore.ProjectDecisions)
    };

    internal static byte[] OriginalDigest(Snapshot state, Incident[] recent, int lanes, JsonSerializerOptions? options = null) =>
        EncodeParts(state, recent, lanes, null, default, options ?? Original, ReceiptPrefix);

    internal static byte[] Version2Digest(Snapshot state, Incident[] recent, int lanes) =>
        EncodeParts(state, recent, lanes, null, default, PreviousDecisions, ReceiptPrefix);

    internal static byte[] ReplayDigest(Snapshot state, Incident[] recent, int lanes, CancellationToken cancellation = default) =>
        EncodeParts(state, recent, lanes, null, cancellation, Decisions, ReceiptPrefix);

    private sealed class Scratch
    {
        internal readonly ArrayBufferWriter<byte> Text = new(1 << 20);
        internal readonly Columns Columns = new();
        internal readonly KeyframeProse Prose = new();
    }

    // Paging leaves at least one full page's worth of incidents in memory. The
    // boundary depends only on the count, so a replay arrives at the same one.
    internal static int PagesBefore(long incidents) => (int)Math.Max(0, incidents / PagedJournal.PageSize - 1);

    // Returns the digest. Without a writer nothing is compressed. The recent trail is
    // the last six incidents per person, which reopening shows before reading old pages.
    internal static byte[] Encode(Snapshot state, Incident[] recent, int lanes, Action<ReadOnlyMemory<byte>>? write,
        CancellationToken cancellation = default, IncrementalHash? replay = null) =>
        EncodeParts(state, recent, lanes, write, cancellation, replay == null ? Json : Checkpoint, Magic, replay);

    private static byte[] EncodeParts(Snapshot state, Incident[] recent, int lanes, Action<ReadOnlyMemory<byte>>? write,
        CancellationToken cancellation, JsonSerializerOptions options, byte[] prefix, IncrementalHash? replay = null)
    {
        long incidents = state.IncidentCount;
        int pages = PagesBefore(incidents);
        var tail = state.Events is PagedJournal journal && journal.Pages.Count == pages
            ? journal.Tail.ToArray() : PagedJournal.Since(state.Events, (long)pages * PagedJournal.PageSize).ToArray();
        var taken = state.Withdrawals;
        var summary = new Summary(state.Rules, state.Seed, state.Tick, incidents, pages, state.People.Length,
            state.Patches.Length, state.CampRows?.Length, state.Shelters?.Length, state.Fellings?.Length, tail.Length,
            recent.Length, state.Fire, state.Kindled, state.NewAges, state.Excavations, state.Ecology,
            taken == null ? null : new(Sorted(taken.Materials), Sorted(taken.Fish)), state.Footpaths, state.PopulationLimit);

        var plan = new List<Func<Scratch, (Chunk File, Chunk Replay)>>
        {
            s => Pack(s, Part.World, 1, w => JsonSerializer.Serialize(w, summary, options), write != null)
        };
        void Rows<T>(Part part, T[]? rows, int size)
        {
            for (int start = 0; start < rows?.Length; start += size)
            {
                int from = start, count = Math.Min(size, rows.Length - start);
                plan.Add(s => Pack(s, part, count, w =>
                {
                    w.WriteStartArray();
                    foreach (var row in rows.AsSpan(from, count)) JsonSerializer.Serialize(w, row, options);
                    w.WriteEndArray();
                }, write != null));
            }
        }
        // Chunk sizes are part of the format. They never depend on the number of workers.
        Rows(Part.People, state.People, 256);
        Rows(Part.Patches, state.Patches, 16384);
        Rows(Part.Camps, state.CampRows, 4096);
        Rows(Part.Shelters, state.Shelters, 8192);
        Rows(Part.Fellings, state.Fellings, 32768);
        Rows(Part.Tail, tail, 8192);
        Rows(Part.Recent, recent, 16384);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(prefix);
        replay?.AppendData(ReceiptPrefix);
        write?.Invoke(prefix);
        InOrder(plan.Count, lanes, (scratch, i) => plan[i](scratch), chunk =>
        {
            Absorb(hash, chunk.File);
            if (replay != null) Absorb(replay, chunk.Replay);
            write?.Invoke(Frame(chunk.File));
            write?.Invoke(chunk.File.Packed);
        }, cancellation);
        return hash.GetHashAndReset();
    }

    private static KeyValuePair<Cell, int>[] Sorted(KeyValuePair<Cell, int>[] entries) =>
        [.. entries.OrderBy(e => e.Key.X).ThenBy(e => e.Key.Y)];

    private static (Chunk File, Chunk Replay) Pack(Scratch scratch, Part part, int count, Action<Utf8JsonWriter> body, bool compress)
    {
        scratch.Text.ResetWrittenCount();
        scratch.Columns.Reset();
        Columns.Current = scratch.Columns;
        KeyframeProse.Current = scratch.Prose;
        try
        {
            using (var writer = new Utf8JsonWriter(scratch.Text)) body(writer);
        }
        finally
        {
            Columns.Current = null;
            KeyframeProse.Current = null;
        }
        int json = scratch.Text.WrittenCount;
        scratch.Text.Write(scratch.Columns.Written);
        var raw = scratch.Text.WrittenSpan;
        var file = new Chunk(part, count, json, raw.Length, SHA256.HashData(raw), compress ? JournalCompression.Pack(raw) : []);
        if (scratch.Prose.Empty) return (file, file);
        var (removed, digest) = scratch.Prose.Replay(raw);
        return (file, new(part, count, json - removed, raw.Length - removed, digest, []));
    }

    private static byte[] Frame(Chunk chunk)
    {
        var frame = new byte[FrameSize];
        frame[0] = (byte)chunk.Part;
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(1), chunk.Count);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(5), chunk.Json);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(9), chunk.Raw);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(13), chunk.Packed.Length);
        chunk.Digest.CopyTo(frame, 17);
        return frame;
    }

    // Everything except the compressed length, which can change with the runtime.
    private static void Absorb(IncrementalHash hash, Chunk chunk)
    {
        var frame = Frame(chunk);
        frame.AsSpan(13, sizeof(int)).Clear();
        hash.AppendData(frame);
    }

    private readonly record struct Located(Chunk Chunk, long Offset, int Length);

    // A stale index is enough to require a rewrite. Decode still verifies
    // every chunk before a visit can use the file.
    internal static bool MatchesIndex(string path, byte[] digest)
    {
        using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        try
        {
            Survey(file, digest);
            return true;
        }
        catch (InvalidDataException) { return false; }
    }

    // Check the whole list of contents before trusting any of it.
    private static List<Located> Survey(SafeFileHandle file, ReadOnlySpan<byte> expected,
        CancellationToken cancellation = default)
    {
        long length = RandomAccess.GetLength(file), at = Magic.Length;
        var frame = new byte[FrameSize];
        if (length < at || Read(file, frame.AsSpan(0, Magic.Length), 0) is false || !frame.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Not a keyframe.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Magic);
        var found = new List<Located>();
        while (at < length)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!Read(file, frame, at)) throw new InvalidDataException("A keyframe ends early.");
            at += FrameSize;
            int packed = BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(13));
            var chunk = new Chunk((Part)frame[0], BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(1)),
                BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(5)), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(9)),
                frame[17..], []);
            if (packed <= 0 || packed > length - at || chunk.Count < 0 || chunk.Json < 0 || chunk.Raw < chunk.Json)
                throw new InvalidDataException("Invalid keyframe chunk.");
            Absorb(hash, chunk);
            found.Add(new(chunk, at, packed));
            at += packed;
        }
        if (!hash.GetHashAndReset().AsSpan().SequenceEqual(expected))
            throw new InvalidDataException("The keyframe does not match its receipt.");
        return found;
    }

    private static bool Read(SafeFileHandle file, Span<byte> target, long at)
    {
        while (!target.IsEmpty)
        {
            int count = RandomAccess.Read(file, target, at);
            if (count == 0) return false;
            target = target[count..];
            at += count;
        }
        return true;
    }

    // The state's events begin after the returned number of journal pages. The caller supplies those.
    internal static (Snapshot State, int Pages, Incident[] Recent) Decode(string path, ReadOnlySpan<byte> expected, int lanes,
        CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var found = Survey(file, expected, cancellation);
        if (found.Count == 0 || found[0].Chunk.Part != Part.World) throw new InvalidDataException("Missing keyframe summary.");
        var summary = Unpack<Summary>(new(), file, found[0]);
        var people = new Person[summary.People];
        var patches = new Patch[summary.Patches];
        var camps = summary.Camps is int c ? new Camp[c] : null;
        var shelters = summary.Shelters is int s ? new ShelterPlot[s] : null;
        var fellings = summary.Fellings is int f ? new Felling[f] : null;
        var tail = new Incident[summary.Tail];
        var recent = new Incident[summary.Recent];
        var starts = new int[found.Count];
        var filled = new Dictionary<Part, int>();
        for (int i = 1; i < found.Count; i++)
        {
            var part = found[i].Chunk.Part;
            starts[i] = filled.GetValueOrDefault(part);
            filled[part] = checked(starts[i] + found[i].Chunk.Count);
        }
        void Check(Part part, int? length)
        {
            if (filled.GetValueOrDefault(part) != (length ?? 0)) throw new InvalidDataException($"Incomplete keyframe {part}.");
            filled.Remove(part);
        }
        Check(Part.People, people.Length);
        Check(Part.Patches, patches.Length);
        Check(Part.Camps, camps?.Length);
        Check(Part.Shelters, shelters?.Length);
        Check(Part.Fellings, fellings?.Length);
        Check(Part.Tail, tail.Length);
        Check(Part.Recent, recent.Length);
        if (filled.Count > 0) throw new InvalidDataException("Unknown keyframe contents.");

        InOrder(found.Count - 1, lanes, (scratch, i) =>
        {
            var item = found[i + 1];
            void Fill<T>(T[]? rows)
            {
                var loaded = Unpack<T[]>(scratch, file, item);
                if (loaded.Length != item.Chunk.Count) throw new InvalidDataException("Incomplete keyframe rows.");
                loaded.CopyTo(rows!, starts[i + 1]);
            }
            switch (item.Chunk.Part)
            {
                case Part.People: Fill(people); break;
                case Part.Patches: Fill(patches); break;
                case Part.Camps: Fill(camps); break;
                case Part.Shelters: Fill(shelters); break;
                case Part.Fellings: Fill(fellings); break;
                case Part.Tail: Fill(tail); break;
                default: Fill(recent); break;
            }
            return item.Chunk;
        }, _ => { }, cancellation);
        for (int i = 0; i < people.Length; i++)
            if (people[i]?.Id != i) throw new InvalidDataException("Keyframe residents are out of order.");

        var state = new Snapshot(summary.Rules, summary.Seed, summary.Tick, Valley.Landscape(summary.Seed), patches, people, tail)
        {
            Excavations = summary.Excavations,
            PopulationLimit = summary.PopulationLimit,
            Ecology = summary.Ecology,
            NewAges = summary.NewAges,
            Camps = camps,
            Shelters = shelters,
            Fire = summary.Fire,
            Kindled = summary.Kindled,
            Fellings = fellings,
            Footpaths = summary.Footpaths,
            Withdrawals = summary.Withdrawals
        };
        if (summary.Pages != PagesBefore(summary.Incidents) ||
            (long)summary.Pages * PagedJournal.PageSize + tail.Length != summary.Incidents)
            throw new InvalidDataException("The keyframe's journal position is inconsistent.");
        return (state, summary.Pages, recent);
    }

    private static T Unpack<T>(Scratch scratch, SafeFileHandle file, Located item)
    {
        var packed = ArrayPool<byte>.Shared.Rent(item.Length);
        var raw = ArrayPool<byte>.Shared.Rent(item.Chunk.Raw);
        try
        {
            if (!Read(file, packed.AsSpan(0, item.Length), item.Offset)) throw new InvalidDataException("A keyframe ends early.");
            JournalCompression.Unpack(packed.AsSpan(0, item.Length), raw.AsSpan(0, item.Chunk.Raw));
            if (!SHA256.HashData(raw.AsSpan(0, item.Chunk.Raw)).AsSpan().SequenceEqual(item.Chunk.Digest))
                throw new InvalidDataException("A keyframe chunk changed.");
            scratch.Columns.Open(raw.AsMemory(item.Chunk.Json, item.Chunk.Raw - item.Chunk.Json));
            Columns.Current = scratch.Columns;
            return JsonSerializer.Deserialize<T>(raw.AsSpan(0, item.Chunk.Json), Json)
                ?? throw new InvalidDataException("Empty keyframe chunk.");
        }
        finally
        {
            Columns.Current = null;
            ArrayPool<byte>.Shared.Return(packed);
            ArrayPool<byte>.Shared.Return(raw);
        }
    }

    // A few chunks run ahead; results leave in order. Dedicated threads keep this
    // work out of the pool that residents' camp sightings use. Keep normal priority:
    // opens, visits and sometimes the clock wait here, and a busy PC starves anything lower.
    private static void InOrder<T>(int count, int lanes, Func<Scratch, int, T> work, Action<T> take, CancellationToken cancellation)
        where T : struct
    {
        lanes = Math.Clamp(lanes, 1, Math.Max(1, count));
        var ready = new T?[count];
        var gate = new object();
        using var room = new SemaphoreSlim(2 * lanes);
        int next = -1;
        bool stopped = false;
        (int Chunk, Exception Error)? failure = null;

        void Run()
        {
            var scratch = new Scratch();
            while (true)
            {
                room.Wait();
                if (Volatile.Read(ref stopped)) return;
                int i = Interlocked.Increment(ref next);
                if (i >= count) return;
                try
                {
                    var chunk = work(scratch, i);
                    lock (gate)
                    {
                        ready[i] = chunk;
                        Monitor.PulseAll(gate);
                    }
                }
                catch (Exception error)
                {
                    lock (gate)
                    {
                        failure ??= (i, error);
                        Monitor.PulseAll(gate);
                    }
                    return;
                }
            }
        }

        var threads = Enumerable.Range(0, lanes).Select(_ => new Thread(Run)
        {
            IsBackground = true,
            Name = "Keyframe"
        }).ToArray();
        foreach (var thread in threads) thread.Start();
        try
        {
            for (int i = 0; i < count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                T chunk;
                lock (gate)
                {
                    while (ready[i] == null && failure == null) Monitor.Wait(gate);
                    if (failure is { } failed)
                        throw new InvalidDataException($"Could not process keyframe chunk {failed.Chunk}: {failed.Error.Message}", failed.Error);
                    chunk = ready[i]!.Value;
                    ready[i] = null;
                }
                take(chunk);
                room.Release();
            }
        }
        finally
        {
            Volatile.Write(ref stopped, true);
            room.Release(2 * lanes);
            foreach (var thread in threads) thread.Join();
        }
    }
}
