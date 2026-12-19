using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TradeVisitReplayTests
{
    private static void Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
    }

    [Fact]
    public void KiraWaitsForRaeAndBringsHomeThePoleAfterReopening()
    {
        const int seed = 2172, kira = 10, rae = 107, uma = 270;
        const int arrivalHour = 691, waitHour = 692, saleHour = 693, feedHour = 701, returnHour = 863;
        var world = new World(seed, rules: RuleSet.CaregiverTrade);
        Advance(world, arrivalHour);
        var arrival = world.Observe();
        var site = arrival.People[kira].At;
        Assert.Equal(site, arrival.People[rae].Base!.Site);
        Assert.Equal(site, arrival.People[rae].At);
        Assert.Equal(Act.SleepUnderRoof, arrival.People[rae].Goal.Code);

        world.Advance();
        var wait = world.Observe();
        var buyer = wait.People[kira];
        Assert.Equal(Act.WaitedForTrade, buyer.Goal.Code);
        Assert.Equal(waitHour, buyer.Goal.Since);
        Assert.Equal(site, buyer.At);
        Assert.Equal(Act.Rested, wait.People[rae].Goal.Code);

        var trek = buyer.Trek!;
        var stores = trek.Caravan!.Stores;
        Assert.Equal(arrival.People[kira].Trek!.Caravan!.Stores.AsEnumerable(), stores);
        var pile = wait.Camps!.Single(c => c.Site == site).Woodpile!;
        Assert.True(pile.Length > 1);
        var pole = pile[^1];
        var exchange = new Exchange(kira, rae, trek.From, site, stores[0], pole);
        var resumed = World.Restore(wait);
        world.Advance();
        resumed.Advance();
        CheckSale(world.Observe());
        CheckSale(resumed.Observe());

        Advance(world, feedHour - saleHour);
        Advance(resumed, returnHour - saleHour);
        var fed = world.Observe();
        var returned = resumed.Observe();
        Assert.Equal(Act.Fed, fed.People[uma].Goal.Code);
        Assert.Equal(5, fed.People[uma].Hunger);
        Assert.Equal(MealAt(fed, rae, Act.Feed), MealAt(returned, rae, Act.Feed));
        Assert.Equal(MealAt(fed, uma, Act.Fed), MealAt(returned, uma, Act.Fed));
        var home = returned.People[kira];
        Assert.Equal(Act.ReturnedFromTrade, home.Goal.Code);
        Assert.Equal(trek.From, home.At);
        Assert.Equal(pole.Tree, home.TimberFrom);

        var legacy = new World(seed, rules: RuleSet.TradeStops);
        Advance(legacy, waitHour);
        Assert.Contains(legacy.ReadJournal().Events, e =>
            e.Tick == waitHour && e.PersonId == kira && e.Code == Act.MissedTrade);

        void CheckSale(Snapshot sale)
        {
            var bought = Assert.Single(sale.Events, e => e.Tick == saleHour && e.PersonId == kira && e.Code == Act.Bought);
            var sold = Assert.Single(sale.Events, e => e.Tick == saleHour && e.PersonId == rae && e.Code == Act.Sold);
            Assert.Equal(exchange, bought.Exchange);
            Assert.Equal(exchange, sold.Exchange);
            Assert.Equal(pole.Tree, sale.People[kira].TimberFrom);
            Assert.Equal(stores.Skip(1), sale.People[kira].Trek!.Caravan!.Stores);
            var market = sale.Camps!.Single(c => c.Site == site);
            Assert.Equal(pile[..^1], market.Woodpile);
            Assert.Contains(new CampPortion(kira, exchange.Food) { TradedAt = saleHour }, market.Reserve!);
            var child = sale.People[uma];
            Assert.Equal(rae, child.Caregiver?.PersonId ?? child.ParentId);
            Assert.Equal(sale.People[rae].At, child.At);
            Assert.Equal(Act.InCare, child.Goal.Code);
        }

        Incident MealAt(Snapshot state, int person, Act act) =>
            Assert.Single(state.Events, e => e.Tick == feedHour && e.PersonId == person && e.Code == act);
    }
}
