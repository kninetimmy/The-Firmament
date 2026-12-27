using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomeAccessTests
{
    // Two dry plots on either side of the longitude seam.
    private static readonly Cell Site = new(Frontier.Circumference / 2 - 1, -7500);
    private static readonly Cell East = new(-Frontier.Circumference / 2, -7500);
    private static readonly Cell South = Site with { Y = Site.Y + 1 };
    private static readonly Cell West = Site with { X = Site.X - 1 };

    private static Snapshot Decide(Action<Snapshot>? arrange = null, bool teaching = false)
    {
        var world = new World(2326, rules: RuleSet.ModularHomes);
        var initial = world.Observe();
        Person Resident(int id, Cell home) => initial.People[id] with
        {
            At = home,
            Home = home,
            Hunger = 0,
            Fatigue = 0,
            Thirst = 0,
            Memory = [],
            Trail = [home],
            Goal = new(Act.Rested, "Awake at home.", 23),
            Lesson = new(2, null)
        };
        var house = new ShelterPlot(East, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 1, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 1, 14)])
        {
            Plan = new(HomeMethod.Build, 1, 5, Corner.NW, Corner.SW, null, 12, "Door on the north side.",
                new(Corner.SW, Corner.NW, 1, 6, "Tamped earth", 1),
                new(Corner.SW, Corner.NW, 1, 7, "Rammed earth", 1),
                new(Corner.NW, Corner.NE, 1, 8, "Open passage", 1))
        };
        var state = initial with
        {
            Tick = 23,
            People = [Resident(0, Site) with { Trail = [Site, South] }, Resident(1, East)],
            Shelters = [new(Site, [], 2, false, []), house],
            Patches = [new(0, "Wild pears", South, 4, 4, 12)]
        };
        if (teaching)
            state = state with
            {
                People = [.. state.People, Resident(2, West) with { At = Site, Trail = [West, Site], Lesson = null }],
                Shelters = [.. state.Shelters!, new(West, [], 2, false, [])]
            };
        arrange?.Invoke(state);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AnOwnerAcrossTheSeamSharesTheActualWallButNotTheDoorway()
    {
        var after = Decide();
        var plan = Assert.IsType<HomePlan>(after.Shelters![0].Plan);
        Assert.Equal(HomeMethod.Extend, plan.Method);
        Assert.Equal(1, plan.NeighborId);
        Assert.Equal(Act.SharedWall, after.People[1].Goal.Code);
        Assert.Equal(Act.PlannedHome, after.People[0].Goal.Code);
        Assert.Equal(Corner.SE, plan.DoorEdge);
        Assert.Equal(Corner.NE, plan.WallEdge);
        Assert.Equal(after.Shelters[1].Plan!.Wall! with { From = Corner.NE, To = Corner.SE }, plan.Wall);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EitherPersonsLastRefusalRulesOutSharing(int witness)
    {
        var after = Decide(state => state.People[witness] = state.People[witness] with
        {
            Encounters = [new(1 - witness, 18, Act.RefusedOffer, true)]
        });
        AssertBuildsAlone(after);
    }

    [Fact]
    public void AnAbsentOwnerCannotConsent()
    {
        var after = Decide(state => state.People[1] = state.People[1] with { At = Site, Trail = [East, Site] });
        AssertBuildsAlone(after);
    }

    [Fact]
    public void TheOwnerCannotSpendTheSameHourTeachingAndSharing()
    {
        var after = Decide(teaching: true);
        Assert.Equal(Act.Teach, after.People[1].Goal.Code);
        Assert.Equal(Act.Practice, after.People[2].Goal.Code);
        AssertBuildsAlone(after);
    }

    [Fact]
    public void AStandingWallWithoutARoofIsNotAnOccupiedHouseToExtend()
    {
        var after = Decide(state =>
        {
            var house = state.Shelters![1];
            state.Shelters[1] = house with { Parts = [house.Parts[0]] };
        });
        AssertBuildsAlone(after);
    }

    [Fact]
    public void APlanIsNotEvidenceThatTheWallWasBuiltOnTheFacingEdge()
    {
        var after = Decide(state =>
        {
            var house = state.Shelters![1];
            var plan = house.Plan!;
            state.Shelters[1] = house with
            {
                Plan = plan with { Wall = plan.Wall! with { From = Corner.SE, To = Corner.SW } }
            };
        });
        AssertBuildsAlone(after);
    }

    [Fact]
    public void TheDoorFavorsAMappedRoadOverAnOrdinaryTrail()
    {
        var after = Decide(state => state.People[0] = state.People[0] with { Road = new(0, 21, [West, Site]) });
        Assert.Equal(Corner.SW, after.Shelters![0].Plan!.DoorEdge);
    }

    [Fact]
    public void APlannedEntranceStaysOpenEvenBeforeTheNeighborFinishesIt()
    {
        var after = Decide(state =>
        {
            var house = state.Shelters![1];
            state.Shelters[1] = house with
            {
                Plan = new(HomeMethod.Build, 1, 22, Corner.SW, Corner.NW, null, 6, "Door on the west side.")
            };
        });
        AssertBuildsAlone(after);
        Assert.Equal(Corner.SE, after.Shelters![0].Plan!.DoorEdge);
        Assert.NotEqual(Corner.NE, after.Shelters[0].Plan!.WallEdge);
    }

    [Fact]
    public void ASharedWallCanPassToAnotherBuilderBeforeTheFirstFooting()
    {
        var state = Decide();
        var first = state.Shelters![0].Plan!;
        Assert.NotNull(first.Wall);
        Assert.Null(first.Foundation);
        Assert.Empty(state.Shelters[0].Parts);
        var next = state.People[0] with
        {
            Id = 2,
            Home = West,
            At = West,
            Trail = [West, Site],
            Goal = new(Act.Rested, "Awake next door.", 25)
        };
        state.People[0] = state.People[0] with { Goal = new(Act.Died, "Died after the agreement.", 25) };
        var world = new World(2326, rules: RuleSet.ModularHomes);
        World.ReplayIndex.Resume(world, state with
        {
            Tick = 25,
            People = [.. state.People, next],
            Shelters = [.. state.Shelters, new(West, [], 0, false, [])]
        });
        world.Advance();
        var claimed = world.Observe();
        Assert.Equal(new HomeClaim(0, 0, 26), claimed.People[2].Claim);
        Assert.Equal(first.Wall, claimed.Shelters![0].Plan!.Wall);
        world.Advance();
        var continued = world.Observe().Shelters![0].Plan!;
        Assert.Equal(2, continued.Foundation!.BuilderId);
        Assert.Equal(first.Wall, continued.Wall);
    }

    [Fact]
    public void ABuilderInspectsTheFarSideOfAClaimBeforeLayingTheFooting()
    {
        var (proposal, actual) = InspectVacancy(threeEntrances: false);
        Assert.NotEqual(Corner.NE, actual.Foundation!.From);
        Assert.Equal(actual.WallEdge, actual.Foundation.From);
        Assert.Equal(proposal.DoorEdge, actual.DoorEdge);
    }

    [Fact]
    public void TheDoorCanMoveWhenThreeNeighboringEntrancesLeaveOnlyOneWallEdge()
    {
        var (proposal, actual) = InspectVacancy(threeEntrances: true);
        Assert.Equal(Corner.SW, proposal.DoorEdge);
        Assert.NotNull(actual.Foundation);
        Assert.Equal(Corner.SW, actual.Foundation.From);
        Assert.NotEqual(proposal.DoorEdge, actual.DoorEdge);
    }

    private static (HomePlan Proposal, HomePlan Actual) InspectVacancy(bool threeEntrances)
    {
        var state = Decide(s =>
        {
            var neighbor = s.Shelters![1];
            var previous = s.People[1];
            s.People[1] = previous with { Goal = new(Act.Died, "Vacated the frame.", 19) };
            s.Shelters[1] = neighbor with { Parts = [neighbor.Parts[0]], Plan = null };
        });
        Assert.Equal(East, state.People[0].At);
        var proposal = Assert.IsType<HomePlan>(state.Shelters![1].Plan);
        Assert.Equal(Corner.NE, proposal.WallEdge);
        Assert.Null(proposal.Foundation);

        // Doorways on the far side become visible only from the new plot.
        void Entrance(Cell at, Corner door)
        {
            int id = state.People.Length;
            var resident = state.People[0] with
            {
                Id = id,
                Home = at,
                At = at,
                Claim = null,
                Trail = [at],
                Goal = new(Act.Rested, "At home.", 24)
            };
            var neighbor = new ShelterPlot(at, [], 2, false, [])
            {
                Plan = new(HomeMethod.Build, id, 15, door, Corner.NE, null, 12, "Door faces the old frame.")
            };
            state = state with { People = [.. state.People, resident], Shelters = [.. state.Shelters!, neighbor] };
        }
        Entrance(East with { X = East.X + 1 }, Corner.SW);
        if (threeEntrances)
        {
            Entrance(East with { Y = East.Y - 1 }, Corner.SE);
            Entrance(East with { Y = East.Y + 1 }, Corner.NW);
        }
        var world = new World(2326, rules: RuleSet.ModularHomes);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return (proposal, world.Observe().Shelters![1].Plan!);
    }

    private static void AssertBuildsAlone(Snapshot after)
    {
        var plan = Assert.IsType<HomePlan>(after.Shelters![0].Plan);
        Assert.Equal(HomeMethod.Build, plan.Method);
        Assert.Null(plan.NeighborId);
        Assert.Null(plan.Wall);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.SharedWall);
    }
}
