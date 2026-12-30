using System.Collections.Immutable;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

// The host serializes clock commands and ticks under one lock. Never expose
// the working world after a failed write, even if Advance already ran.
public sealed class ValleyClock(World world, WorldStore? store, ClockMode mode, TimeProvider? timeProvider = null)
{
    internal Lock Gate { get; } = new();
    public Snapshot Published { get; private set; } = world.Observe();
    public ClockMode Mode { get; private set; } = mode;
    public string? Failure { get; private set; }
    public string? StorageWarning { get; private set; }
    private int warningRevision;
    private (Snapshot View, long Count)? recent;
    private Incident[]? latestBatch;

    // A replacement host can serve a different world at the same address and hour.
    private readonly Guid session = Guid.NewGuid();
    internal string RecentTag => $"W/\"{session:N}-{Published.Tick}-{Mode}-{SecondsPerDay}-{Failure != null}-{warningRevision}\"";

    // Geological has no target interval. A paused clock still waits indefinitely.
    public int? SecondsPerDay { get; private set; } = 60;
    public int TickMs => (int)Math.Round(SecondsPerDay.GetValueOrDefault() * 1000d / 24);
    public TimeSpan TimerPeriod => Mode == ClockMode.Running && Failure == null
        ? TimeSpan.FromMilliseconds(TickMs)
        : Timeout.InfiniteTimeSpan;

    public bool TrySetPace(int? secondsPerDay)
    {
        if (secondsPerDay is not (60 or 10 or 1 or null) || Mode == ClockMode.Suspended || Failure != null)
            return false;
        if (secondsPerDay != SecondsPerDay) ResetRate();
        SecondsPerDay = secondsPerDay;
        return true;
    }

    private readonly TimeProvider time = timeProvider ?? TimeProvider.System;
    private long sampleStart = (timeProvider ?? TimeProvider.System).GetTimestamp();
    private int sampleHours;
    public double? HoursPerSecond { get; private set; }

    private void ResetRate()
    {
        sampleStart = time.GetTimestamp();
        sampleHours = 0;
        HoursPerSecond = null;
    }

    private WorldStore? PublishedStore => Failure == null ? store : null;

    // Copy just the selected ring slots while the clock is locked. A fallback
    // journal read can use the immutable published view after releasing it.
    internal MapView ForMap(int? person) => MapView.Select(Published, person, PublishedStore);

    internal readonly record struct RecentRead(Snapshot State, Snapshot? Cached = null, RecentRing.Copy? Ring = null,
        long Start = 0, IReadOnlyList<Incident>? Earlier = null, Incident[]? Batch = null);

    // The journal shows six entries per person. Keep the full history available
    // for replay without sending an entire night's events on every browser poll.
    public Snapshot Recent()
    {
        RecentRead read;
        lock (Gate) read = CaptureRecent();
        return ReadRecent(read);
    }

    // Capture the projection inputs under the clock gate, with the response headers.
    internal RecentRead CaptureRecent()
    {
        var state = Published;
        if (recent is { } cached && cached.View.Tick == state.Tick) return new(state, Cached: cached.View);

        // Published history only appends. An incident already outside its
        // person's last six cannot reenter the trail.
        var seed = recent == null ? store?.RecoveredTrail : null;
        long start = recent?.Count ?? seed?.Count ?? 0;
        var earlier = recent?.View.Events ?? seed?.Events ?? [];
        // A skipped poll may need more than the last committed batch.
        var batch = latestBatch != null && state.IncidentCount - start == latestBatch.Length ? latestBatch : null;
        // A consecutive read already has the right batch; avoid copying and sorting every ring slot.
        if (batch == null && state.IncidentCount > start && PublishedStore?.RecentNews(state) is { } ring)
            return new(state, Ring: ring);
        return new(state, Start: start, Earlier: earlier, Batch: batch);
    }

    internal Snapshot ReadRecent(RecentRead read)
    {
        if (read.Cached is { } ready) return ready;
        var state = read.State;
        var events = read.Ring is { } ring ? ring.InOrder().ToImmutableArray()
            : RecentTrail(read.Batch == null ? state : state with { Events = read.Batch },
                read.Batch == null ? read.Start : 0, read.Earlier ?? []).ToImmutableArray();
        var view = state with { Events = events };
        lock (Gate)
        {
            // A slow reader can finish after the next hour has already been served.
            if (!ReferenceEquals(state, Published)) return view;
            if (recent is { } cached && cached.View.Tick == state.Tick) return cached.View;
            recent = (view, state.IncidentCount);
            latestBatch = null;
            if (store != null) store.RecoveredTrail = null;
            return view;
        }
    }

    public static Snapshot Recent(Snapshot state) => Recent(state, null, default);

