using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class PortWatchTests
{
    // Use the same two-person crossing, then resume at the far shore after
    // a longer outward passage. The port has one day left before collapse.
    internal static World OnWatch(bool neighbor, int hunger = World.Hungry - 2,
        RuleSet rules = RuleSet.PortWatch, bool unattended = false)
    {
        var voyage = PortYardTests.AtYard(rules);
        for (int i = 0; i < 60 && voyage.Observe().People[1].Cargo == null; i++) voyage.Advance();
        var state = voyage.Observe();
        var captain = state.People[1];
        Assert.NotNull(captain.Cargo);
        var port = state.Camps![0];
        Assert.Equal(rules.HasPortWatch ? 99 : (int?)null, port.SupplyRun);
        int hour = port.LastUsed + port.DecayHours - 25;
        var next = state.Camps[1] with { LastUsed = hour };
        var home = neighbor ? next.Site : port.Site;
        var fruit = state.Patches.Single(p => p.Site == port.Site);
        var worker = state.People[0] with
        {
            Id = 2,
            At = home,
            Home = next.Site,
            Trail = [next.Site, port.Site],
            Base = new(home, fruit.Id, port.Founded),
            Crossing = null,
            Hunger = hunger,
            Fatigue = 0,
            Thirst = 0,
            Goal = new(Act.AtCamp, "At the bed.", hour),
            Memory = [new(fruit.Id, 1, hour)]
        };
        var world = new World(state.Seed, rules: rules) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(world, state with
        {
            Tick = hour,
            Camps = neighbor ? [port, next] : [port],
            People = unattended ? state.People : [.. state.People, worker],
            Shelters = unattended ? state.Shelters : [.. state.Shelters!, state.Shelters![0]]
        });
        return world;
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void ARealHourOfWorkKeepsTheShelfUsableButTheWorkerStillNeedsFood(bool neighbor, int fatigue)
    {
        var world = OnWatch(neighbor);
        world.Advance();
        var visit = world.Observe();
        var port = visit.Camps![0];
        var worker = visit.People[2];
        Assert.Equal(visit.Tick, port.LastUsed);
        Assert.Equal(Act.TendedLanding, worker.Goal.Code);
        Assert.Equal(fatigue, worker.Fatigue);
        Assert.Equal(World.Hungry - 1, worker.Hunger);
        Assert.Equal(worker.Base!.Site, worker.At);
        Assert.Equal(neighbor, worker.At != port.Site);
        Assert.Single(visit.Events, e => e.Code == Act.RequestedUpkeep && e.CampSite == port.Site);
        Assert.Single(visit.Events, e => e.Code == Act.TendedLanding && e.PersonId == 2 && e.CampSite == port.Site);
        world.Advance();
        var meal = world.Observe();
        Assert.Equal(Act.Ate, meal.People[2].Goal.Code);
        Assert.Equal(0, meal.Patches.Single(p => p.Site == port.Site).Portions);

        var arrival = SeaRouteTests.Cross(world);
        Assert.Null(arrival.Camps![0].SupplyRun);
        Assert.Contains(arrival.Events, e => e.Code == Act.SuppliedPort && e.CampSite == port.Site);
        Assert.Single(arrival.Events, e => e.Code == Act.TendedLanding);
    }

    [Fact]
    public void TheChartAloneCannotStopDecay()
    {
        var empty = SeaRouteTests.Cross(OnWatch(false, unattended: true));
        Assert.True(empty.Camps![0].IsRuin(empty.Tick));
        Assert.Null(empty.Camps[0].SupplyRun);
        Assert.Contains(empty.Events, e => e.Code == Act.LostShipment);
        Assert.DoesNotContain(empty.Events, e => e.Code is Act.SuppliedPort or Act.TendedLanding);
    }

    [Fact]
    public void AnImpossibleRequestCannotSummonAWorkerAfterReopening()
    {
        var saved = OnWatch(false).Observe();
        var future = saved.Camps![0] with { SupplyRun = saved.Tick + 1 };
        var world = new World(saved.Seed, rules: saved.Level);
        Assert.Throws<InvalidDataException>(() => World.ReplayIndex.Resume(world, saved with { Camps = [future] }));
    }

    [Fact]
    public void AMealComesFirstAndTheOldRulesLeaveTheLandingAlone()
    {
        var hungry = OnWatch(true, World.Hungry - 1);
        hungry.Advance();
        var meal = hungry.Observe();
        Assert.Equal(Act.Ate, meal.People[2].Goal.Code);
        Assert.DoesNotContain(meal.Events, e => e.Code == Act.TendedLanding);
        var old = SeaRouteTests.Cross(OnWatch(true, rules: RuleSet.PortYards));
        Assert.DoesNotContain(old.Events, e => e.Code is Act.RequestedUpkeep or Act.TendedLanding);
        Assert.True(old.Camps![0].IsRuin(old.Tick));
    }
}
