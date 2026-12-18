using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class BlackberryTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TheSameWoodlandSiteNowWaitsForSummerToReplacePickedFruit()
    {
        var world = new World(1423, rules: RuleSet.Blackberries);
        var site = new Cell(14, 19);
        Assert.DoesNotContain(Advance(world, 112).Patches, p => p.Site == site);
        var first = Advance(world, 1);
        var bush = first.Patches.Single(p => p.Site == site);
        Assert.True(bush.IsBlackberry);
        Assert.Contains(first.Events, e => e.Tick == 113 && e.PatchId == bush.Id && e.Code == Act.TrailMeal);

        var old = Advance(new World(1423, rules: RuleSet.TimberReturn), 144).Patches[bush.Id];
        Assert.False(old.IsBlackberry);
        Assert.Equal(site, old.Site);
        Assert.Equal(old.Capacity, bush.Capacity);
        Assert.Equal(1, old.Portions);
        Assert.Equal(0, Advance(world, 31).Patches[bush.Id].Portions);
        Assert.Equal(0, Advance(world, 23).Patches[bush.Id].Portions);
        Assert.Equal(1, Advance(world, 1).Patches[bush.Id].Portions);

        // One unpicked portion survives into autumn. Its replacement waits for next summer.
        Assert.Equal(1, Advance(world, 168).Patches[bush.Id].Portions);
        Assert.Equal(0, Advance(world, 503).Patches[bush.Id].Portions);
        Assert.Equal(1, Advance(world, 1).Patches[bush.Id].Portions);
    }

    [Fact]
    public void MaraWalksTowardRememberedBerriesUntilSheSeesTheBareBush()
    {
        var world = new World(1422, rules: RuleSet.Blackberries);
        var walk = Advance(world, 622);
        var mara = walk.People.Single(p => p.Name == "Mara");
        var bush = walk.Patches.Single(p => p.Site == new Cell(14, 23));
        Assert.True(bush.IsBlackberry);
        Assert.Equal(0, bush.Portions);
        Assert.Contains(new Sighting(bush.Id, 4, 179), mara.Memory);
        Assert.Equal(Act.SeekFood, mara.Goal.Code);
        Assert.Equal(bush.Id, mara.Goal.PatchId);

        var turn = Advance(world, 2);
        var next = turn.People[mara.Id];
        Assert.Contains(new Sighting(bush.Id, 0, 624), next.Memory);
        Assert.Equal(Act.SeekFood, next.Goal.Code);
        var other = turn.Patches.Single(p => p.Site == new Cell(13, 22));
        Assert.Equal(other.Id, next.Goal.PatchId);
        var meal = Advance(world, 3);
        Assert.Contains(meal.Events, e => e.PersonId == mara.Id && e.Tick == 627 &&
            e.Code == Act.Ate && e.PatchId == other.Id);
        var replay = World.Revisit(meal, 622, TestContext.Current.CancellationToken);
        Assert.Equal(mara.Memory, replay.People[mara.Id].Memory);
    }

    [Fact]
    public void SummerCannotRefillAFiniteBush()
    {
        var world = new World(1407, regrowth: false, rules: RuleSet.Blackberries);
        var state = Advance(world, 336);
        var bush = state.Patches.Single(p => p.Site == new Cell(30, 10));
        Assert.True(bush.IsBlackberry);
        Assert.Equal(0, bush.RegrowHours);
        Assert.Equal(0, bush.Portions);
        Assert.Equal(bush.Capacity, state.Events.Count(e => e.PatchId == bush.Id && e.Code == Act.Ate));
    }
}
