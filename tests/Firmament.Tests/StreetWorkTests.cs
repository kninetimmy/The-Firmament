using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class StreetWorkTests
{
    private static readonly Cell East = new(5531, 5420);
    private static readonly Cell Junction = new(5530, 5420);
    private static readonly Cell West = new(5529, 5420);
    private static readonly Cell South = new(5530, 5421);
    private static readonly Footpath Worn = new(West, Junction, 9, 34, 0, SharedAt: 23);

    private static Snapshot BeforeWork()
    {
        var start = new World(2326, rules: RuleSet.SettlementStreets).Observe();
        Person Worker(int id, Cell at) => start.People[id] with
        {
            Home = at,
            At = at,
            Base = new(East, 0, 4),
            Trail = [East, Junction, West, South],
            Memory = [new(0, 6, 35)],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Goal = new(Act.Rested, "Awake by the lane.", 35)
        };
        var bed = new ShelterPlot(East, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        var camp = new Camp(East, 0, 4, 35, 8, 168)
        {
            Shelter = bed,
            Freight = new(3, 12, 14),
            Roadworks = new(18),
            Street = new(Junction, 3, 17, 21)
        };
        return start with
        {
            Tick = 35,
            People = [Worker(0, East), Worker(1, Junction)],
            Shelters = [new(East, [], 0, false, []), new(Junction, [], 0, false, [])],
            Camps = [camp],
            Patches = [new(0, "Wild pears", Junction, 6, 6, 12)],
            Footpaths = [Worn],
            Fire = new(0, 3, 7, 2),
            Events = []
        };
    }

    private static Snapshot Next(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return world.Observe();
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    public void TwoAdultsPayForTheBusierBranchAndWalkersSeeItTheNextHour(int trips)
    {
        var south = new Footpath(Junction, South, trips, 33, 1, SharedAt: 25);
        var before = BeforeWork() with { Footpaths = [Worn, south] };
        var chosen = trips > Worn.Trips ? south : Worn;
        var end = chosen == south ? South : West;
        var after = Next(before);
        Assert.Null(after.Camps![0].Hall);
        Assert.Equal(36, after.Camps[0].LastUsed);
        Assert.Equal(chosen with { PavedAt = 36, BuilderId = 0, HelperId = 1 },
            Assert.Single(after.Footpaths!, p => p.PavedAt != null));
        Assert.Contains(chosen == south ? Worn : south, after.Footpaths!);
        Assert.Equal(Act.ExtendedStreet, after.People[0].Goal.Code);
        Assert.Equal(Act.HelpedStreet, after.People[1].Goal.Code);
        foreach (var worker in after.People)
        {
            Assert.Equal(before.People[worker.Id].At, worker.At);
            Assert.Equal(3, worker.Fatigue);
            Assert.Equal(1, worker.Hunger);
            Assert.Contains(after.People[1 - worker.Id].Name, worker.Goal.Reason);
            Assert.Contains($"hour {chosen.SharedAt}", worker.Goal.Reason);
            Assert.Contains($"hour {chosen.LastWalkAt}", worker.Goal.Reason);
            Assert.Contains(after.Events, e => e.PersonId == worker.Id && e.Code == worker.Goal.Code && e.CampSite == East);
        }
        int side = StreetSight.Side(Junction, end);
        Assert.Contains(after.People[0].Streets, s => s.Site == Junction && (s.Paths & side) != 0 && (s.Roads & side) == 0);
        Assert.Contains(Next(after).People[0].Streets, s => s.Site == Junction && (s.Paths & side) == 0 && (s.Roads & side) != 0);
    }

    [Fact]
    public void ASharedPathCanCloseTheGapBetweenTwoPavedApproaches()
    {
        var before = BeforeWork();
        var far = new Cell(5528, 5420);
        var neighbor = before.Camps![0] with
        {
            Site = far,
            Shelter = before.Camps[0].Shelter! with { Site = far },
            Street = new(West, 3, 17, 21)
        };
        var result = Next(before with { Camps = [before.Camps[0], neighbor] });
        Assert.Equal(36, Assert.Single(result.Footpaths!, path => path.From == West && path.To == Junction).PavedAt);
        Assert.Single(result.Events, e => e.Code == Act.ExtendedStreet);
    }

    [Fact]
    public void APrivateTrackALittleWearOrAnIdleDayCannotEarnAStreet()
    {
        foreach (var path in new[] { Worn with { SharedAt = null }, Worn with { Trips = 5 },
            Worn with { SharedAt = 9, LastWalkAt = 12 } })
            AssertNoWork(BeforeWork() with { Footpaths = [path] });
    }

    [Fact]
    public void TheBuilderNeedsAnAvailableAdultAndAClearApproach()
    {
        var tired = BeforeWork();
        tired.People[1] = tired.People[1] with { Fatigue = 21 };
        AssertNoWork(tired);
        var young = BeforeWork();
        young.People[1] = young.People[1] with { BornAt = -17 * Frontier.HoursPerYear };
        AssertNoWork(young);
        var teaching = BeforeWork();
        teaching.People[0] = teaching.People[0] with { Lesson = new(3, null) };
        teaching.Shelters![0] = teaching.Camps![0].Shelter!;
        AssertNoWork(teaching);
        var flooded = BeforeWork();
        var camp = flooded.Camps![0];
        flooded.Camps[0] = camp with { Street = camp.Street! with { RunoffAt = 24 } };
        AssertNoWork(flooded);
        var blocked = BeforeWork();
        blocked.Shelters![1] = blocked.Camps![0].Shelter! with { Site = Junction };
        AssertNoWork(blocked);
    }

    [Fact]
    public void AnOlderTrackDoesNotGiveTheCrewANeighborsField()
    {
        var before = BeforeWork();
        var farm = new Camp(new(5528, 5420), 1, 4, 35, 8, 168)
        {
            Shelter = before.Camps![0].Shelter! with { Site = new(5528, 5420) },
            Commons = new(1, 24),
            Farmland = [new(West, 1, 0, 35, 59)]
        };
        AssertNoWork(before with { Camps = [before.Camps[0], farm] });
    }

    private static void AssertNoWork(Snapshot state)
    {
        var after = Next(state);
        Assert.DoesNotContain(after.Events, e => e.Code is Act.ExtendedStreet or Act.HelpedStreet);
        Assert.Null(Assert.Single(after.Footpaths!, p => p.From == West && p.To == Junction).PavedAt);
    }

    [Fact]
    public void ARealCrewExtendsTheLaneWithoutAHallAndTheNextWalkerSavesEffort()
    {
        static Snapshot Reach(RuleSet rules)
        {
            var world = new World(65795824, rules: rules);
            for (int i = 0; i < 85; i++) world.Advance();
            return world.Observe();
        }

        var earlier = Reach(RuleSet.StreetAccess);
        Assert.Null(earlier.Footpaths);
        Assert.DoesNotContain(earlier.Events, e => e.Code is Act.ExtendedStreet or Act.HelpedStreet);

        var view = Reach(RuleSet.SettlementStreets);
        var camp = Assert.Single(view.Camps!, c => c.Site == West);
        Assert.Null(camp.Hall);
        Assert.Equal(66, camp.Street!.PavedAt);
        var path = Assert.Single(view.Footpaths!, p => p.From == Junction && p.To == East);
        Assert.Equal(31, path.SharedAt);
        Assert.Equal(84, path.PavedAt);
        Assert.Contains(view.Events, e => e.Code == Act.UsedStreet && e.CampSite == East &&
            e.Tick == 85 && e.Detail.Contains("paved at hour 84"));
    }
}
