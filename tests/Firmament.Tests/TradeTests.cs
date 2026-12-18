using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TradeTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void GwenPaysWithTrailFoodAndCarriesThePoleBackToTheRoof()
    {
        var world = new World(1427, rules: RuleSet.Trade);
        var before = Advance(world, 208);
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var yara = before.People.Single(p => p.Name == "Yara");
        var pile = before.Camps!.Single(c => c.Site == yara.At).Woodpile!;
        var meal = gwen.Expedition!.Food!;
        Assert.Equal(1, gwen.At.Distance(yara.At));
        var sale = Advance(world, 1);
        var accounts = sale.Events.Where(e => e.Exchange != null).ToArray();
        Assert.Equal(2, accounts.Length);
        Assert.All(accounts, e => Assert.Equal(new Exchange(gwen.Id, yara.Id, gwen.Base!.Site,
            yara.At, meal, pile[1]), e.Exchange));
        Assert.Equal(gwen.At, sale.People[gwen.Id].At);
        Assert.Equal(yara.At, sale.People[yara.Id].At);
        Assert.Null(sale.People[gwen.Id].Expedition);
        Assert.Equal(pile[1].Tree, sale.People[gwen.Id].TimberFrom);
        var seller = sale.Camps!.Single(c => c.Site == yara.At);
        Assert.Equal(pile[0], Assert.Single(seller.Woodpile!));
        var traded = Assert.Single(seller.Reserve!);
        Assert.Equal(meal, traded.Food);
        Assert.Equal(209, traded.TradedAt);
        Assert.Equal(228, traded.Food.SpoilsAt);
        Assert.Contains(sale.People[yara.Id].Encounters!, e => e.OtherId == gwen.Id && !e.Refused);

        var reopened = World.Restore(sale);
        var end = Advance(reopened, 19);
        Assert.Contains(end.Events, e => e.Tick == 215 && e.Kind == "Delivered timber" &&
            e.Tree == pile[1].Tree && e.PersonId == gwen.Id);
        Assert.Contains(end.Events, e => e.Tick == 216 && e.Kind == "Laid roof" && e.CampSite == gwen.Base!.Site);
        Assert.Contains(end.Events, e => e.Tick == 228 && e.Kind == "Camp food spoiled" && e.CampSite == yara.At);
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 19)), JsonSerializer.Serialize(end));
        seller.Reserve![0] = traded with { TradedAt = 204 };
        Assert.Throws<InvalidDataException>(() => World.Restore(sale));
    }

    [Fact]
    public void DaraKeepsTheOnlyPoleAndJoriKeepsTheMeal()
    {
        var world = new World(1421, rules: RuleSet.Trade);
        var before = Advance(world, 207);
        var jori = before.People.Single(p => p.Name == "Jori");
        var dara = before.People.Single(p => p.Name == "Dara");
        var original = before.Camps!.Single(c => c.Site == dara.At);
        var after = Advance(world, 1);
        var visitor = after.People[jori.Id];
        var camp = after.Camps!.Single(c => c.Site == dara.At);
        Assert.Equal("Trade refused", visitor.Goal.Action);
        Assert.Equal(jori.Expedition!.Food, visitor.Expedition!.Food);
        Assert.Equal(jori.At, visitor.At);
        Assert.Null(visitor.TimberFrom);
        Assert.Equal(original.Woodpile, camp.Woodpile);
        Assert.Equal(original.Reserve, camp.Reserve);
        Assert.Contains(visitor.Encounters!, e => e.OtherId == dara.Id && e.Refused);
        Assert.DoesNotContain(Advance(world, 1).Events, e => e.Tick == 209 && e.PersonId == jori.Id && e.Exchange != null);
    }
}
