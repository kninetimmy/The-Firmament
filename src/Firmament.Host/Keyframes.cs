using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Microsoft.AspNetCore.DataProtection;

namespace Firmament.Host;

// Keyframes sit beside the save and can always be rebuilt from it. The journal in
// SQLite stays the only record a world depends on: losing every file here costs
// a longer open, never an hour of history. One is written at a time.
internal sealed class Keyframes(string directory) : IDisposable
{
    // The newest two can each start a recovery.
    private const int Kept = 2;
    private const string Extension = ".keyframe";
    internal string LogPath => Path.Combine(directory, "pages.log");
    internal string PathFor(int hour) => Path.Combine(directory, $"{hour:D10}{Extension}");
    internal int Lanes { get; init; } = Math.Clamp(Environment.ProcessorCount / 4, 1, 4);
    internal long DiskBudget { get; init; } = ReplayArchive.DefaultDiskBudget;
    internal Func<string, FileStream> Create { get; init; } = path =>
        new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.SequentialScan);

    private volatile string? warning;
    internal string? Warning => warning;

    // Receipt 1 used the file digest for both purposes. Receipt 2 keeps
    // replay evidence in SQLite and the exact file digest inside the seal.
    internal const int ReceiptVersion = 2;
    internal sealed record Receipt(int Hour, int Codec, byte[] Digest, byte[] Seal);
    internal sealed record Job(Snapshot State, RecentRing.Copy Recent, WorldStore.JournalPrefix Prefix, string Chain,
        IncidentArchive Archive, Action<long> CheckSpace);
    private sealed record Contents(WorldStore.JournalPrefix? Prefix, string Digest, int Pages, string Chain, byte[] FileDigest);

    private readonly CancellationTokenSource stop = new();
    private Task<Receipt?>? pending;
    private IDataProtector? protector;
    private IDataProtector Protector => protector ??= RecoveryCache.ProtectorFor(directory, "Firmament.Keyframe.v2");

    internal static Keyframes ForWorld(string name, long diskBudget)
    {
        WorldStore.ValidateName(name);
        return new(Path.Combine(WorldStore.DataDirectory(), "Keyframes", $"world-{name.ToLowerInvariant()}")) { DiskBudget = diskBudget };
    }

    internal long DiskBytes => Files().Sum(f => f.Length);
    private IEnumerable<FileInfo> Files() => new DirectoryInfo(directory).EnumerateFiles("*" + Extension);

    internal void Prepare()
    {
        var folder = new DirectoryInfo(directory);
        RecoveryCache.CheckLink(folder.Parent!);
        RecoveryCache.CheckLink(folder);
        RecoveryCache.CreatePrivateDirectory(directory);
        RemoveUnfinished();
    }

    // Anything unfinished belongs to a host that stopped partway through.
    private void RemoveUnfinished()
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.tmp")) File.Delete(file);
    }

    private string Unfinished() => Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");

    internal void Offer(Job job)
    {
        if (pending != null) throw new InvalidOperationException("Record the previous keyframe first.");
        pending = Task.Factory.StartNew(() => Write(job), stop.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    // The clock collects a finished receipt with its next hour. It waits only if
    // another keyframe is due before the last one is done.
    internal Receipt? Take(bool wait)
    {
        if (pending == null || !wait && !pending.IsCompleted) return null;
        try
        {
            return pending.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            pending = null;
        }
    }

    internal void Skipped(int hour, string reason)
    {
        warning = $"No checkpoint at hour {hour}. The journal is safe; reopening will take longer. {reason}";
        Console.Error.WriteLine(warning);
    }

    private Receipt? Write(Job job)
    {
        int hour = job.State.Tick;
        string temp = Unfinished();
        try
        {
            job.CheckSpace(0);
            var recent = job.Recent.InOrder();
            byte[] fileDigest;
            using (var file = Create(temp))
            {
                int writes = 0;
                fileDigest = KeyframeCodec.Encode(job.State, recent, Lanes, bytes =>
                {
                    if (++writes % 32 == 0) job.CheckSpace(file.Position + bytes.Length);
                    file.Write(bytes.Span);
                }, stop.Token);
                file.Flush(flushToDisk: true);
            }
            var digest = KeyframeCodec.ReplayDigest(job.State, recent, Lanes, stop.Token);
            // The keyframe refers to journal pages by count. Make those durable first.
            job.Archive.SyncLog();
            File.Move(temp, PathFor(hour), overwrite: true);
            var contents = new Contents(job.Prefix, Convert.ToHexString(digest),
                KeyframeCodec.PagesBefore(job.State.IncidentCount), job.Chain, fileDigest);
            var receipt = new Receipt(hour, ReceiptVersion, digest,
                Protector.Protect(JsonSerializer.SerializeToUtf8Bytes(contents)));
            warning = null;
            return receipt;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        // Whatever went wrong here, every hour is already in the save. Say so and carry on.
        catch (Exception error)
        {
            Skipped(hour, error.Message);
            return null;
        }
        finally
        {
            Remove(temp);
        }
    }

    private Contents Unseal(Receipt receipt)
    {
        var contents = JsonSerializer.Deserialize<Contents>(Protector.Unprotect(receipt.Seal));
        if (contents == null || contents.Digest != Convert.ToHexString(receipt.Digest) ||
            contents.Prefix is { } prefix && prefix.Hour != receipt.Hour)
            throw new InvalidDataException("The checkpoint receipt does not match its seal.");
        return contents;
    }

    private bool Usable(Receipt receipt) => receipt.Codec == ReceiptVersion && receipt.Seal.Length > 0 && File.Exists(PathFor(receipt.Hour));

    // After a build change, keep historical shortcuts whose complete contents
    // still match replay. They cannot start recovery without a journal prefix.
    internal Receipt? ForVisits(Receipt receipt, Snapshot state, Incident[] recent, byte[] digest, byte[]? original)
    {
        if (!File.Exists(PathFor(receipt.Hour))) return null;
        if (receipt.Codec == ReceiptVersion && receipt.Seal.Length > 0)
        {
            try
            {
                Unseal(receipt);
                return null;
            }
            catch (Exception error) when (RecoveryCache.CacheError(error))
            {
                // Rebuild the seal from the audited world below.
            }
        }
        var fileDigest = original ?? KeyframeCodec.Encode(state, recent, Lanes, null);
        var contents = new Contents(null, Convert.ToHexString(digest), 0, "", fileDigest);
        try
        {
            return new(receipt.Hour, ReceiptVersion, digest, Protector.Protect(JsonSerializer.SerializeToUtf8Bytes(contents)));
        }
        catch (Exception error) when (RecoveryCache.CacheError(error))
        {
            Console.Error.WriteLine($"Cannot restore the shortcut at hour {receipt.Hour}: {error.Message}");
            return null;
        }
    }

    // A historical visit borrows the published journal's pages and never touches the save.
    internal World.ReplayPoint Point(Receipt receipt) => new(receipt.Hour, published =>
    {
        try
        {
            var (state, pages, _) = KeyframeCodec.Decode(PathFor(receipt.Hour), Unseal(receipt).FileDigest, Lanes);
            if (pages == 0) return state;
            return published.Events is PagedJournal journal && journal.Pages.Count >= pages
                ? state with { Events = new PagedJournal(journal.Pages.GetRange(0, pages), [.. state.Events]) } : null;
        }
        catch (Exception error) when (RecoveryCache.CacheError(error))
        {
            Console.Error.WriteLine($"Checkpoint {receipt.Hour} unavailable; replaying from founding: {error.Message}");
            return null;
        }
    });

    // Keep the newest two for recovery and an even spread back to founding for visits.
    internal IReadOnlyList<int> Surplus(IEnumerable<int> hours)
    {
        var kept = hours.Where(h => File.Exists(PathFor(h))).Order().ToList();
        int spacing = Frontier.HoursPerYear / 2;
        while (kept.Count(h => h % spacing == 0) >= 128) spacing *= 2;
        var drop = kept.SkipLast(Kept).Where(h => h % spacing != 0).ToList();
        kept.RemoveAll(drop.Contains);
        long used = kept.Sum(h => new FileInfo(PathFor(h)).Length);
        foreach (int hour in kept.SkipLast(Kept))
        {
            if (used <= DiskBudget) break;
            used -= new FileInfo(PathFor(hour)).Length;
            drop.Add(hour);
        }
        return drop;
    }

    internal static void Remove(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not remove {path}: {error.Message}");
        }
    }

    // A host that stopped between the rename and the next hour leaves a file nobody recorded.
    // A deleted world can leave its files to a new one with the same name.
    internal void RemoveUnrecorded(IEnumerable<Receipt> receipts)
    {
        var known = receipts.Select(r => Path.GetFileName(PathFor(r.Hour))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files())
            if (!known.Contains(file.Name)) Remove(file.FullName);
    }

    // Try the newest two keyframes, then audit from founding. Every hour after the
    // keyframe is decided again and compared with the journal either way.
    internal (World World, ClockMode Mode, int? Replayed) Open(WorldStore store, TextWriter log, bool audit = false)
    {
        Prepare();
        (World World, ClockMode Mode)? opened = null;
        int? replayed = null;
        var progress = new RecoveryProgress(log, TimeProvider.System);
        var receipts = store.Receipts();
        // An old receipt must be checked at its own hour, including ones before a newer shortcut.
        audit |= receipts.Any(r => r.Codec == 1);
        foreach (var receipt in receipts.Where(r => !audit && Usable(r)).OrderByDescending(r => r.Hour).Take(Kept))
        {
            try
            {
                var start = Start(store, receipt, progress);
                opened = store.LoadAfter(start, progress);
                replayed = start.Advances;
                log.WriteLine($"Verified checkpoint at hour {receipt.Hour}; replayed {replayed} hours.");
                break;
            }
            catch (Exception error) when (RecoveryCache.CacheError(error))
            {
                log.WriteLine($"Checkpoint {receipt.Hour} rejected ({error.GetType().Name}: {error.Message}).");
            }
        }
        if (opened == null)
        {
            log.WriteLine(audit ? "Auditing from founding."
                : "No usable checkpoint; auditing from founding. A new host version needs this once.");
            try
            {
                opened = store.Load(new RecoveryProgress(log, TimeProvider.System));
            }
            catch
            {
                store.Archive!.CloseLog();
                RemoveUnfinished();
                throw;
            }
        }

        var (world, mode) = opened.Value;
        receipts = store.Receipts();
        RemoveUnrecorded(receipts);
        // Visits also require this build's exact wording, even after a full audit.
        foreach (var receipt in receipts.Where(Usable)) world.History!.Add(Point(receipt));
        // Never repay a long recovery. Finish this before anything else can stop the host.
        if (replayed is null or >= 24) store.WriteKeyframe(world);
        return (world, mode, replayed);
    }

    private WorldStore.ReplayStart Start(WorldStore store, Receipt receipt, RecoveryProgress progress)
    {
        progress.Begin($"Reading checkpoint at hour {receipt.Hour}");
        var contents = Unseal(receipt);
        if (contents.Prefix == null) throw new InvalidDataException("This checkpoint only supports historical visits.");
        var (state, pages, recent) = KeyframeCodec.Decode(PathFor(receipt.Hour), contents.FileDigest, Math.Max(Lanes, 4));
        if (pages != contents.Pages) throw new InvalidDataException("The checkpoint's journal position changed.");
        progress.Begin($"Indexing {pages} journal pages");
        var journal = store.Archive!.OpenLog(LogPath, pages, contents.Chain);
        progress.Begin("Restoring world");
        store.SeedRecent((long)pages * PagedJournal.PageSize + state.Events.Count, recent);
        var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level);
        World.ReplayIndex.Resume(world, pages == 0 ? state : state with { Events = new PagedJournal(journal, [.. state.Events]) });
        return new(world, contents.Prefix);
    }

    // A full audit writes the readable pages afresh and replaces the old ones only if the save passes.
    internal string BeginLog(IncidentArchive archive)
    {
        Prepare();
        string path = Unfinished();
        archive.OpenLog(path, 0, null);
        return path;
    }

    internal void KeepLog(string path) => File.Move(path, LogPath, overwrite: true);

    public void Dispose()
    {
        stop.Cancel();
        Take(wait: true);
        stop.Dispose();
    }
}