    // A verified checkpoint already has the last six incidents for every
    // person, including those who died long before the requested hour.
    internal static Snapshot Recent(Snapshot state, (long Count, Incident[] Events)? seed, CancellationToken cancellation) =>
        state with { Events = [.. RecentTrail(state, seed?.Count ?? 0, seed?.Events ?? [], cancellation)] };

    internal static List<Incident> RecentTrail(Snapshot state, long tailStart, IReadOnlyList<Incident> earlier,
        CancellationToken cancellation = default)
    {
        var counts = new int[state.PersonRows.Length];
        long available = state.IncidentCount - tailStart + earlier.Count;
        var trail = new List<Incident>((int)Math.Min(6L * counts.Length, available));
        int remaining = counts.Length;
        int previous = earlier.Count - 1;
        var journal = state.Events as PagedJournal;
        for (long next = state.IncidentCount - 1;
            (next >= tailStart || previous >= 0) && remaining > 0;)
        {
            cancellation.ThrowIfCancellationRequested();
            // On the first map after recovery, a long-dead person may need a
            // very old page. Skip whole pages that cannot add to anyone's trail.
            if (next >= tailStart && journal != null &&
                next < journal.Archived && (next + 1) % PagedJournal.PageSize == 0 &&
                journal.Pages[(int)(next / PagedJournal.PageSize)].People.All(id => counts[id] >= 6))
            {
                next -= PagedJournal.PageSize;
                continue;
            }
            var e = next < tailStart ? earlier[previous--]
                : journal != null ? journal.At(next--) : state.Events[(int)next--];
            int seen = ++counts[e.PersonId];
            if (seen <= 6) trail.Add(e);
            if (seen == 6) remaining--;
        }
        trail.Reverse();
        return trail;
    }

    // Both camps keep an account of a bargain. Show each side its own entry.
    public static IEnumerable<Incident> CampEvents(Snapshot state, Cell site, int through) =>
        state.Events.TakeWhile(e => e.Tick <= through).Where(e => e.Exchange is { } trade
            ? e.PersonId == trade.BuyerId && trade.From == site || e.PersonId == trade.SellerId && trade.To == site
            : e.CampSite == site);

    internal static IEnumerable<Incident>? CampHistory(Snapshot state, Cell site, int through)
    {
        if (through < 0 || through > state.Tick) return null;
        var records = CampEvents(state, site, through);
        if (state.CampRows?.Any(c => c.Site == site && c.Founded <= through) == true) return records;
        if (!state.Level.HasWellLifecycle) return null;
        // A historical selection can outlive the standalone camp row.
        var past = records.ToArray();
        return past.Any(e => e.Code == Act.DugWell) ? past : null;
    }

    public void Advance()
    {
        if (Mode != ClockMode.Running || Failure != null || !CanAdvance()) return;
        Publish(world.AdvanceHour());
        if (Failure != null) return;

        // Count committed hours, including the time spent saving each checkpoint.
        sampleHours++;
        long now = time.GetTimestamp();
        double seconds = time.GetElapsedTime(sampleStart, now).TotalSeconds;
        if (seconds < 1) return;
        HoursPerSecond = sampleHours / seconds;
        sampleHours = 0;
        sampleStart = now;
    }

    public string? BeginNewAge(int expectedAge)
    {
        if (Failure != null || Mode == ClockMode.Suspended) return "The clock is stopped.";
        if (!CanAdvance()) return Failure ?? StorageWarning;
        if (world.BeginNewAge(expectedAge) is { } reason) return reason;
        Publish();
        return Failure;
    }

    private void Publish(Snapshot? captured = null)
    {
        Write(() => Published = store?.Save(world, captured, out latestBatch) ?? world.Observe());
    }

    public void Set(ClockMode next)
    {
        if (Mode == next || Failure != null) return;
        if (next == ClockMode.Running && !CanAdvance()) return;
        if (Write(() => store?.Record(next)))
        {
            Mode = next;
            ResetRate();
            if (next == ClockMode.Suspended) store?.Settle(world);
        }
    }

    // Stop before making any decisions for the next hour. Keep Save & exit available.
    private bool CanAdvance()
    {
        if (store == null) return true;
        var status = store.Storage();
        var message = status.Message ?? store.KeyframeWarning;
        if (message != StorageWarning)
        {
            StorageWarning = message;
            warningRevision++;
            if (status.Message != null) Console.Error.WriteLine(status.Message);
        }
        if (!status.Pause) return true;
        Set(ClockMode.Paused);
        return false;
    }

    private bool Write(Action commit)
    {
        try
        {
            commit();
            return true;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Failure = $"Save failed after hour {Published.Tick}. Clock stopped. {ex.Message}";
            Console.Error.WriteLine(Failure);
            return false;
        }
    }
}
