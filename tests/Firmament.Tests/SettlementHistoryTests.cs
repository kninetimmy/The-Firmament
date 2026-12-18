using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class SettlementHistoryTests
{
    [Fact]
    public void ATradeAppearsOnceOnEachSideAndOnlyAfterItHappens()
    {
        var world = new World(1427, rules: RuleSet.Traditions);
        for (int i = 0; i < 228; i++) world.Advance();
        var state = world.Observe();
        var buyer = new Cell(10, -9);
        var seller = new Cell(10, -6);
        var earlier = ValleyClock.CampEvents(state, buyer, 208);
        Assert.All(earlier, e => Assert.True(e.Tick <= 208));
        Assert.DoesNotContain(earlier, e => e.Exchange != null);
        var bought = Assert.Single(ValleyClock.CampEvents(state, buyer, 209), e => e.Exchange != null);
        var sold = Assert.Single(ValleyClock.CampEvents(state, seller, 209), e => e.Exchange != null);
        Assert.Equal("Bought a pole", bought.Kind);
        Assert.Equal("Sold a pole", sold.Kind);
        Assert.Equal(bought.Exchange, sold.Exchange);
        Assert.Contains(ValleyClock.CampEvents(state, seller, 228), e => e.Kind == "Camp food spoiled");
        Assert.Contains(ValleyClock.CampEvents(state, buyer, 216), e => e.Kind == "Laid roof");
    }
}
