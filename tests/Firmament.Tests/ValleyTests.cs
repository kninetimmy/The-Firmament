using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ValleyTests
{
    [Fact]
    public void FirstWalkOnALongTrailBuildsTheIndexWithoutRepeatedGrowth()
    {
        var state = new World(1427).Observe();
        var home = new Cell(700, 100);
        var trail = Enumerable.Range(0, 2048).Select(i => new Cell(home.X + i % 32, home.Y + i / 32)).ToArray();

        // Use fresh trails. A resize of the shared weak table can add to one measurement.
        long least = long.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            var walker = state.People[0] with { Home = home, At = home, Trail = [.. trail] };
            long before = GC.GetAllocatedBytesForCurrentThread();
            var step = Valley.Route(state.Terrain, walker, trail[1], 0, false);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);

            Assert.Equal((trail[1], 1), step);
            Assert.True(Valley.OnTrail(walker, trail[^1]));
        }
        Assert.True(least < 40L * trail.Length, $"First walk allocated at least {least} bytes.");
    }

    [Fact]
    public void AnIndexedTrailAndItsNewStepsRecognizeTheSameWaterAsAFullWalk()
    {
        var coast = Enumerable.Range(0, 128).Select(i => new Cell(32640 + i, 100)).ToArray();
        var sea = new Cell(-32768, 100);
        Assert.True(new TrailLookup(coast, buildIndex: false).WithinStep(sea));
        var known = new TrailLookup(coast, buildIndex: true);
        var extended = new TrailLookup(TrailLookup.Append(coast, new(32767, 101)), buildIndex: false);
        Assert.True(known.WithinStep(sea));
        Assert.True(known.WithinStep(coast[10]));
        Assert.False(known.WithinStep(new(-32768, 101)));
        Assert.True(extended.WithinStep(new(-32768, 101)));
        Assert.False(extended.WithinStep(new(-32768, 102)));
    }

    [Fact]
    public void ExtendingOneWalkKeepsEarlierTrailsPrivateAndReusesTheirIndex()
    {
        var state = new World(1427).Observe();
        var trail = Enumerable.Range(0, 2048).Select(i => new Cell(30720 + i, 100)).ToArray();
        var original = state.People[0] with { Home = trail[0], At = trail[^1], Trail = trail };
        Assert.Equal((trail[^2], 20), Valley.Route(state.Terrain, original, trail[^21], 0, true));

        // Two walks diverge at the date line. Only the first traveller heads east.
        var south = new Cell(32767, 101);
        var other = original with { Trail = TrailLookup.Append(trail, south) };
        var walker = original;
        var east = new Cell(-32768, 100);
        long allocated = 0;
        for (int i = 0; i < 18; i++)
        {
            var next = new Cell(east.X + i, east.Y);
            walker = walker with { Trail = TrailLookup.Append(walker.Trail, next) };
            long before = GC.GetAllocatedBytesForCurrentThread();
            var route = Valley.Route(state.Terrain, walker, next, 0, true);
            if (i < 16) allocated += GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal((east, i + 1), route);
            Assert.True(Valley.OnTrail(walker, trail[0]));
            Assert.True(Valley.OnTrail(walker, next));
            Assert.False(Valley.OnTrail(original, next));
            Assert.False(Valley.OnTrail(other, next));
            Assert.False(Valley.OnTrail(walker, south));
        }
        Assert.Equal((south, 1), Valley.Route(state.Terrain, other, south, 0, true));
        Assert.True(allocated < trail.Length * 8L, $"Walks after 16 discoveries allocated {allocated} bytes.");
    }

    [Fact]
    public void RepeatedWalksKeepSearchesSeparateWithoutAllocatingPerVisitedCell()
    {
        var state = new World(1427).Observe();
        var home = new Cell(700, 100);
        Cell[] trail = [.. from x in Enumerable.Range(-12, 25)
                        from y in Enumerable.Range(-12, 25)
                        where Math.Abs(x) + Math.Abs(y) <= 12
                        select new Cell(home.X + x, home.Y + y)];
        var walker = state.People[0] with { Home = home, At = home, Trail = trail };
        var newcomer = walker with { Trail = [home] };
        var target = new Cell(706, 107);
        var east = new Cell(701, 100);

        // East wins the tie. Stopping at the first solution leaves other cells queued.
        Assert.Equal((east, 12), Valley.Route(state.Terrain, walker, target, 1, false));
        Assert.Null(Valley.Route(state.Terrain, newcomer, target, 1, false));
        long before = GC.GetAllocatedBytesForCurrentThread();
        var again = Valley.Route(state.Terrain, walker, target, 1, false);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal((east, 12), again);
        Assert.True(allocated < trail.Length * 8L, $"Repeated walk allocated {allocated} bytes.");

        var well = new Cell(700, 102);
        List<Cell> course = [];
        Assert.Equal((new Cell(700, 101), 2), Valley.ToWater(state.Terrain, walker, null, course, [well]));
        Assert.Equal([new Cell(700, 101), well], course);
        Assert.Null(Valley.Route(state.Terrain, newcomer, well, 0, false));
    }

    [Fact]
    public void LastPortionGoesToOnePersonAndTheOtherReplans()
    {
        var world = new World(rules: RuleSet.FirstWeek);
        for (int i = 0; i < 4; i++) world.Advance();
        var atBank = world.Observe();
        var claims = atBank.Events.Where(e => e.Tick == 4 && e.PatchId == 0).ToArray();
        var won = Assert.Single(claims, e => e.Kind == "Ate");
        var lost = Assert.Single(claims, e => e.Kind == "Missed out");
        Assert.Equal(0, atBank.Patches[0].Portions);
        Assert.True(atBank.People[won.PersonId].Hunger < World.Hungry);
        Assert.True(atBank.People[lost.PersonId].Hunger >= World.Hungry);
        Assert.Contains(atBank.People[won.PersonId].Name, lost.Detail);

        world.Advance();
        Assert.Equal(1, world.Observe().People[lost.PersonId].Goal.PatchId);

        var other = new World(World.DemoSeed + 1, rules: RuleSet.FirstWeek);
        for (int i = 0; i < 4; i++) other.Advance();
        Assert.NotEqual(atBank.Terrain, other.Observe().Terrain);
        Assert.Equal("Ate", other.Observe().People[lost.PersonId].Goal.Action);
    }

    [Fact]
    public void AnaLearnsAboutDepletionOnlyWhenSheCanSeeIt()
    {
        var world = new World(rules: RuleSet.FirstWeek);
        for (int i = 0; i < 5; i++) world.Advance();
        var stale = world.Observe();
        var ana = stale.People[0];
        Assert.Equal(0, stale.Patches[0].Portions);
        Assert.True(ana.At.Distance(stale.Patches[0].Site) > 1);
        Assert.Equal(0, ana.Goal.PatchId);
        Assert.Equal(new Sighting(0, 1, 0), ana.Memory[0]);
        Assert.DoesNotContain(stale.People[3].Memory, m => m.PatchId == 0);

        bool crossed = false;
        for (int i = 0; i < 32; i++)
        {
            var before = ana;
            world.Advance();
            var state = world.Observe();
            ana = state.People[0];
            Assert.InRange(ana.At.Distance(before.At), 0, 1);
            char tile = state.Terrain[ana.At.Y][ana.At.X];
            Assert.NotEqual('~', tile);
            crossed |= tile == '=';
            if (before.Memory[0].Portions != ana.Memory[0].Portions)
            {
                Assert.Equal(1, before.At.Distance(state.Patches[0].Site));
                Assert.Equal(1, ana.Goal.PatchId);
                Assert.Contains(state.Events, e => e.Tick == state.Tick && e.PersonId == ana.Id && e.Kind == "Empty");
            }
            if (ana.Goal.Action == "Ate") break;
        }
        Assert.True(crossed);
        Assert.Equal(0, ana.Memory[0].Portions);
        Assert.Equal("Ate", ana.Goal.Action);
        Assert.True(ana.Hunger < World.Hungry);
    }

    [Theory]
    [InlineData(RuleSet.FirstWeek)]
    [InlineData(RuleSet.Valley)]
    public void ReadingOrEditingSnapshotsCannotChangeTheFuture(RuleSet rules)
    {
        var watched = new World(rules: rules);
        var alone = new World(rules: rules);
        for (int i = 0; i < 120; i++)
        {
            var view = watched.Observe();
            view.People[0].Memory[0] = new(0, 999, i);
            view.Patches[0] = view.Patches[0] with { Portions = 999 };
            view.Terrain[0] = "";
            watched.Advance();
            alone.Advance();
        }
        Assert.Equal(JsonSerializer.Serialize(alone.Observe()), JsonSerializer.Serialize(watched.Observe()));
    }

    [Fact]
    public void MealsStopWhenBothPatchesRunOut()
    {
        var world = new World(regrowth: false, rules: RuleSet.FirstWeek);
        int supply = world.Observe().Patches.Sum(p => p.Portions);
        for (int i = 0; i < 800; i++) world.Advance();
        var exhausted = world.Observe();
        Assert.All(exhausted.Patches, p => Assert.Equal(0, p.Portions));
        Assert.Equal(supply, exhausted.Events.Count(e => e.Kind == "Ate"));
        Assert.All(exhausted.People, p => Assert.Equal("Out of leads", p.Goal.Action));
    }
}
