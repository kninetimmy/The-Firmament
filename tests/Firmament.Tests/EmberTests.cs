using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class EmberTests
{
    private static Snapshot Run(int seed, int hour)
    {
        var world = new World(seed, rules: RuleSet.Embers);
        for (int i = 0; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TwoCarriersOutlastTheSourceButOnlyOneLightsABough()
    {
        var start = Run(1453, 18);
        var lio = start.People.Single(p => p.Name == "Lio");
        var hale = start.People.Single(p => p.Name == "Hale");
        Assert.Equal(23, start.Fire!.OutAt);
        Assert.Equal(new Ember(0, lio.Home, 18), lio.Ember);
        Assert.Null(hale.Ember);

        var world = World.Restore(start);
        world.Advance();
        var both = world.Observe();
        Assert.Equal(22, both.Fire!.OutAt);
        Assert.Equal(new Ember(0, hale.Home, 19), both.People[hale.Id].Ember);
        var resumed = World.Restore(both);
        both.People[hale.Id] = both.People[hale.Id] with { Ember = lio.Ember };
        Assert.Throws<InvalidDataException>(() => World.Restore(both));

        for (int i = 19; i < 24; i++) resumed.Advance();
        var home = resumed.Observe();
        Assert.Equal(hale.Home, home.People[hale.Id].At);
        Assert.Equal(0, home.Fire!.WoodAtBurnout);
        Assert.Null(home.Kindled);
        resumed.Advance();
        var lit = resumed.Observe();
        Assert.Equal(new Hearth(hale.Id, 25, 29), Assert.Single(lit.Kindled!));
        Assert.Equal(home.Shelters![hale.Id].Branches - 1, lit.Shelters![hale.Id].Branches);
        Assert.Null(lit.People[hale.Id].Ember);
        Assert.Equal("Ate", lit.People[lio.Id].Goal.Action);
        Assert.NotNull(lit.People[lio.Id].Ember);

        resumed.Advance();
        var cooled = resumed.Observe();
        Assert.Null(cooled.People[lio.Id].Ember);
        Assert.Contains(cooled.Events, e => e.PersonId == lio.Id && e.Tick == 26 && e.Kind == "Ember cooled");
        Assert.Equal(JsonSerializer.Serialize(Run(1453, 26)), JsonSerializer.Serialize(World.Restore(cooled).Observe()));
        Assert.Null(World.Revisit(cooled, 24, TestContext.Current.CancellationToken).Kindled);
        var missing = cooled.Events.Where(e => e.PersonId != hale.Id || e.Kind != "Took an ember");
        Assert.Throws<InvalidDataException>(() => World.Restore(cooled with { Events = [.. missing] }));
        Assert.Throws<InvalidDataException>(() => World.Restore(cooled with { Kindled = null }));
    }

    [Fact]
    public void ADetourForWaterCanCostHaleTheFlame()
    {
        var start = Run(1453, 20);
        var hale = start.People.Single(p => p.Name == "Hale");
        start.People[hale.Id] = hale with { Thirst = 46 };
        var thirsty = World.Restore(start);
        thirsty.Advance();
        Assert.Equal("Seeking water", thirsty.Observe().People[hale.Id].Goal.Action);
        for (int i = 21; i < 27; i++) thirsty.Advance();
        var after = World.Restore(thirsty.Observe()).Observe();
        Assert.Null(after.Kindled);
        Assert.Contains(after.Events, e => e.PersonId == hale.Id && e.Tick == 27 && e.Kind == "Ember cooled");
    }

    [Fact]
    public void ACarriedFlameCanRelightTheOriginalSiteAfterTheStrikeBurnsOut()
    {
        var state = Run(1417, 38);
        var zev = state.People.Single(p => p.Name == "Zev");
        var yara = state.People.Single(p => p.Name == "Yara");
        Assert.Equal(37, state.Fire!.OutAt);
        Assert.Equal(yara.Id, Assert.Single(state.Kindled!).PlotId);
        Assert.Equal(new Ember(1, zev.Home, 38), zev.Ember);
        var resumed = World.Restore(state);
        for (int i = 38; i < 51; i++) resumed.Advance();
        var after = resumed.Observe();
        Assert.Equal(state.Fire, after.Fire);
        Assert.Equal(new Hearth(zev.Id, 43, 51, 0), after.Kindled![1]);
        Assert.Equal(after.Events, World.Revisit(after, 51, TestContext.Current.CancellationToken).Events);
        Assert.Equal(after.Kindled, World.Restore(after).Observe().Kindled);
    }

    [Fact]
    public void AResidentReturnsToTheAdoptedBedAndSpendsItsWood()
    {
        var start = Run(1579, 0);
        var ivo = start.People.Single(p => p.Name == "Ivo");
        var bank = new Cell(17, 18);
        // Start a tired forager on a known trail beside fruit and fresh water.
        start.People[ivo.Id] = ivo with
        {
            At = bank,
            Trail = [new(17, 15), new(17, 16), new(17, 17), bank],
            Hunger = 40,
            Thirst = 0,
            Fatigue = 23
        };
        var world = World.Restore(start);
        for (int i = 0; i < 10; i++) world.Advance();
        var away = world.Observe();
        var resident = away.People[ivo.Id];
        Assert.Equal(bank, resident.Base?.Site);
        // Place the resident back in the valley when lightning strikes.
        away.People[ivo.Id] = resident with { At = new(17, 14), Thirst = 0 };
        var returning = World.Restore(away);
        returning.Advance();
        var taken = returning.Observe();
        Assert.Equal(bank, taken.People[ivo.Id].Ember?.Destination);
        var reopened = World.Restore(taken);
        for (int i = 11; i < 19; i++) reopened.Advance();
        var after = reopened.Observe();
        Assert.Equal(bank, after.People[ivo.Id].At);
        var cai = after.People.Single(p => p.Name == "Cai");
        Assert.Collection(after.Kindled!,
            fire => Assert.Equal(new Hearth(ivo.Id, 16, 24) { CampSite = bank }, fire),
            fire => Assert.Equal(new Hearth(cai.Id, 19, 23), fire));
        Assert.Equal(away.Shelters![ivo.Id].Branches, after.Shelters![ivo.Id].Branches);
        var bed = after.Camps!.Single(c => c.Site == bank);
        Assert.Equal(away.Camps!.Single(c => c.Site == bank).Shelter!.Branches - 2, bed.Shelter!.Branches);
        Assert.Equal(18, bed.LastUsed);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(World.Restore(after).Observe()));
    }

    [Fact]
    public void ReachingHomeWithAnEmberIsNotEnoughWithoutLooseWood()
    {
        var state = Run(1435, 64);
        var cora = state.People.Single(p => p.Name == "Cora");
        Assert.Equal(cora.Home, cora.At);
        Assert.Equal(0, state.Shelters![cora.Id].Branches);
        Assert.Equal("Lost an ember", cora.Goal.Action);
        Assert.Null(cora.Ember);
        Assert.Null(World.Restore(state).Observe().Kindled);
    }
}