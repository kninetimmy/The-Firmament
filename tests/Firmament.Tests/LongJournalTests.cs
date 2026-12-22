using System.Collections.Immutable;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class LongJournalTests
{
    private sealed class Page(Incident entry) : IIncidentPage
    {
        private readonly Incident[] entries = Enumerable.Repeat(entry, PagedJournal.PageSize).ToArray();
        public IReadOnlyList<int> People => [entry.PersonId];
        public IReadOnlyList<Incident> Read() => entries;
    }

    [Fact]
    public void ARecentViewCanCrossTwoBillionIncidents()
    {
        // Share an immutable page so crossing the offset takes megabytes, not terabytes.
        var state = new World().Observe();
        var first = state.Events[0];
        var last = first with { Tick = 1 };
        var pages = ImmutableList.CreateRange(Enumerable.Repeat<IIncidentPage>(
            new Page(first), (int.MaxValue / PagedJournal.PageSize) + 1));
        var journal = new PagedJournal(pages, [last]);
        var view = state with { Tick = 1, People = [state.People[first.PersonId]], Events = journal };
        Assert.Equal((long)int.MaxValue + 2, view.IncidentCount);
        Assert.Equal([first, last], view.IncidentsFrom(int.MaxValue));
        Assert.Equal(last, Assert.Single(view.IncidentsFrom(view.IncidentCount - 1)));
        Assert.Empty(view.IncidentsFrom(view.IncidentCount));
        var recent = ValleyClock.Recent(view);
        Assert.Equal(6, recent.Events.Count);
        Assert.Equal(last, recent.Events[^1]);
    }
}
