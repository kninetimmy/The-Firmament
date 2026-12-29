using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void ABuilderWhoFoundTwoStumpsCanReopenOnTheWayBackWithTheThirdStem()
    {
        const int seed = 2330, builder = 138, hour = 772;
        const RuleSet rules = RuleSet.RememberedTimber;
        var control = DeepState.Control(seed, rules, hour);
        var worker = control.Observe().People[builder];
        var trip = Assert.IsType<RebuildTrip>(worker.Rebuild);
        Assert.Equal(723, trip.Since);
        Assert.Equal(new Cell(22892, -1523), trip.Stem?.Site);
        Assert.Equal(trip.Stem!.Site, worker.TimberFrom);
        using (var first = Found(seed, rules))
        {
            first.Run(hour);
            first.Clock.Set(ClockMode.Suspended);
            Assert.Null(first.Clock.Failure);
        }

        using var log = new StringWriter();
        using var resumed = Reopen(log);
        Assert.True(resumed.Replayed == 0, log.ToString());
        var selected = new MapFeed().Read(resumed.Clock.ForMap(builder), "restored", null);
        Assert.Equal(trip, selected.Detail.Rebuild);
        Assert.True(selected.People.Added[builder].KnownStems.IsDefault);
        DeepState.SameAhead(control, resumed.World, 6);
        var events = resumed.World.ReadJournal().Events.Where(e => e.PersonId == builder && e.Tick >= trip.Since);
        Assert.Equal([729, 752], events.Where(e => e.Code == Act.MissedTimber).Select(e => e.Tick));
        Assert.Contains(events, e => e.Code == Act.ClearedRuin && e.CampSite == trip.Site && e.Tick == 778);
    }

    [Fact]
    public void ABuilderKeepsTheSamePoleAndDestinationAcrossASave()
    {
        const int seed = 2330, builder = 138, cut = 779;
        const RuleSet rules = RuleSet.ReclamationExpeditions;
        var control = DeepState.Control(seed, rules, cut);
        var worker = control.Observe().People[builder];
        var trip = Assert.IsType<RebuildTrip>(worker.Rebuild);
        Assert.NotNull(worker.TimberFrom);
        using (var first = Found(seed, rules))
        {
            first.Run(cut);
            first.Clock.Set(ClockMode.Suspended);
            Assert.Null(first.Clock.Failure);
        }

        using var log = new StringWriter();
        using var resumed = Reopen(log);
        Assert.True(resumed.Replayed == 0, log.ToString());
        var selected = new MapFeed().Read(resumed.Clock.ForMap(builder), "restored", null);
        Assert.Equal(trip, selected.Detail.Rebuild);
        Assert.Equal(worker.TimberFrom, selected.Detail.TimberFrom);
        Assert.Null(selected.People.Added[builder].Rebuild);
        DeepState.SameAhead(control, resumed.World, 15);
        var built = resumed.World.Observe();
        var camp = Assert.Single(built.Camps!, c => c.Site == trip.Site);
        Assert.True(camp.Shelter!.Covered);
        Assert.Null(camp.Debris);
        Assert.Equal(trip.FallenAt, camp.LastClearance!.Ruin.Tick);
        var history = ValleyClock.CampEvents(built, trip.Site, built.Tick).Where(e => e.PersonId == builder);
        Assert.Contains(history, e => e.Code == Act.ReturnedToRuin && e.Tick == 784);
        Assert.Contains(history, e => e.Code == Act.ClearedRuin && e.Tick == 785);
    }
}
