using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class PortYardTests
{
    private static readonly Cell Port = new(3881, -1983);

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    // At H96 the navigator has a hull, but the mate needs two hours of
    // sleep. The shipyard can work while the crew is incomplete.
    internal static World AtYard(RuleSet rules = RuleSet.PortYards, bool dry = true,
        int? storedAt = null, bool distant = false)
    {
        var state = SeaRouteTests.Harbour(SeaRouteTests.FoundPort(rules), dry: dry).Observe();
        var port = state.Camps![0];
        var bed = port with
        {
            Reserve = storedAt is int picked
                ? [new(0, new(0, picked, picked)), new(1, new(0, picked, picked))]
                : null,
            Origin = distant ? port.Origin! with { From = Port with { X = Port.X - 1401 } } : port.Origin
        };
        var sleeper = state.People[0] with
        {
            Fatigue = 24,
            Detour = 0,
            Goal = new(Act.SleepUnderRoof, "Resting after the crossing.", state.Tick)
        };
        return Resume(state with { Camps = [bed, state.Camps[1]], People = [sleeper, state.People[1]] });
    }

    [Fact]
    public void BuildBeforeTheMateWakesAndOnlyPackWhenTheCrewIsReady()
    {
        var old = AtYard(RuleSet.SeaRoutes);
        old.Advance();
        Assert.Null(old.Observe().Camps![0].Freighter);
        Assert.Equal(1, old.Observe().Camps![0].Shelter!.Branches);

        var world = AtYard();
        world.Advance();
        var frame = world.Observe();
        Assert.Equal(new Freighter(1, 97), frame.Camps![0].Freighter);
        Assert.Equal(0, frame.Camps[0].Shelter!.Branches);
        Assert.NotNull(frame.People[1].Boat);
        Assert.Null(frame.People[1].Crossing);
        world.Advance();
        var ship = world.Observe();
        Assert.Equal(new HullFitting(1, 98), ship.Camps![0].Freighter!.Hull);
        Assert.Null(ship.People[1].Boat);
        Assert.Equal(3, ship.Patches.Single(p => p.Site == Port).Portions);
        Assert.DoesNotContain(ship.Events, e => e.Code == Act.ProvisionedShip);
        world.Advance();
        var departure = world.Observe();
        Assert.Null(departure.Camps![0].Freighter);
        Assert.Equal(1, departure.Patches.Single(p => p.Site == Port).Portions);
        Assert.Single(departure.Events, e => e.Code == Act.ProvisionedShip);
        Assert.All(departure.People, p => Assert.Equal(99, p.Crossing!.Since));
        var arrival = SeaRouteTests.Cross(world);
        Assert.Contains(arrival.Events, e => e.Code == Act.SuppliedPort && e.CampSite == Port);
        Assert.Single(arrival.Events, e => e.Code == Act.StartedFreighter);
        Assert.Single(arrival.Events, e => e.Code == Act.FittedHull);
    }

    [Fact]
    public void AFullShelfCanRunOutBeforeTheShipReturns()
    {
        var fresh = AtYard(storedAt: 96);
        fresh.Advance();
        Assert.Null(fresh.Observe().Camps![0].Freighter);
        var aging = AtYard(storedAt: 75);
        aging.Advance();
        var view = aging.Observe();
        Assert.NotNull(view.Camps![0].Freighter);
        Assert.Equal(2, view.Camps[0].Reserve!.Length);
        Assert.All(view.Camps[0].Reserve!, portion => Assert.Equal(75, portion.Food.PackedAt));
    }

    [Fact]
    public void TheReturnChartAndCrewSkillsLimitTheRange()
    {
        var far = AtYard(distant: true);
        far.Advance();
        var earlier = far.Observe();
        Assert.Null(earlier.Camps![0].Freighter);
        Assert.Equal(1, earlier.Camps[0].Shelter!.Branches);
        var fresh = AtYard(dry: false);
        for (int i = 0; i < 3; i++) fresh.Advance();
        var waiting = fresh.Observe();
        Assert.NotNull(waiting.Camps![0].Freighter?.Hull);
        Assert.DoesNotContain(waiting.Events, e => e.Code == Act.PlannedSupplyRun);
    }

    [Fact]
    public void ShoreWoodIsSpentOnceAndTheWithdrawalSurvivesJournalReplay()
    {
        var frame = AtYard();
        frame.Advance();
        var before = frame.Observe();
        var source = before.People[1] with { Boat = null };
        var fitting = Resume(before with { People = [before.People[0], source] });
        fitting.Advance();
        var fitted = fitting.Observe();
        Assert.Contains(fitted.Events, e => e.Code == Act.FittedHull && e.RiverStep == Port);
        var replay = Resume(fitted);
        Assert.Contains(replay.CaptureKeyframe().Withdrawals!.Materials, m => m.Key == Port && m.Value == 98);
        replay.Advance();
        Assert.Contains(replay.Observe().Events, e => e.Code == Act.ProvisionedShip);
        Assert.Contains(replay.CaptureKeyframe().Withdrawals!.Materials, m => m.Key == Port && m.Value == 98);
    }

    [Fact]
    public void TheYardFallsIntoRuinWithThePort()
    {
        var yard = AtYard();
        yard.Advance();
        var frame = yard.Observe();
        var abandoned = frame.Camps![0] with { LastUsed = frame.Tick - 47, DecayHours = 48 };
        var world = Resume(frame with { Camps = [abandoned, frame.Camps[1]] });
        world.Advance();
        world.Advance();
        var after = world.Observe();
        Assert.Null(after.Camps![0].Freighter);
        Assert.Single(after.Events, e => e.Code == Act.LostFreighter && e.CampSite == Port);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.FittedHull);
    }

    [Fact]
    public void AMealClaimLeavesThePaidHullForAnotherDay()
    {
        var world = AtYard();
        world.Advance();
        world.Advance();
        var ready = world.Observe();
        var tree = ready.Patches.Single(p => p.Site == Port);
        var visitor = ready.People[0] with
        {
            Id = 2,
            Base = null,
            Hunger = 60,
            Thirst = 0,
            Fatigue = 0,
            Memory = [new(tree.Id, 3, ready.Tick)]
        };
        var competing = Resume(ready with
        {
            People = [.. ready.People, visitor],
            Shelters = [.. ready.Shelters!, ready.Shelters![0]]
        });
        competing.Advance();
        var after = competing.Observe();
        Assert.Contains(after.Events, e => e.Code == Act.FailedCrossing && e.Tick == 99);
        Assert.Equal(Act.Ate, after.People[2].Goal.Code);
        Assert.Equal(2, after.Patches[tree.Id].Portions);
        Assert.Equal(ready.Camps![0].Freighter, after.Camps![0].Freighter);
        Assert.All(after.People, p => Assert.Null(p.Crossing));
    }
}
