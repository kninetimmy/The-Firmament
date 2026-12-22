using System.Collections.Immutable;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

// The host serializes clock commands and ticks under one lock. Never expose
// the working world after a failed write, even if Advance already ran.
public sealed class ValleyClock(World world, WorldStore? store, ClockMode mode)
{
    public Snapshot Published { get; private set; } = world.Observe();
    public ClockMode Mode { get; private set; } = mode;
    public string? Failure { get; private set; }
    private Snapshot? recent;
    private long recentEventCount;

    // A replacement host can serve a different world at the same address and hour.
    private readonly Guid session = Guid.NewGuid();
    internal string RecentTag => $"W/\"{session:N}-{Published.Tick}-{Mode}-{SecondsPerDay}-{Failure != null}\"";

    // Pace belongs to the running host. Each timer signal still buys exactly one hour.
    public int SecondsPerDay { get; private set; } = 60;
    public int TickMs => (int)Math.Round(SecondsPerDay * 1000d / 24);
    public TimeSpan TimerPeriod => Mode == ClockMode.Running && Failure == null
        ? TimeSpan.FromMilliseconds(TickMs)
        : Timeout.InfiniteTimeSpan;

    public bool TrySetPace(int secondsPerDay)
    {
        if (secondsPerDay is not (60 or 10 or 1) || Mode == ClockMode.Suspended || Failure != null)
            return false;
        SecondsPerDay = secondsPerDay;
        return true;
    }

    // The journal shows six entries per person. Keep the full history available
    // for replay without sending an entire night's events on every browser poll.
    public Snapshot Recent()
    {
        var state = Published;
        if (recent?.Tick != state.Tick)
        {
            // Published history only appends. An incident already outside its
            // person's last six cannot reenter the trail.
            var trail = RecentTrail(state, recentEventCount, recent?.Events ?? []);
            recent = state with { Events = trail.ToImmutableArray() };
            recentEventCount = state.IncidentCount;
        }
        return recent;
    }

    public static Snapshot Recent(Snapshot state) => state with { Events = [.. RecentTrail(state, 0, [])] };

    private static List<Incident> RecentTrail(Snapshot state, long tailStart, IReadOnlyList<Incident> earlier)
    {
        var counts = new int[state.People.Length];
        var trail = new List<Incident>();
        int remaining = counts.Length;
        int previous = earlier.Count - 1;
        var journal = state.Events as PagedJournal;
        for (long next = state.IncidentCount - 1;
            (next >= tailStart || previous >= 0) && remaining > 0;)
        {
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

    public void Advance()
    {
        if (Mode != ClockMode.Running || Failure != null) return;
        world.Advance();
        Publish();
    }

    public string? BeginNewAge(int expectedAge)
    {
        if (Failure != null || Mode == ClockMode.Suspended) return "The clock is stopped.";
        if (world.BeginNewAge(expectedAge) is { } reason) return reason;
        Publish();
        return Failure;
    }

    private void Publish()
    {
        Write(() => Published = store?.Save(world) ?? world.Observe());
    }

    public void Set(ClockMode next)
    {
        if (Mode == next || Failure != null) return;
        if (Write(() => store?.Record(next))) Mode = next;
    }

    private bool Write(Action commit)
    {
        try
        {
            commit();
            return true;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
        {
            Failure = $"Save failed after hour {Published.Tick}. Clock stopped. {ex.Message}";
            Console.Error.WriteLine(Failure);
            return false;
        }
    }
}
