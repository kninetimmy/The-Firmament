using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void MapNewsMatchesFullTrailsAcrossSkippedPollsFoundingAndRestore()
    {
        var feed = new MapFeed();
        var reference = new MapFeed();
        string? from = null;
        void Compare(ValleyClock clock, int? person, int expectedId)
        {
            var selection = clock.ForMap(person);
            Assert.NotNull(selection.News);
            var recent = ValleyClock.Recent(clock.Published);
            var live = clock.Recent();
            Assert.Equal(recent.Events, live.Events);
            Assert.Same(live, clock.Recent());
            var expected = reference.Read(recent, clock.RecentTag, from, person);
            var update = feed.Read(selection, clock.RecentTag, from);
            Assert.Same(clock.Published.People[expectedId], update.Detail);
            Assert.Equal(recent.Events.Where((e, i) => e.PersonId == expectedId || i == recent.Events.Count - 1),
                update.World.Events);
            Assert.Equal(JsonSerializer.Serialize(expected, MapFeed.Options), JsonSerializer.Serialize(update, MapFeed.Options));
            from = update.Revision;
        }

        int founder;
        using (var session = Found(1427, RuleSet.Ages, regrowth: false))
        {
            var clock = session.Clock;
            Compare(clock, null, 0);
            var early = clock.ForMap(0);
            var original = early.News!.ToArray();
            session.Run(369);
            Assert.Equal(original, early.News);
            Compare(clock, -1, 0);
            Assert.Null(clock.BeginNewAge(1));
            founder = Assert.Single(clock.Published.NewAges!).FirstId;
            Assert.Contains(clock.Recent().Events, e => e.PersonId == 0 && e.Tick < clock.Published.Tick);
            Compare(clock, null, founder);
            Compare(clock, clock.Published.People.Length, founder);
            Compare(clock, 0, 0);
            session.Store.Settle(session.World);
        }

        using var reopened = Reopen();
        Assert.Equal(0, reopened.Replayed);
        Compare(reopened.Clock, null, founder);
        reopened.Run(8);
        Compare(reopened.Clock, 0, 0);
        Compare(reopened.Clock, founder, founder);
        Assert.Equal(ValleyClock.Recent(reopened.Clock.Published).Events, reopened.Clock.Recent().Events);
    }

    [Fact]
    public void MapNewsNeverUsesTheRingFromARejectedHour()
    {
        using (var session = Found(World.DemoSeed, RuleSet.Valley))
            session.Store.Settle(session.World);
        Edit("""
            CREATE TRIGGER refuse_hour BEFORE INSERT ON history WHEN NEW.hour = 3
            BEGIN SELECT RAISE(ABORT, 'checkpoint refused'); END;
            """);
        using var reopened = Reopen();
        reopened.Run(2);
        var clock = reopened.Clock;
        var committed = clock.Published;
        clock.Advance();
        Assert.Contains("checkpoint refused", clock.Failure);
        Assert.True(reopened.World.ReadJournal().Events.Count > committed.IncidentCount);
        Assert.Same(committed, clock.Published);
        Assert.Null(reopened.Store.MapNews(committed, 0));
        Assert.Null(reopened.Store.RecentNews(committed));
        var selection = clock.ForMap(0);
        Assert.Null(selection.News);
        var map = new MapFeed().Read(selection, clock.RecentTag, null);
        var recent = ValleyClock.Recent(committed);
        Assert.Equal(recent.Events, clock.Recent().Events);
        Assert.Equal(recent.Events.Where((e, i) => e.PersonId == 0 || i == recent.Events.Count - 1), map.World.Events);
    }

    [Fact]
    public void MapNewsFallsBackWhenASnapshotOnlySaveLeavesTheRingBehind()
    {
        using var session = Found(World.DemoSeed, RuleSet.Valley);
        session.World.Advance();
        session.Store.Save(session.World.Observe());
        var clock = new ValleyClock(session.World, session.Store, ClockMode.Running);
        var selection = clock.ForMap(0);
        Assert.Null(selection.News);
        Assert.Null(session.Store.RecentNews(clock.Published));
        Assert.Equal(ValleyClock.Recent(clock.Published).Events, clock.Recent().Events);
        var update = new MapFeed().Read(selection, clock.RecentTag, null);
        Assert.Equal(clock.Published.Events[^1], update.World.Events[^1]);
        clock.Advance();
        var recent = ValleyClock.Recent(clock.Published);
        Assert.Equal(recent.Events, clock.Recent().Events);
        Assert.Equal(recent.Events.Where((e, i) => e.PersonId == 0 || i == recent.Events.Count - 1), clock.ForMap(0).News);
    }

    [Fact]
    public void MapNewsUsesThePublishedJournalWithoutBackgroundCheckpoints()
    {
        using var store = new WorldStore(Save, create: true);
        var world = new World();
        store.Initialize(world.Observe(), ClockMode.Running, legacy: true);
        var legacy = new ValleyClock(world, store, ClockMode.Running);
        var transient = new ValleyClock(new World(), null, ClockMode.Running);
        for (int i = 0; i < 32; i++)
        {
            legacy.Advance();
            transient.Advance();
        }
        Assert.Null(legacy.Failure);
        var recent = ValleyClock.Recent(transient.Published);
        var expected = recent.Events.Where((e, i) => e.PersonId == 1 || i == recent.Events.Count - 1);
        foreach (var clock in new[] { transient, legacy })
        {
            var view = clock.ForMap(1);
            Assert.Null(view.News);
            Assert.Equal(expected, new MapFeed().Read(view, clock.RecentTag, null).World.Events);
        }
    }
}
