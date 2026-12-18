using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FireTests
{
    private static World Run(int seed, int hour)
    {
        var world = new World(seed, rules: RuleSet.FirstFire);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void KiraWakesSeesTheFlameAndSpendsHerShelterWoodKeepingItAlive()
    {
        var world = Run(1429, 37);
        var strike = world.Observe();
        var kira = strike.People.Single(p => p.Name == "Kira");
        Assert.Equal("Resting", kira.Goal.Action);
        Assert.Null(kira.SawFireAt);
        Assert.Equal(new Hearth(kira.Id, 37, 41), strike.Fire);
        world.Advance();
        world.Advance();
        var saw = world.Observe();
        Assert.Equal(39, saw.People[kira.Id].SawFireAt);
        Assert.Equal(3, saw.Shelters![kira.Id].Branches);
        Assert.Equal(41, saw.Fire!.OutAt);

        var resumed = World.Restore(saw);
        resumed.Advance();
        var tended = resumed.Observe();
        Assert.Equal("Tended fire", tended.People[kira.Id].Goal.Action);
        Assert.Equal(kira.Home, tended.People[kira.Id].At);
        Assert.Equal(2, tended.Shelters![kira.Id].Branches);
        Assert.Equal(45, tended.Fire!.OutAt);
        var last = World.Restore(tended);
        for (int i = 40; i < 53; i++) last.Advance();
        var ashes = last.Observe();
        Assert.Equal(new Hearth(kira.Id, 37, 53, 0), ashes.Fire);
        Assert.Equal(0, ashes.Shelters![kira.Id].Branches);
        Assert.Equal([40, 43, 47], ashes.Events.Where(e => e.Kind == "Tended fire").Select(e => e.Tick));
        Assert.Equal(JsonSerializer.Serialize(Run(1429, 53).Observe()), JsonSerializer.Serialize(ashes));
        Assert.Equal(ashes.Events, World.Restore(ashes).Observe().Events);
        Assert.Equal(strike.Fire, World.Revisit(ashes, 37, TestContext.Current.CancellationToken).Fire);

        var missing = ashes.Events.Where(e => e.Kind != "Saw fire" || e.PersonId != kira.Id);
        Assert.Throws<InvalidDataException>(() => World.Restore(ashes with { Events = [.. missing] }));
        Assert.Throws<InvalidDataException>(() => World.Restore(ashes with { Fire = tended.Fire }));
    }

    [Fact]
    public void ThirstCanCostTheFireEvenWithWoodLeft()
    {
        var saw = Run(1429, 39).Observe();
        var kira = saw.People.Single(p => p.Name == "Kira");
        saw.People[kira.Id] = kira with { Thirst = 46 };
        var world = World.Restore(saw);
        world.Advance();
        Assert.Equal("Seeking water", world.Observe().People[kira.Id].Goal.Action);
        world.Advance();
        var cold = world.Observe();
        Assert.Equal(new Hearth(kira.Id, 37, 41, 3), cold.Fire);
        var reopened = World.Restore(cold);
        for (int i = 41; i < 80; i++) reopened.Advance();
        Assert.DoesNotContain(reopened.Observe().Events, e => e.Kind == "Tended fire");
    }

    [Fact]
    public void AnUnwitnessedStrikeBurnsOutWithoutGivingAnyoneKnowledge()
    {
        var before = Run(1430, 25).Observe();
        Assert.Null(before.Fire);
        var world = World.Restore(before);
        for (int i = 25; i < 32; i++) world.Advance();
        var after = World.Restore(world.Observe()).Observe();
        Assert.Equal(new Hearth(22, 26, 30, 2), after.Fire);
        Assert.All(after.People, p => Assert.Null(p.SawFireAt));
        Assert.DoesNotContain(after.Events, e => e.Kind is "Saw fire" or "Tended fire");
        Assert.Equal(Run(1430, 32).Observe().Events, after.Events);
    }
}
