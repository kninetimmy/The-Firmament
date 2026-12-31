using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class SettlementHistoryTests
{
    [Theory]
    [InlineData(58)]
    [InlineData(132)]
    public void PortChaptersRequireAFoundingAndStopAtTheViewedHour(int version)
    {
        var site = new Cell(2157, 7);
        var origin = new BranchOrigin(new(1048, 7), 10, 30, 1, 2) { ReturnHeading = version >= 94 ? 2 : null };
        var port = new Camp(site, 1, 30, 50, 2, 48) { Origin = origin };
        var inland = port with { Site = new(1, 2), Origin = origin with { LeaderId = 3, ReturnHeading = null } };
        Incident At(int hour, int id, Act code, Cell? at = null) => new(hour, id, code, code.Label()) { CampSite = at };
        var state = new World(rules: (RuleSet)version).Observe() with
        {
            Tick = 50,
            Camps = [port, inland],
            Events = [
                At(5, 1, Act.BoardedShip), At(10, 1, Act.PlannedCrossing), At(12, 1, Act.BoardedShip),
                At(12, 2, Act.BoardedShip), At(27, 1, Act.MadeLandfall), At(28, 1, Act.DugWell, site),
                At(29, 1, Act.PlantedOrchard), At(30, 3, Act.SettledTogether, inland.Site),
                At(30, 1, Act.FoundedPort, site), At(31, 2, Act.LaidRoof, site), At(33, 2, Act.LaidRoof, site),
                At(34, 3, Act.Born, inland.Site), At(40, 4, Act.Born, site)
            ]
        };
        var cancellation = TestContext.Current.CancellationToken;
        Assert.Empty(PortHistory.Read(state, 29, cancellation));
        var chapter = Assert.Single(PortHistory.Read(state, 35, cancellation));
        Assert.Equal(site, chapter.Site);
        Assert.Equal([10, 12, 27, 28, 29, 30, 31], chapter.Events.Select(e => e.Tick));
        var birth = Assert.Single(PortHistory.Read(state, 40, cancellation)).Events[^1];
        Assert.Equal((Act.Born, 4), (birth.Code, birth.PersonId));
    }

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
