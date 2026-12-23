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

    [Fact]
    public void CompressedPageAndPersonIndexReadBackIndependently()
    {
        FileStream? file = null;
        using var archive = new IncidentArchive { Open = () => file = TemporaryStorage.Open() };
        var incidents = Enumerable.Range(0, PagedJournal.PageSize)
            .Select(id => new Incident(12, id % 7, Act.Saw, "A familiar pear tree.")).ToArray();
        byte[] bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(incidents, RecoveryCache.CacheJson);
        var page = archive.Store(bytes, incidents);
        Assert.NotNull(file);
        Assert.InRange(archive.DiskBytes, 1, bytes.Length - 1);
        Assert.Equal(Enumerable.Range(0, 7), page.People);
        Assert.Equal(incidents, page.Read());
        file.Position = 0;
        int first = file.ReadByte();
        file.Position = 0;
        file.WriteByte((byte)(first ^ 1));
        Assert.Throws<InvalidDataException>(() => page.People);
    }

    [Fact]
    public void DroppingAnOldReplayShortcutKeepsTheNewOneReadable()
    {
        var state = new World().Observe();
        long one;
        using (var sample = new ReplayArchive())
        {
            Assert.NotNull(sample.Store(state));
            one = sample.DiskBytes;
        }
        using var archive = new ReplayArchive(diskBudget: one);
        var old = archive.Store(state);
        var next = archive.Store(state);
        Assert.NotNull(old);
        Assert.NotNull(next);
        Assert.Null(old.Read());
        Assert.NotNull(next.Read());
        old.Release!();
        Assert.Equal(one, archive.DiskBytes);
        next.Release!();
        Assert.Equal(0, archive.DiskBytes);
        using var tooSmall = new ReplayArchive(diskBudget: one - 1);
        Assert.Null(tooSmall.Store(state));
        Assert.Equal(0, tooSmall.DiskBytes);
    }
}
