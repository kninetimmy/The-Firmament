using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodStorageTests
{
    private static World Run(int hour)
    {
        var world = new World(1430, rules: RuleSet.FoodStorage);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void MaraCarriesOneRealPortionHomeAndEatsItOnceAcrossRestarts()
    {
        var world = Run(38);
        var before = world.Observe();
        var mara = before.People.Single(p => p.Name == "Mara");
        int orchard = Assert.IsType<int>(mara.Goal.PatchId);
        Assert.True(before.Shelters![mara.Id].Covered);
        Assert.NotEqual(mara.Home, mara.At);
        world.Advance();
        var packed = world.Observe();
        var carrier = packed.People[mara.Id];
        Assert.Equal(mara.At, carrier.At);
        Assert.Equal(mara.Hunger + 1, carrier.Hunger);
        Assert.Equal(before.Patches[orchard].Portions - 1, packed.Patches[orchard].Portions);
        Assert.Equal(new Provision(orchard, 39), carrier.Provision);

        var walk = World.Restore(packed);
        for (int i = 39; i < 48; i++) walk.Advance();
        var home = walk.Observe();
        Assert.Equal(mara.Home, home.People[mara.Id].At);
        Assert.Equal(new Provision(orchard, 39, 48), home.People[mara.Id].Provision);
        var reopened = World.Restore(home);
        for (int i = 48; i < 77; i++) reopened.Advance();
        var hungry = reopened.Observe();
        Assert.Equal(39, hungry.People[mara.Id].Hunger);
        reopened.Advance();
        var meal = reopened.Observe();
        Assert.Null(meal.People[mara.Id].Provision);
        Assert.Equal(0, meal.People[mara.Id].Hunger);
        Assert.Equal(hungry.Patches[orchard], meal.Patches[orchard]);
        var ate = Assert.Single(meal.Events, e => e.PersonId == mara.Id && e.Kind == "Ate stored food");
        Assert.Equal(78, ate.Tick);
        Assert.Equal(JsonSerializer.Serialize(World.Revisit(meal, 78, TestContext.Current.CancellationToken)),
            JsonSerializer.Serialize(meal));

        Assert.Throws<InvalidDataException>(() => World.Restore(meal with { Events = [.. meal.Events, ate] }));
        meal.People[mara.Id] = meal.People[mara.Id] with { Provision = home.People[mara.Id].Provision };
        Assert.Throws<InvalidDataException>(() => World.Restore(meal));
    }

    [Fact]
    public void BramsPearsSpoilBeforeHeGetsBackEvenIfHeArrivesOnTheDeadline()
    {
        var before = Run(93).Observe();
        var bram = before.People.Single(p => p.Name == "Bram");
        Assert.Equal("Returning for food", bram.Goal.Action);
        Assert.Equal(3, bram.At.Distance(bram.Home));
        Assert.Equal(94, bram.Provision!.SpoilsAt);
        foreach (var site in new[] { bram.At, bram.Home })
        {
            before.People[bram.Id] = bram with { At = site };
            var world = World.Restore(before);
            world.Advance();
            var after = world.Observe();
            Assert.Null(after.People[bram.Id].Provision);
            Assert.Equal(bram.Hunger + 1, after.People[bram.Id].Hunger);
            var spoiled = Assert.Single(after.Events, e => e.Kind == "Food spoiled" && e.PersonId == bram.Id);
            Assert.Equal(94, spoiled.Tick);
            Assert.Equal(bram.Provision.PatchId, spoiled.PatchId);
            Assert.Equal(after.Events, World.Restore(after).Observe().Events);
            var missing = after.Events.Where(e => e != spoiled);
            Assert.Throws<InvalidDataException>(() => World.Restore(after with { Events = [.. missing] }));
        }
    }

    [Fact]
    public void DinaEatsBeforeWrenCanPackAndTheLastPearStaysOnTheTree()
    {
        var state = Run(65).Observe();
        var dina = state.People.Single(p => p.Name == "Dina");
        var wren = state.People.Single(p => p.Name == "Wren");
        Assert.Equal("Ate", dina.Goal.Action);
        Assert.Equal(0, dina.Hunger);
        Assert.Equal("No surplus", wren.Goal.Action);
        Assert.Null(wren.Provision);
        Assert.Equal(dina.Goal.PatchId, wren.Goal.PatchId);
        Assert.Equal(1, state.Patches[wren.Goal.PatchId!.Value].Portions);
    }

    [Fact]
    public void AFullOrchardAloneIsNotEnoughAndLosingTheRoofCostsTheMeal()
    {
        var early = Run(5).Observe();
        var ana = early.People.Single(p => p.Name == "Ana");
        var meal = Assert.Single(early.Events, e => e.PersonId == ana.Id && e.Kind == "Ate");
        Assert.Equal(4, meal.Tick);
        Assert.True(early.Patches[meal.PatchId!.Value].Portions > 1);
        Assert.False(early.Shelters![ana.Id].Covered);
        Assert.Null(ana.Provision);

        var later = Run(748).Observe();
        Assert.True(later.People[ana.Id].Provision!.SpoilsAt > 749);
        Assert.True(later.Shelters![ana.Id].Covered);
        var world = World.Restore(later);
        world.Advance();
        var loss = world.Observe();
        Assert.False(loss.Shelters![ana.Id].Covered);
        Assert.Null(loss.People[ana.Id].Provision);
        Assert.Contains(loss.Events, e => e.PersonId == ana.Id && e.Tick == 749 && e.Kind == "Food spoiled");
        Assert.Equal(loss.Events, World.Restore(loss).Observe().Events);
    }

    [Fact]
    public void ZevCanReserveAThirdOfHisStoredMealForIris()
    {
        var meal = Run(435).Observe();
        var zev = meal.People.Single(p => p.Name == "Zev");
        Assert.Equal("Reserved a stored share", zev.Goal.Action);
        Assert.Null(zev.Provision);
        var world = World.Restore(meal);
        world.Advance();
        var after = world.Observe();
        var iris = after.People.Single(p => p.Name == "Iris");
        Assert.Equal("Received food", iris.Goal.Action);
        Assert.Equal(12, iris.Hunger);
        Assert.Equal(after.Events, World.Restore(after).Observe().Events);
    }
}
