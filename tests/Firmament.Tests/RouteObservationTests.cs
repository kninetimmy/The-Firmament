using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RouteObservationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ALongWalkRechecksTheDoorAndAChangedMapAtEveryStop(int reach)
    {
        Cell start = new(700, 100), east = new(701, 100), south = new(700, 101), end = new(717, 100);
        var roof = new StreetSight(start, Footing.Roof, StreetSight.Side(start, east), 0, 0);
        var walker = new World().Observe().People[0] with
        {
            At = start,
            Home = end,
            Trail = [.. Enumerable.Range(700, 18).SelectMany(x => new Cell[] { new(x, 100), new(x, 101) })],
            Streets = [roof],
            Outside = true
        };
        Assert.Equal((east, 17 - reach), Valley.Route([], walker, end, reach, true));
        var inside = walker with { Outside = false };
        Assert.Equal((south, 19 - reach), Valley.Route([], inside, end, reach, true));
        Assert.Equal((east, 17 - reach), Valley.Route([], walker, end, reach, true));
        var blocked = walker with { Streets = [roof, new(east, Footing.Roof, 0, 0, 0)] };
        Assert.Equal((south, 19 - reach), Valley.Route([], blocked, end, reach, true));

        // Compare each remaining step with a fresh search, including path ties.
        while (blocked.At.Distance(end) > reach)
        {
            var full = Valley.Walk([], blocked, true, at => at.Distance(end) <= reach);
            var next = Valley.Route([], blocked, end, reach, true);
            Assert.Equal(full, next);
            Assert.NotNull(next);
            blocked = blocked with { At = next.Value.Step };
        }
    }

    [Fact]
    public void ALongWaterWalkUsesOnlyTheCurrentAddressAndKnownWells()
    {
        Cell start = new(700, 100), east = new(701, 100), south = new(700, 101), well = new(717, 100);
        var walker = new World().Observe().People[0] with
        {
            At = start,
            Home = east,
            Trail = [.. Enumerable.Range(700, 18).SelectMany(x => new Cell[] { new(x, 100), new(x, 101) })],
            Streets = [new(east, Footing.Roof, 0, 0, 0, PlotId: 3)]
        };
        System.Collections.Immutable.ImmutableArray<Cell> wells = [well];
        Assert.Equal((east, 17), Valley.ToWater([], walker, null, wells: wells));
        var moved = walker with { Home = start };
        Assert.Equal((south, 19), Valley.ToWater([], moved, null, wells: wells));
        var heir = moved with { Claim = new(3, 3, 1) };
        Assert.Equal((east, 17), Valley.ToWater([], heir, null, wells: wells));
        Assert.Equal((south, 1), Valley.ToWater([], heir, null, wells: [well, south]));
    }

    [Fact]
    public void RepeatedWalksKeepTheDoorAndTheLastTieSpecificToThisWalk()
    {
        Cell start = new(700, 100), east = new(701, 100), south = new(700, 101), end = new(701, 101);
        var roof = new StreetSight(start, Footing.Roof, StreetSight.Side(start, east), 0, 0);
        var inside = new World().Observe().People[0] with
        {
            At = start,
            Home = end,
            Trail = [start, east, south, end],
            Streets = [roof]
        };
        var outside = inside with { Outside = true };
        Assert.Equal((south, 2), Valley.Route([], inside, end, 0, true));
        Assert.Equal((east, 2), Valley.Route([], outside, end, 0, true));

        // East reaches the queue first. The final edge from the south improves only the path tie.
        var track = new StreetSight(south, Footing.Open, 0, 0, 0, Paths: StreetSight.Side(south, end));
        var informed = outside with { Streets = [track] };
        Assert.Equal((south, 2), Valley.Route([], informed, end, 0, true));
        List<Cell> course = [];
        Assert.Equal((south, 2), Valley.Walk([], informed, true, at => at == end, course));
        Assert.Equal([south, end], course);
        Assert.Equal((east, 2), Valley.Route([], outside, end, 0, true));
    }

    [Fact]
    public void DistantBedsExpireOnTheirOwnClocksAndVisibleRuinsRefreshInFoundingOrder()
    {
        var world = new World(2339, rules: RuleSet.SettlementStreets);
        var start = world.Observe();
        Cell home = new(700, 100), camp = new(709, 100), distant = new(709, 101);
        Cell south = new(704, 101), east = new(705, 100);
        var roof = new CampSight(camp, 34, false) { Roofed = true };
        var ring = new CampSight(distant, 154, false);
        var walker = start.People[0] with
        {
            At = home,
            Home = home,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 32,
            Base = new(camp, 0, 34),
            Sites = [ring, roof],
            Memory = [new(0, 1, 34)],
            Trail = [.. Enumerable.Range(700, 10).Select(x => new Cell(x, 100))],
            Streets = [.. Enumerable.Range(700, 24).Select(x => new StreetSight(new(x, 110), Footing.Ring, 0, 0, 0))],
            Goal = new(Act.ReturnToCamp, "Heading back to the roof.", 199, 0)
        };
        static Camp Bed(Cell site, int founded, int used) => new(site, 0, founded, used, 2, 48)
        {
            Shelter = new(site, [], 0, false, [])
        };
        World.ReplayIndex.Resume(world, start with
        {
            People = [walker],
            Shelters = [new(home, [], 0, false, [])],
            Camps = [Bed(camp, 32, 198), Bed(distant, 150, 154), Bed(south, 151, 156), Bed(east, 152, 156)],
            Tick = 199,
            Events = [],
            Fire = new(0, 1, 5, 0)
        });

        world.Advance();
        Assert.Equal([roof, ring], world.Observe().People[0].Sites!);
        world.Advance();
        Assert.Equal([roof, ring], world.Observe().People[0].Sites!);
        world.Advance(); // 168 hours since the home roof, 48 since the other bed.
        Assert.Null(world.Observe().People[0].Sites);
        world.Advance();
        var lastSeen = new CampSight(south, 203, false);
        Assert.Equal([lastSeen, new(east, 203, false)], world.Observe().People[0].Sites!);
        world.Advance();
        var arrived = world.Observe().People[0];
        Assert.Equal([lastSeen, new(east, 204, true)], arrived.Sites!);
        // Street surveys precede movement, in cardinal rather than founding order.
        Assert.Equal([east, south, .. walker.Streets.Take(22).Select(s => s.Site)], arrived.Streets.Select(s => s.Site));
        world.Advance();
        Assert.Equal([lastSeen, new(east, 205, true)], world.Observe().People[0].Sites!);
    }
}
