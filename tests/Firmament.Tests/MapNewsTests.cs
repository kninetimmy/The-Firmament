using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class MapNewsTests
{
    [Fact]
    public void EqualIncidentsAtDifferentPositionsSurviveWrapAndReseed()
    {
        var state = new World().Observe();
        var first = state.Events[0];
        var other = state.Events.First(e => e.PersonId != first.PersonId);
        var ring = new RecentRing();
        ring.Seed(100, [first, other, first, first, first, first, first]);
        var next = first with { Tick = 1 };
        ring.Add(next);
        ring.Add(next);
        Assert.Equal([first, first, first, first, next, next], ring.ForMap(first.PersonId));
        Assert.Equal([other, next], ring.ForMap(other.PersonId));
        ring.Add(other);
        Assert.Equal([first, first, first, first, next, next, other], ring.ForMap(first.PersonId));
        Assert.Equal([other, other], ring.ForMap(other.PersonId));
        Assert.Equal([other], ring.ForMap(state.People.Length - 1));
        ring.Seed(0, []);
        Assert.Empty(ring.ForMap(first.PersonId));
    }

    private sealed class Page(Incident incident, bool readable = true) : IIncidentPage
    {
        public IReadOnlyList<int> People => [incident.PersonId];
        public IReadOnlyList<Incident> Read() => readable ? [.. Enumerable.Repeat(incident, PagedJournal.PageSize)]
            : throw new InvalidOperationException("Decoded a page without the selected person.");
    }

    [Fact]
    public void EmptyTailStillHasGlobalNewsAndSkipsUnrelatedPages()
    {
        var world = new World();
        var state = world.Observe();
        var first = state.Events[0];
        var last = state.Events.First(e => e.PersonId != first.PersonId);
        var journal = new PagedJournal([new Page(first), new Page(last, readable: false), new Page(last)], []);
        World.ReplayIndex.Resume(world, state with { Events = journal });
        var clock = new ValleyClock(world, null, ClockMode.Paused);
        var update = new MapFeed().Read(clock.ForMap(first.PersonId), "a", null);
        Assert.Equal([first, first, first, first, first, first, last], update.World.Events);
    }

    [Fact]
    public void ComparingUnchangedPlotsDoesNotCloneEachShelter()
    {
        var plots = Enumerable.Range(0, 4096).Select(i => new ShelterPlot(new(i, 0), [Corner.NW], 1, false, [])).ToArray();
        var state = new World().Observe() with { Shelters = plots };
        var feed = new MapFeed();
        feed.Read(state, "a", null, 0);
        var next = state with { Tick = 1, Shelters = Array.ConvertAll(plots, plot => plot.Copy()) };
        next.Shelters![7].Forks[0] = Corner.SE;

        long start = GC.GetAllocatedBytesForCurrentThread();
        var update = feed.Read(next, "b", "a", 0);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(bytes < 64 * 1024, $"Comparing plots allocated {bytes} bytes.");
        Assert.Equal(7, Assert.Single(update.Shelters!.Edits).Key);
    }
}
