using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CaravanReturnTests
{
    private static Snapshot OnRoad(RuleSet level, int capacity = 3)
    {
        const int hour = 340;
        var start = new World(1422, rules: level).Observe();
        var bank = new Cell(12, 7);
        var course = Enumerable.Range(0, 7).Select(i => new Cell(bank.X - i, bank.Y)).ToImmutableList();
        var stores = Enumerable.Range(0, capacity).Select(i =>
            new Provision(i, hour - 20 + i * 2) { DriedAt = hour - 19 + i * 2 }).ToImmutableArray();
        var traveler = start.People[0] with
        {
            At = course[^1],
            Home = bank,
            Base = null,
            Trail = null,
            ParentId = null,
            BornAt = -30 * Frontier.HoursPerYear,
            Memory = [],
            Hunger = 38,
            Thirst = 88,
            Fatigue = 0,
            Goal = new(Act.FollowedRoad, "West from the river.", hour),
            Mount = capacity == 5 ? new(1, 2, 3) : null,
            LastTrekAt = hour - 20,
            Trek = new(hour - 20, bank, 0, null, null, 2) { Caravan = new("Looking for room.", course, stores) }
        };
        return start with
        {
            Tick = hour,
            Events = [],
            People = [traveler, .. start.People.Skip(1).Select(p => p with { Goal = new(Act.Died, "Before this trip.", 0) })]
        };
    }

    private static World Resume(Snapshot snapshot, int workers = 1)
    {
        var world = new World(snapshot.Seed, rules: snapshot.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(world, snapshot);
        return world;
    }

    private static Person Step(World world)
    {
        world.Advance();
        return world.Observe().People[0];
    }

    private static ((Person Person, int? Claim)[] Plans, Incident[]?[] Notes) PlanAhead(Snapshot start, int workers)
    {
        var plans = new (Person Person, int? Claim)[start.People.Length];
        var notes = typeof(World).GetMethod("PlanIndependent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(Resume(start), [new Person?[plans.Length], plans, workers]);
        return (plans, (Incident[]?[])notes!);
    }

    [Theory]
    [InlineData(RuleSet.GrowerFirst, 2)]
    [InlineData(RuleSet.Territories, 8)]
    public void ACaravanAndChildCanWalkAheadOfTheFirstPacker(RuleSet rules, int workers)
    {
        var start = OnRoad(rules);
        var adult = start.People[0] with { Hunger = 0, Thirst = 0 };
        var trek = adult.Trek!;
        var empty = trek.Caravan! with { Stores = [] };
        var child = start.People[1] with
        {
            At = adult.At,
            BornAt = start.Tick - 2,
            ParentId = adult.Id,
            Hunger = 0,
            Goal = new(Act.InCare, "On the road together.", start.Tick)
        };
        Person Traveler(int id, int hunger) => adult with
        {
            Id = id,
            Name = start.People[id].Name,
            Hunger = hunger,
            Trek = trek with { LeaderId = id, Caravan = empty }
        };
        start = start with
        {
            People = [adult, child, Traveler(2, 0), Traveler(3, 0), Traveler(4, World.Hungry), .. start.People.Skip(5)],
            Patches = [new(0, "Roadside fruit", adult.At, 3, 3, 24), .. start.Patches[1..3]]
        };

        // The meal claim wins first. Only the earlier packer can take a spare.
        var parallel = Resume(start, workers);
        DeepState.SameAhead(Resume(start), parallel, 1);
        var after = parallel.Observe();
        Assert.Equal(new Cell(5, 7), after.People[0].At);
        Assert.Equal(after.People[0].At, after.People[1].At);
        Assert.Equal(Act.PackedCaravan, after.People[2].Goal.Code);
        Assert.Equal(Act.NoSurplus, after.People[3].Goal.Code);
        Assert.Equal(Act.Ate, after.People[4].Goal.Code);
        Assert.Equal(1, after.Patches[0].Portions);

        var (plans, _) = PlanAhead(start, workers);
        Assert.Equal([0, 1], plans.Take(5).Where(p => p.Person != null).Select(p => p.Person.Id));
        Assert.Equal(after.People[0].At, plans[0].Person.At);
        Assert.Equal(plans[0].Person.At, plans[1].Person.At);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void LeavingTheRoadDoesNotDiscardOrRefreshTheLoad(int capacity)
    {
        var start = OnRoad(RuleSet.CaravanReturns, capacity);
        var stores = start.People[0].Trek!.Caravan!.Stores;
        var world = Resume(start);
        var turned = Step(world);
        Assert.Equal(Act.AbandonedRoad, turned.Goal.Code);
        Assert.Equal(stores, turned.Trek?.Caravan?.Stores);
        var ate = Step(world);
        Assert.Equal(Act.AteSupplies, ate.Goal.Code);
        Assert.Equal(0, ate.Hunger);
        Assert.Equal(stores[0].PatchId, ate.Goal.PatchId);
        Assert.Equal(stores.RemoveAt(0).AsEnumerable(), ate.Trek!.Caravan!.Stores);
        var walking = Step(world);
        Assert.Equal(Act.SeekWater, walking.Goal.Code);
        Assert.Equal(new Cell(7, 7), walking.At);
        Assert.Equal(ate.Trek.Caravan.Stores, walking.Trek!.Caravan!.Stores);
    }

    [Fact]
    public void AChildGetsOneShareAndAnExpiredPortionCannotFeedEitherTraveler()
    {
        var start = OnRoad(RuleSet.CaravanReturns, 5);
        var adult = start.People[0];
        var trek = adult.Trek!;
        var trip = trek.Caravan!;
        var first = new Provision(0, start.Tick + 2 - Provision.DriedHours) { DriedAt = 7 };
        start.People[0] = adult with
        {
            Hunger = 0,
            Trek = trek with { Since = first.PackedAt, Caravan = trip with { Stores = trip.Stores.SetItem(0, first) } }
        };
        start.People[1] = start.People[1] with
        {
            At = adult.At,
            BornAt = start.Tick - 2,
            ParentId = adult.Id,
            Goal = new(Act.InCare, "Traveling together.", start.Tick),
            Hunger = 39,
            Thirst = adult.Thirst
        };
        var world = Resume(start);
        Assert.Equal(Act.AbandonedRoad, Step(world).Goal.Code);
        var sharing = Step(world);
        Assert.Equal(Act.SavedShare, sharing.Goal.Code);
        Assert.Equal(1, sharing.Goal.PatchId);
        Assert.Equal(trip.Stores.Skip(2), sharing.Trek!.Caravan!.Stores);
        var lost = Assert.Single(world.ReadJournal().Events, e => e.Code == Act.LostRation);
        Assert.Equal(first.PatchId, lost.PatchId);
        Assert.Equal(first.SpoilsAt, lost.Tick);
        Assert.Equal(Act.Feed, Step(world).Goal.Code);
        var fed = world.Observe().People[1];
        Assert.Equal(Act.Fed, fed.Goal.Code);
        Assert.Equal(20, fed.Hunger);
        var walking = Step(world);
        Assert.Equal(Act.SeekWater, walking.Goal.Code);
        Assert.Equal(walking.At, world.Observe().People[1].At);
        Assert.Equal(sharing.Trek.Caravan.Stores, walking.Trek!.Caravan!.Stores);
    }

    [Fact]
    public void TurnBeforeAnotherOutwardStepWouldSpendTheWayBack()
    {
        var start = OnRoad(RuleSet.CaravanReturns);
        // Six cool steps to the river. A step west, back here and the walk cost 16 thirst.
        start.People[0] = start.People[0] with { Hunger = 0, Thirst = 82 };
        var earlier = Resume(OnRoad(RuleSet.PortMemories) with { People = start.People });
        Assert.Equal(new Cell(5, 7), Step(earlier).At);
        var world = Resume(start);
        var turn = Step(world);
        Assert.Equal(Act.AbandonedRoad, turn.Goal.Code);
        Assert.Equal(start.People[0].At, turn.At);
        var resumed = Resume(world.Observe(), 3);
        for (int x = 7; x <= 12; x++)
        {
            var step = Step(world);
            Assert.Equal(Act.SeekWater, step.Goal.Code);
            Assert.Equal(new Cell(x, 7), step.At);
            Assert.True(step.Thirst < 100);
            Step(resumed);
        }
        var drank = Step(world);
        Step(resumed);
        Assert.Equal(Act.Drank, drank.Goal.Code);
        Assert.Equal(0, drank.Thirst);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(resumed.Observe()));
        var filled = Step(world);
        Assert.Equal(Act.FilledSkins, filled.Goal.Code);
        Assert.Equal(start.People[0].LastTrekAt, filled.LastTrekAt);
        Assert.Equal(start.People[0].Trek!.Caravan!.Stores, filled.Trek!.Caravan!.Stores);
        Assert.NotEqual(new Cell(11, 7), Step(world).At);
    }

    private static readonly Cell WellSite = new(496, -2960);

    [Fact]
    public void TheNextCaravanCanDrinkAtTheNewWellInsteadOfUsingItsLastSkin()
    {
        var start = OnRoad(RuleSet.Territories);
        var inland = WellSite with { X = WellSite.X + 1 };
        Person Traveler(int id, int drinks) => start.People[0] with
        {
            Id = id,
            Name = start.People[id].Name,
            At = WellSite,
            Home = inland,
            Trail = [inland, WellSite],
            Hunger = 0,
            Thirst = 44,
            Trek = new(start.Tick - 2, inland, id, null, null, 2)
            {
                Caravan = new("Looking for water.", [inland, WellSite], [], drinks)
            }
        };
        start.People[1] = Traveler(1, 0);
        start.People[2] = Traveler(2, 1);

        // Force one reader to handle the coastal group and then the distant walker.
        // The first sight of salt water must not leak into the walker's journal.
        var (plans, notes) = PlanAhead(start, 1);
        Assert.Null(plans[1].Person);
        Assert.Null(plans[2].Person);
        Assert.NotNull(plans[0].Person);
        Assert.NotNull(notes[0]);
        Assert.All(notes[0]!, e => Assert.Equal(0, e.PersonId));

        var parallel = Resume(start, 4);
        DeepState.SameAhead(Resume(start), parallel, 1);
        var after = parallel.Observe();
        Assert.Equal(Act.DugWell, after.People[1].Goal.Code);
        Assert.Equal(Act.Drank, after.People[2].Goal.Code);
        Assert.Equal(1, after.People[2].Trek!.Caravan!.Drinks);
        Assert.Equal([1, 2], after.Events.Where(e => e.Code == Act.ReachedCoast).Select(e => e.PersonId));
    }

    private static Snapshot DryTrail(bool knowsWell = true, bool stillWet = true)
    {
        var start = OnRoad(RuleSet.CaravanReturns);
        var p = start.People[0];
        var path = Enumerable.Range(0, 95).Select(i => WellSite with { X = WellSite.X + i }).ToImmutableList();
        var trek = p.Trek!;
        start.People[0] = p with
        {
            At = path[^1],
            Home = WellSite,
            Trail = [.. path],
            DryDigs = [.. path.Skip(1)],
            KnownWells = knowsWell ? [WellSite] : default,
            Hunger = 29,
            LastTrekAt = start.Tick - 120,
            Trek = trek with { Since = start.Tick - 120, From = WellSite, Heading = 0, Caravan = trek.Caravan! with { Course = path } }
        };
        var well = new Camp(WellSite, 0, 330, 330, 0, 72)
        {
            Shelter = new(WellSite, [], 0, false, []),
            Well = new(0, 330) { Stage = Well.Hole }
        };
        return start with { Camps = stillWet ? [well] : [] };
    }

    [Fact]
    public void ThreeRoadMealsCarryTheTravelerAcrossNinetyFourDrySteps()
    {
        var start = DryTrail();
        var world = Resume(start);
        var turned = Step(world);
        Assert.Equal(Act.AbandonedRoad, turned.Goal.Code);
        Assert.True(turned.Trek!.Caravan!.ReturningForWater);
        var midway = Step(world);
        Assert.Equal(Act.SeekWater, midway.Goal.Code);
        Assert.Contains("94 steps", midway.Goal.Reason);
        var resumed = Resume(world.Observe(), 3);
        for (int i = 0; i < 97; i++)
        {
            world.Advance();
            resumed.Advance();
        }
        var after = world.Observe();
        var arrived = after.People[0];
        Assert.Equal(WellSite, arrived.At);
        Assert.Equal(Act.Drank, arrived.Goal.Code);
        Assert.Null(arrived.Trek);
        Assert.Equal(0, arrived.Thirst);
        Assert.Equal([0, 1, 2], after.Events.Where(e => e.Code == Act.AteSupplies).Select(e => e.PatchId));
        Assert.DoesNotContain(after.Events, e => e.Code is Act.OutOfLeads or Act.PackedCaravan);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(resumed.Observe()));
    }

    [Fact]
    public void ARemoteWellCanBeRememberedWronglyButCannotBeGuessed()
    {
        var wet = DryTrail();
        var dry = DryTrail(stillWet: false);
        var unknown = DryTrail(knowsWell: false);
        foreach (var state in new[] { wet, dry, unknown })
        {
            var walker = state.People[0];
            state.People[0] = walker with { Thirst = 60, Hunger = 0 };
        }
        var remembered = Step(Resume(wet));
        Assert.Equal(Act.AbandonedRoad, remembered.Goal.Code);
        Assert.Equal(remembered.Goal, Step(Resume(dry)).Goal);
        Assert.Equal(Act.FollowedRoad, Step(Resume(unknown)).Goal.Code);
    }

    [Fact]
    public void ADeathEndsTheReturnWithNoSecondPack()
    {
        var world = Resume(OnRoad(RuleSet.CaravanReturns));
        Step(world);
        var turn = world.Observe();
        turn.People[0] = turn.People[0] with { BornAt = -90 * Frontier.HoursPerYear };
        var dead = Step(Resume(turn));
        Assert.True(dead.Dead);
        Assert.Null(dead.Trek);
    }

    [Fact]
    public void AReturnBudgetsTimeToUseASkinAndEatBeforeReachingTheBank()
    {
        var world = new World(1422, rules: RuleSet.CaravanReturns);
        for (int i = 0; i < 70; i++) world.Advance();
        const int id = 113;
        var turning = world.Observe();
        Assert.True(turning.People[id].Trek!.Caravan!.ReturningForWater);
        var restored = World.Restore(turning);
        var traveler = turning.People[id];
        for (int i = 0; i < 65 && traveler.Goal.Code != Act.Drank; i++)
        {
            world.Advance();
            restored.Advance();
            traveler = world.Observe().People[id];
            Assert.True(traveler.Thirst < 100);
        }
        Assert.Equal(Act.Drank, traveler.Goal.Code);
        Assert.False(traveler.Trek!.Caravan!.ReturningForWater);
        Assert.Equal(turning.People[id].Trek!.From, traveler.At);
        var after = world.Observe();
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(restored.Observe()));
        Assert.Equal(JsonSerializer.Serialize(turning),
            JsonSerializer.Serialize(World.Revisit(after, turning.Tick, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void ACheckpointCannotStartAReturnUnderOlderRulesOrWithTwoCopiesOfAFruit()
    {
        var world = Resume(OnRoad(RuleSet.CaravanReturns));
        Step(world);
        var turn = world.Observe();
        Assert.Throws<InvalidDataException>(() => Resume(turn with { Rules = RuleSet.PortMemories.Label() }));
        var walker = turn.People[0];
        var trek = walker.Trek!;
        var load = trek.Caravan!;
        var duplicate = load with { Stores = load.Stores.SetItem(1, load.Stores[0]) };
        turn.People[0] = walker with { Trek = trek with { Caravan = duplicate } };
        Assert.Throws<InvalidDataException>(() => Resume(turn));
    }

    [Fact]
    public void AMerchantWhoFindsWaterOffTheRoadHeadsHomeInsteadOfTrading()
    {
        var start = OnRoad(RuleSet.CaravanReturns);
        var person = start.People[0];
        var trek = person.Trek!;
        var trip = trek.Caravan!;
        var path = Enumerable.Range(6, 4).Select(x => new Cell(x, 7)).ToImmutableList();
        start.People[0] = person with
        {
            Hunger = 0,
            Road = new(0, 300, path),
            Trek = trek with { From = path[^1], Caravan = trip with { Course = [path[^1]], Trade = new(0) } }
        };
        var world = Resume(start);
        Assert.Equal(Act.AbandonedRoad, Step(world).Goal.Code);
        for (int i = 0; i < 6; i++) world.Advance();
        Assert.Equal(Act.Drank, Step(world).Goal.Code);
        Assert.Equal(Act.FilledSkins, Step(world).Goal.Code);
        for (int x = 11; x >= 9; x--) Assert.Equal(new Cell(x, 7), Step(world).At);
        Assert.Equal(Act.ReturnedFromTrade, Step(world).Goal.Code);
        Assert.DoesNotContain(world.ReadJournal().Events, e => e.Code is Act.Bought or Act.MissedTrade);
    }

    [Fact]
    public void AChildsShareDoesNotRefreshTheFollowingPortion()
    {
        var start = OnRoad(RuleSet.CaravanReturns, 5);
        var p = start.People[0];
        var trek = p.Trek!;
        var load = trek.Caravan!;
        // The first portion is eaten in its last hour; the second was packed two hours later.
        var stale = new Provision(1, 9) { DriedAt = 10 };
        var stores = load.Stores.SetItem(0, new(0, 7) { DriedAt = 8 }).SetItem(1, stale);
        start.People[0] = p with { Trek = trek with { Since = 7, Caravan = load with { Stores = stores } } };
        start.People[1] = start.People[1] with
        {
            At = p.At,
            BornAt = start.Tick - 2,
            ParentId = p.Id,
            Hunger = 25,
            Goal = new(Act.InCare, "With family.", start.Tick)
        };
        var world = Resume(start);
        Assert.Equal(Act.AbandonedRoad, Step(world).Goal.Code);
        Assert.Equal(Act.SavedShare, Step(world).Goal.Code);
        var feeding = Step(world);
        Assert.Equal(Act.Feed, feeding.Goal.Code);
        Assert.Equal(stores.Skip(1), feeding.Trek!.Caravan!.Stores);
        var resumed = Resume(world.Observe());
        Assert.Equal(Act.SeekWater, Step(resumed).Goal.Code);
        Assert.Equal(stores.Skip(2), Step(resumed).Trek!.Caravan!.Stores);
        Assert.Equal(stale.SpoilsAt, Assert.Single(resumed.ReadJournal().Events, e => e.Code == Act.LostRation).Tick);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DoNotCommitToAReturnWhenTheHoleOrTheLastMealWillNotLast(bool hole)
    {
        var start = DryTrail();
        var walker = start.People[0];
        var trek = walker.Trek!;
        var trip = trek.Caravan!;
        var old = new Provision(0, 7) { DriedAt = 8 };
        start.People[0] = walker with
        {
            Thirst = 60,
            WaterHoles = hole ? [new(WellSite, start.Tick + 20)] : default,
            Trek = hole ? trek : trek with { Since = 7, Caravan = trip with { Stores = [old] } }
        };
        Assert.Equal(Act.FollowedRoad, Step(Resume(start)).Goal.Code);
    }

    [Fact]
    public void ALostTrailEndsTheReturnOnceTheLastPortionSpoils()
    {
        var start = DryTrail(knowsWell: false);
        var walker = start.People[0];
        var trek = walker.Trek!;
        var trip = trek.Caravan!;
        var old = new Provision(0, 6) { DriedAt = 7 };
        start.People[0] = walker with { Trek = trek with { Since = 6, Caravan = trip with { Stores = [old] } } };
        var world = Resume(start);
        Assert.True(Step(world).Trek!.Caravan!.ReturningForWater);
        var searching = Step(world);
        Assert.Equal(Act.SeekWater, searching.Goal.Code);
        Assert.Null(searching.Trek);
        Assert.Single(world.ReadJournal().Events, e => e.Code == Act.LostRation);
    }

    [Fact]
    public void ASparePortionIsNotWorthMissingTheLastSafeTurn()
    {
        var start = OnRoad(RuleSet.CaravanReturns);
        var p = start.People[0];
        var trek = p.Trek!;
        var trip = trek.Caravan!;
        start.Patches[3] = start.Patches[3] with { Site = p.At };
        start.People[0] = p with
        {
            Hunger = 0,
            Thirst = 82,
            Trek = trek with { Caravan = trip with { Stores = trip.Stores[..2] } }
        };
        var world = Resume(start);
        var turning = Step(world);
        Assert.Contains(turning.Memory, m => m.PatchId == 3 && m.Tick == start.Tick + 1);
        Assert.Equal(Act.AbandonedRoad, turning.Goal.Code);
        Assert.Equal(start.Patches[3].Portions, world.Observe().Patches[3].Portions);
        Assert.Null(turning.Trek!.Food);
    }

    [Fact]
    public void EarlierTravelersLoseTheirStoresWhenTheyLeaveTheRoad()
    {
        var world = Resume(OnRoad(RuleSet.PortMemories));
        var stopped = Step(world);
        Assert.Equal(Act.AbandonedRoad, stopped.Goal.Code);
        Assert.Null(stopped.Trek);
        Assert.Equal(Act.SeekWater, Step(world).Goal.Code);
    }
}
