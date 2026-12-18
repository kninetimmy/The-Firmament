using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ReserveTests
{
    private static readonly Cell Site = new(10, -9);

    private static CampPortion[] Stock(Snapshot s) => s.Camps!.Single(c => c.Site == Site).Reserve ?? [];

    [Fact]
    public void TheTwoPortionsUnderJorisRoofKeepTheirDonorAndSeparateExpiryTimes()
    {
        var world = new World(1427, rules: RuleSet.Reserves);
        for (int i = 0; i < 233; i++) world.Advance();
        var saved = world.Observe();
        var stock = Stock(saved);
        Assert.Equal([232, 233], stock.Select(p => p.Food.PackedAt));
        Assert.Equal([256L, 257L], stock.Select(p => p.Food.SpoilsAt));
        Assert.All(stock, p => Assert.Equal("Gwen", saved.People[p.GathererId].Name));
        var resumed = World.Restore(saved);
        stock[0] = stock[1];
        Assert.Throws<InvalidDataException>(() => World.Restore(saved));
        Assert.Equal(232, Stock(world.Observe())[0].Food.PackedAt);

        for (int i = 233; i < 236; i++) resumed.Advance();
        var fed = resumed.Observe();
        Assert.Equal(233, Assert.Single(Stock(fed)).Food.PackedAt);
        var jori = fed.People.Single(p => p.Name == "Jori");
        Assert.Equal("Ate from camp", jori.Goal.Action);
        Assert.Equal(0, jori.Hunger);
        Assert.Contains("Gwen", jori.Goal.Reason);
    }

    [Fact]
    public void LosingTheLastPortionCostsAnHourAndLeavesTheContributorsMealIntact()
    {
        var world = new World(1427, rules: RuleSet.Reserves);
        for (int i = 0; i < 275; i++) world.Advance();
        var before = world.Observe();
        var portion = Assert.Single(Stock(before));
        var gwen = before.People[portion.GathererId];
        var jori = before.People.Single(p => p.Name == "Jori");
        Assert.Equal(264, portion.Food.PackedAt);
        Assert.Equal(Site, gwen.At);
        Assert.Equal(Site, jori.At);
        world.Advance();
        var refused = world.Observe();
        var loser = refused.People[jori.Id];
        Assert.Equal("Claim refused", loser.Goal.Action);
        Assert.Contains(gwen.Name, loser.Goal.Reason);
        Assert.Equal(jori.Hunger + 1, loser.Hunger);
        Assert.Equal(Site, loser.At);
        Assert.Equal(portion, Assert.Single(Stock(refused)));

        world.Advance();
        Assert.NotEqual(Site, world.Observe().People[jori.Id].At);
        for (int i = 277; i < 282; i++) world.Advance();
        var eaten = world.Observe();
        Assert.Empty(Stock(eaten));
        Assert.Equal("Ate from camp", eaten.People[gwen.Id].Goal.Action);
        Assert.Equal(JsonSerializer.Serialize(refused), JsonSerializer.Serialize(
            World.Revisit(eaten, 276, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void EveryCampDepositEndsInExactlyOneMealLossOrRemainingPortion()
    {
        var world = new World(1427, rules: RuleSet.Reserves);
        for (int i = 0; i < 1050; i++) world.Advance();
        var s = world.Observe();
        foreach (var camp in s.Camps!)
        {
            var entries = s.Events.Where(e => e.CampSite == camp.Site).ToArray();
            int deposits = entries.Count(e => e.Kind == "Stocked camp");
            int taken = entries.Count(e => e.Kind is "Ate from camp" or "Reserved a camp share");
            int lost = entries.Count(e => e.Kind == "Camp food spoiled");
            Assert.Equal(deposits, taken + lost + (camp.Reserve?.Length ?? 0));
            Assert.All(camp.Reserve ?? [], p => Assert.True(p.Food.SpoilsAt > s.Tick));
        }
        Assert.Contains(s.Events, e => e.Kind == "Camp food spoiled");
    }
}
