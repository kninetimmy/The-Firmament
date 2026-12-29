using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TimberTests
{
    private static World Run(int seed, int hour, bool timber = true)
    {
        var world = new World(seed, rules: timber ? RuleSet.Timber : RuleSet.Lifetimes);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void TimberSearchKeepsItsFirstStepUntilNewGroundChangesTheEdge()
    {
        var state = new World(1427).Observe();
        var land = new Frontier(state.Seed);
        var home = new Cell(700, 100);
        // Every exit is five steps away. East wins the tie until the traveller
        // has seen that cell, at which point the next unseen neighbour is south.
        Cell[] trail = [.. from x in Enumerable.Range(-4, 9)
                        from y in Enumerable.Range(-4, 9)
                        where Math.Abs(x) + Math.Abs(y) <= 4
                        select new Cell(home.X + x, home.Y + y)];
        var seeker = state.People[0] with { Home = home, At = home, Trail = trail };
        for (int offset = 1; offset <= 4; offset++)
        {
            var next = new Cell(home.X + offset, home.Y);
            Assert.Equal(next, Valley.Explore(state.Terrain, seeker, land));
            seeker = seeker with { At = next };
        }
        var east = new Cell(home.X + 5, home.Y);
        Assert.Equal(east, Valley.Explore(state.Terrain, seeker, land));
        var informed = seeker with { Trail = [.. trail, east] };
        Assert.Equal(new Cell(home.X + 4, home.Y + 1), Valley.Explore(state.Terrain, informed, land));
        Assert.Equal(east, Valley.Explore(state.Terrain, seeker, land));
    }

    [Fact]
    public void AnEmptyWoodpileCanLeadToANewBaseAndTwoTripsForTimber()
    {
        var state = Run(1430, 192).Observe();
        var ari = state.People.Single(p => p.Name == "Ari");
        var camp = Assert.IsType<CampBase>(ari.Base);
        Assert.Equal(new Cell(30, 7), camp.Site);
        Assert.Equal(157, camp.Since);
        Assert.Contains(state.Events, e => e.PersonId == ari.Id && e.Kind == "Ate on the timber trail" && e.Tick == 156);
        Assert.Contains(state.Events, e => e.PersonId == ari.Id && e.Kind == "Adopted camp" && e.Detail.Contains("timber trip"));
        Assert.Equal(172, ari.WedgeAt);
        var cuts = state.Fellings!.Where(f => f.PersonId == ari.Id).ToArray();
        Assert.Equal([new Cell(32, 7), new Cell(31, 5)], cuts.Select(c => c.Site));
        Assert.All(cuts, f => Assert.True(f.Tick > ari.WedgeAt));
        var shelter = state.Camps!.Single(c => c.Site == camp.Site).Shelter!;
        Assert.True(shelter.Covered);
        Assert.Equal([159, 161, 177, 191], shelter.Parts.Select(p => p.Tick));
        Assert.False(state.Shelters![ari.Id].Covered);
        var control = Run(1430, 192, timber: false).Observe();
        Assert.Null(control.People[ari.Id].Base);
        Assert.Null(control.Fellings);
        Assert.False(control.Shelters![ari.Id].Covered);
    }

    [Fact]
    public void WaterAndReopeningInterruptTheHaulWithoutCreatingAnotherTree()
    {
        var world = Run(1427, 92);
        var before = world.Observe();
        var zev = before.People.Single(p => p.Name == "Zev");
        var cut = Assert.Single(before.Fellings!);
        Assert.Equal(zev.Id, cut.PersonId);
        Assert.Equal("Drank", zev.Goal.Action);
        Assert.Equal(cut.Site, zev.TimberFrom);
        var resumed = World.Restore(before);
        for (int i = 93; i <= 111; i++)
        {
            world.Advance();
            resumed.Advance();
        }
        var built = resumed.Observe();
        Assert.True(built.Shelters![zev.Id].Covered);
        Assert.Null(built.People[zev.Id].TimberFrom);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(built));
        Assert.Empty(World.Revisit(built, 84, TestContext.Current.CancellationToken).Fellings!);
        Assert.Throws<InvalidDataException>(() => World.Restore(before with { Fellings = [] }));
        before.People[zev.Id] = zev with { TimberFrom = null };
        Assert.Throws<InvalidDataException>(() => World.Restore(before));
        before.People[zev.Id] = zev with { WedgeAt = null };
        Assert.Throws<InvalidDataException>(() => World.Restore(before));
    }

    [Fact]
    public void ReopeningBetweenRoofDeadlinesKeepsTheSameWearHours()
    {
        var world = Run(1430, 861);
        var saved = world.CaptureKeyframe();
        var resumed = new World(saved.Seed, rules: saved.Level);
        World.ReplayIndex.Resume(resumed, saved);
        var site = new Cell(30, 7);
        bool Covered() => resumed.Observe().Camps!.Single(c => c.Site == site).Shelter!.Covered;
        DeepState.SameAhead(world, resumed, 1);
        Assert.True(Covered());
        DeepState.SameAhead(world, resumed, 1);
        Assert.False(Covered());
    }

    [Fact]
    public void TheRoofWearsOutAndItsReplacementRequiresANewStem()
    {
        var world = Run(1430, 862);
        var site = new Cell(30, 7);
        ShelterPlot Frame(World w) => w.Observe().Camps!.Single(c => c.Site == site).Shelter!;
        var original = Frame(world);
        Assert.True(original.Covered);
        world.Advance();
        Assert.False(Frame(world).Covered);
        Assert.Equal(original.Parts[..^1], Frame(world).Parts);
        var resumed = World.Restore(world.Observe());
        for (int i = 864; i <= 903; i++) resumed.Advance();
        var repaired = World.Restore(resumed.Observe());
        Assert.True(Frame(repaired).Covered);
        var ari = repaired.Observe().People.Single(p => p.Name == "Ari");
        Assert.Equal(157, ari.Base?.Since);
        var cuts = repaired.Observe().Fellings!.Where(c => c.PersonId == ari.Id);
        Assert.Equal(3, cuts.Select(c => c.Site).Distinct().Count());
    }

    [Fact]
    public void TwoBuildersCannotCarryOffTheSameTree()
    {
        var state = Run(1442, 1027).Observe();
        var una = state.People.Single(p => p.Name == "Una");
        var rae = state.People.Single(p => p.Name == "Rae");
        Assert.Equal(rae.At, una.At);
        Assert.Equal("Missed timber", una.Goal.Action);
        Assert.Null(una.TimberFrom);
        Assert.Equal(rae.At, rae.TimberFrom);
        Assert.Equal(rae.Id, Assert.Single(state.Fellings!, f => f.Site == rae.At).PersonId);
    }
}
