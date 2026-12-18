using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CampStoreTests
{
    private static World Run(int seed, int hour)
    {
        var world = new World(seed, rules: RuleSet.CampStores);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void GwenStocksJorisRoofAndJoriEatsWithoutTakingAnotherPear()
    {
        var world = Run(1427, 231);
        var before = world.Observe();
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var jori = before.People.Single(p => p.Name == "Jori");
        var bed = Assert.IsType<CampBase>(gwen.Base);
        Assert.Equal(bed.Site, jori.Base?.Site);
        Camp CampAt(Snapshot s) => s.Camps!.Single(c => c.Site == bed.Site);
        Assert.Null(CampAt(before).Store);
        Assert.Equal(jori.Id, CampAt(before).Shelter!.Parts.Single(p => p.Kind == PartKind.Roof).BuilderId);

        world.Advance();
        var stocked = world.Observe();
        var portion = Assert.IsType<CampPortion>(CampAt(stocked).Store);
        Assert.Equal(gwen.Id, portion.GathererId);
        Assert.Equal(256, portion.Food.SpoilsAt);
        Assert.Equal(before.Patches[bed.PatchId].Portions - 1, stocked.Patches[bed.PatchId].Portions);
        Assert.Null(stocked.People[gwen.Id].Provision);
        var reopened = World.Restore(stocked);
        for (int i = 232; i < 236; i++) reopened.Advance();
        var eaten = reopened.Observe();
        Assert.Null(CampAt(eaten).Store);
        Assert.Equal("Ate from camp", eaten.People[jori.Id].Goal.Action);
        Assert.Equal(0, eaten.People[jori.Id].Hunger);
        Assert.Equal(stocked.Patches[bed.PatchId], eaten.Patches[bed.PatchId]);
        Assert.Equal(JsonSerializer.Serialize(Run(1427, 236).Observe()),
            JsonSerializer.Serialize(World.Restore(eaten).Observe()));
        Assert.Equal(portion, CampAt(World.Revisit(eaten, 232, TestContext.Current.CancellationToken)).Store);

        var missing = eaten.Events.Where(e => e.Kind != "Stocked camp" || e.Tick != 232);
        Assert.Throws<InvalidDataException>(() => World.Restore(eaten with { Events = [.. missing] }));
        var camp = CampAt(stocked);
        stocked.Camps![Array.IndexOf(stocked.Camps!, camp)] = camp with { Store = portion with { GathererId = jori.Id } };
        Assert.Throws<InvalidDataException>(() => World.Restore(stocked));
    }

    [Fact]
    public void TwoHungryResidentsCannotEatTheSameStoredPortion()
    {
        var start = Run(1427, 235).Observe();
        var gwen = start.People.Single(p => p.Name == "Gwen");
        var jori = start.People.Single(p => p.Name == "Jori");
        int patch = gwen.Base!.PatchId;
        start.People[gwen.Id] = gwen with { Hunger = 39 };
        // Too hungry to walk to the richer tree, Jori can only eat within reach.
        start.People[jori.Id] = jori with { Hunger = 99 };
        var world = World.Restore(start);
        world.Advance();
        var after = World.Restore(world.Observe()).Observe();
        Assert.Equal("Ate from camp", after.People[gwen.Id].Goal.Action);
        Assert.Equal("Ate", after.People[jori.Id].Goal.Action);
        Assert.Equal(start.Patches[patch].Portions - 1, after.Patches[patch].Portions);
        var meals = after.Events.Where(e => e.Tick == 236 && e.Kind == "Ate from camp").ToArray();
        Assert.Equal(gwen.Id, Assert.Single(meals, e => e.CampSite == gwen.Base.Site).PersonId);
        var dara = after.People.Single(p => p.Name == "Dara");
        Assert.Equal(dara.Id, Assert.Single(meals, e => e.CampSite == dara.Base!.Site).PersonId);
        Assert.Null(after.Camps!.Single(c => c.Site == gwen.Base.Site).Store);
    }

    [Fact]
    public void AMealClaimCanLeaveTooLittleToStore()
    {
        var start = Run(1427, 231).Observe();
        var gwen = start.People.Single(p => p.Name == "Gwen");
        var jori = start.People.Single(p => p.Name == "Jori");
        int patch = gwen.Base!.PatchId;
        start.Patches[patch] = start.Patches[patch] with { Portions = 2 };
        start.People[jori.Id] = jori with { Hunger = 99 };
        var world = World.Restore(start);
        world.Advance();
        var after = World.Restore(world.Observe()).Observe();
        Assert.Equal("No surplus", after.People[gwen.Id].Goal.Action);
        Assert.Equal(1, after.Patches[patch].Portions);
        Assert.Null(after.Camps!.Single(c => c.Site == gwen.Base.Site).Store);
    }

    [Fact]
    public void HeatAndRoofLossSpoilStockBeforeMealsAndACaregiverCanShareASurvivingPortion()
    {
        var world = Run(1430, 196);
        var site = new Cell(13, -10);
        Camp AtBed(Snapshot state) => state.Camps!.Single(c => c.Site == site);
        var summer = world.Observe();
        Assert.Equal(197, AtBed(summer).Store!.Food.SpoilsAt);
        world.Advance();
        var expired = world.Observe();
        Assert.Contains(expired.Events, e => e.Tick == 197 && e.Kind == "Camp food spoiled" && e.CampSite == site);
        Assert.Equal(197, AtBed(expired).Store!.Food.PackedAt);

        for (int i = 197; i < 768; i++) world.Advance();
        var intact = world.Observe();
        Assert.True(AtBed(intact).Store!.Food.SpoilsAt > 769);
        var resumed = World.Restore(intact);
        resumed.Advance();
        var bare = resumed.Observe();
        Assert.False(AtBed(bare).Shelter!.Covered);
        Assert.Null(AtBed(bare).Store);
        Assert.Contains(bare.Events, e => e.Tick == 769 && e.Kind == "Camp food spoiled" && e.CampSite == site);

        for (int i = 769; i < 1738; i++) resumed.Advance();
        var saved = resumed.Observe();
        var dina = saved.People.Single(p => p.Name == "Dina");
        Assert.Equal("Reserved a camp share", dina.Goal.Action);
        var reopened = World.Restore(saved);
        reopened.Advance();
        var fed = World.Restore(reopened.Observe()).Observe();
        var mina = fed.People.Single(p => p.Name == "Mina");
        Assert.Equal("Received food", mina.Goal.Action);
        Assert.True(mina.Hunger < saved.People[mina.Id].Hunger);
    }
}