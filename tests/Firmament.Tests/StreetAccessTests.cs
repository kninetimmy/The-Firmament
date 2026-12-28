using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class StreetAccessTests
{
    private static readonly Cell West = new(700, 100);
    private static readonly Cell Middle = new(701, 100);
    private static readonly Cell East = new(702, 100);
    private static readonly Cell Bend = new(700, 101);
    private static readonly Cell South = new(701, 101);
    private static readonly Cell Far = new(702, 101);

    private static Person Walker(params StreetSight[] memory) => new World().Observe().People[0] with
    {
        At = West,
        Home = East,
        Trail = [West, Middle, East, Bend, South, Far],
        Streets = memory.Length == 0 ? default : [.. memory]
    };

    private static Cell[] Walk(Person p, Cell goal)
    {
        List<Cell> steps = [];
        var walk = Valley.Walk([], p, true, at => at == goal, steps);
        Assert.NotNull(walk);
        Assert.Equal(steps.Count, walk.Value.Distance);
        return [.. steps];
    }

    [Fact]
    public void AHouseChangesTheWalkOnlyAfterTheResidentSeesIt()
    {
        Assert.Equal([Middle, East], Walk(Walker(), East));
        var informed = Walker(new StreetSight(Middle, Footing.Roof, 0, 0, 0));
        Assert.Equal([Bend, South, Far, East], Walk(informed, East));
        // Knowing about a blockage grants no knowledge of an unseen alley.
        Assert.Equal([Middle, East], Walk(informed with { Trail = [West, Middle, East] }, East));
        Assert.Null(Valley.Route([], informed with { Trail = [West] }, East, 0, true));
    }

    [Fact]
    public void AResidentUsesTheSouthDoorOrAnOpenGateInTheWestWall()
    {
        var home = new StreetSight(Middle, Footing.Roof, 15 ^ StreetSight.Edge(Corner.SE), 0, 0);
        var walker = Walker(home) with { Home = Middle };
        Assert.Equal([Bend, South, Middle], Walk(walker, Middle));
        var gate = home with { Gates = StreetSight.Edge(Corner.SW) };
        Assert.Equal([Middle], Walk(walker with { Streets = [gate] }, Middle));
        Assert.Equal([South, Bend, West], Walk(walker with { At = Middle }, West));
    }

    [Fact]
    public void AWalkToWaterMeasuresHoursWhileComparingEffortAroundDebris()
    {
        var ring = new StreetSight(Middle, Footing.Ring, 0, 0, 0);
        var rubble = ring with { Ground = Footing.Rubble };
        var paved = new StreetSight(Bend, Footing.Open, 0, 9, 0);
        // Four steps with two improved edges cost six. A low ring costs five,
        // but fallen timber makes the two-step route cost seven.
        Assert.Equal([Middle, East], Walk(Walker(ring, paved), East));
        var p = Walker(rubble, paved);
        List<Cell> course = [];
        Assert.Equal((Bend, 4), Valley.ToWater([], p, new Frontier(2339, true, true), course, [East]));
        Assert.Equal([Bend, South, Far, East], course);
        Assert.Equal([Middle, East], Walk(Walker(rubble), East));
        Assert.Equal([Middle], Walk(p, Middle));
    }

    [Fact]
    public void AStreetCanWinAnEqualLengthWalkAcrossTheDateLine()
    {
        var a = new Cell(32767, 0);
        var b = new Cell(-32768, 0);
        var c = new Cell(32767, 1);
        var end = new Cell(-32768, 1);
        var p = Walker() with { At = a, Home = end, Trail = [a, b, c, end] };
        Assert.Equal([b, end], Walk(p, end));
        var road = new StreetSight(c, Footing.Open, 0, StreetSight.Edge(Corner.NE), 0);
        Assert.Equal([c, end], Walk(p with { Streets = [road] }, end));
    }

    [Fact]
    public void ARealRoofDivertsTheWalkerWhileTheEarlierRulesStillTakeTheShortcut()
    {
        var earlier = WalkHome(RuleSet.TownCenters, true);
        var later = WalkHome(RuleSet.StreetAccess, true);
        Assert.Equal(Middle, earlier.At);
        Assert.True(earlier.Streets.IsDefault);
        Assert.Equal(Bend, later.At);
        Assert.Contains(later.Streets, s => s.Site == Middle && s.Ground == Footing.Roof);
        var confined = WalkHome(RuleSet.StreetAccess, false);
        Assert.Equal(Middle, confined.At);
        Assert.True(confined.Outside);
        Assert.Equal(earlier.Fatigue + 5, confined.Fatigue);
    }

    [Fact]
    public void AWalkerAlreadyOutsideDoesNotCrossTheSameWallTwice()
    {
        var roof = new StreetSight(Middle, Footing.Roof, 15 ^ StreetSight.Edge(Corner.SE), 0, 0);
        var map = new Dictionary<Cell, StreetSight> { [Middle] = roof };
        var resident = Walker(roof) with { Home = Middle, At = Middle };
        Assert.True(Passage.Between(map, resident, Middle, East).Wall);
        Assert.False(Passage.Between(map, resident, Middle, South).Wall);
        var walker = Walker(roof);
        Assert.True(Passage.Between(map, walker, West, Middle).Wall);
        Assert.False(Passage.Between(map, walker, Middle, East).Wall);
        var outside = walker with { At = Middle, Outside = true };
        Assert.Equal(0, Passage.Between(map, outside, Middle, East).Extra);
    }

    [Fact]
    public void MixedTrafficKeepsARecentTrackUntilADayWithoutUse()
    {
        var worn = new MainRoad([West, Middle, East], 2, 10);
        Assert.Null(MainRoad.Visit(worn, South, Far, East, 11, true));
        Assert.Equal(3, MainRoad.Visit(worn, West, Middle, East, 12, true)!.Trips);
        Assert.Equal(1, MainRoad.Visit(worn, South, Far, East, 11, false)!.Trips);
        var later = MainRoad.Visit(worn, South, Far, East, 34, true);
        Assert.Equal([South, Far, East], later!.Course);
        Assert.Equal(1, later.Trips);
    }

    private static Person WalkHome(RuleSet rules, bool alley)
    {
        var world = new World(2339, rules: rules);
        var start = world.Observe();
        var roof = new ShelterPlot(Middle, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        var resident = start.People[0] with
        {
            At = West,
            Home = East,
            Trail = alley ? [West, Middle, East, Bend, South, Far] : [West, Middle, East],
            Fatigue = 32,
            Hunger = 0,
            Thirst = 0,
            Memory = [],
            Goal = new(Act.ReturningToCover, "Heading home.", 18)
        };
        World.ReplayIndex.Resume(world, start with
        {
            People = [resident],
            Shelters = [new(East, [], 0, false, [])],
            Camps = [new Camp(Middle, 0, 4, 19, 8, 168) { Shelter = roof }],
            Tick = 19,
            Events = [],
            Fire = new(0, 1, 5, 0)
        });
        world.Advance();
        return world.Observe().People[0];
    }
}
