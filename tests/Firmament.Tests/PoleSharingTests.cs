using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class PoleSharingTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void JoriAsksDaraForTheSpareThenCarriesItHomeAcrossASave()
    {
        var world = new World(1427, rules: RuleSet.PoleSharing);
        var before = Advance(world, 207);
        var jori = before.People.Single(p => p.Name == "Jori");
        var dara = before.People.Single(p => p.Name == "Dara");
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var home = jori.Base!.Site;
        Assert.Equal(RuleSet.PoleSharing.Label(), before.Rules);
        Assert.Equal(5 * Frontier.HoursPerYear, before.TimberRegrowHours);
        Assert.Equal(home, jori.Expedition!.From);
        Assert.NotEqual(home, dara.At);
        Assert.Equal(1, jori.At.Distance(dara.At, true));
        Assert.Equal(jori.At, gwen.At);
        Assert.NotNull(gwen.Expedition!.Food);
        var stock = before.Camps!.Single(c => c.Site == dara.At).Woodpile!;
        Assert.Equal(2, stock.Length);

        var handoff = Advance(world, 1);
        var carrier = handoff.People[jori.Id];
        Assert.Equal(jori.At, carrier.At);
        Assert.Equal(dara.At, handoff.People[dara.Id].At);
        Assert.Null(carrier.Expedition);
        Assert.Equal(stock[1].Tree, carrier.TimberFrom);
        Assert.Equal(gwen.Expedition.Food, handoff.People[gwen.Id].Expedition!.Food);
        Assert.Equal(stock[0], Assert.Single(handoff.Camps!.Single(c => c.Site == dara.At).Woodpile!));
        Assert.Equal(before.Fellings, handoff.Fellings);
        var transfer = handoff.Events.Where(e => e.Tick == 208 && World.IsSettlementEvent(e));
        Assert.Collection(transfer, e =>
        {
            Assert.Equal("Shared a pole", e.Kind);
            Assert.Equal(dara.Id, e.PersonId);
            Assert.Equal(dara.At, e.CampSite);
            Assert.Equal(stock[1].Tree, e.Tree);
        }, e =>
        {
            Assert.Equal("Received a pole", e.Kind);
            Assert.Equal(jori.Id, e.PersonId);
            Assert.Contains(dara.Name, e.Detail);
            Assert.Contains($"hour {stock[1].StoredAt}", e.Detail);
        });

        var resumed = World.Restore(handoff);
        var arrival = Advance(resumed, 5);
        Assert.Equal(home, arrival.People[jori.Id].At);
        Assert.Null(arrival.People[jori.Id].TimberFrom);
        Assert.Contains(arrival.Events, e => e.PersonId == jori.Id && e.Tick == 213 &&
            e.Kind == "Delivered timber" && e.Tree == stock[1].Tree);
        var after = Advance(resumed, 1);
        var bed = after.Camps!.Single(c => c.Site == home).Shelter!;
        Assert.True(bed.Covered);
        Assert.Equal(jori.Id, bed.Parts[^1].BuilderId);
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 6)), JsonSerializer.Serialize(after));

        var old = Advance(new World(1427, rules: RuleSet.TimberRegrowth), 214);
        Assert.False(old.Camps!.Single(c => c.Site == home).Shelter!.Covered);
        Assert.DoesNotContain(old.Events, e => e.Kind is "Shared a pole" or "Received a pole");
    }

    [Fact]
    public void WrenKeepsTheLastPoleForTheRoofWhileEsmeWalksPast()
    {
        var world = new World(1422, rules: RuleSet.PoleSharing);
        var before = Advance(world, 783);
        var esme = before.People.Single(p => p.Name == "Esme");
        var wren = before.People.Single(p => p.Name == "Wren");
        Assert.NotNull(esme.Expedition);
        Assert.Equal(1, esme.At.Distance(wren.At, true));
        var reserved = Assert.Single(before.Camps!.Single(c => c.Site == wren.At).Woodpile!);

        var after = Advance(world, 1);
        var camp = after.Camps!.Single(c => c.Site == wren.At);
        Assert.Null(camp.Woodpile);
        Assert.Equal(reserved, camp.Shelter!.Parts[^1].Pole);
        Assert.Equal("Renewed camp roof", after.People[wren.Id].Goal.Action);
        Assert.NotNull(after.People[esme.Id].Expedition);
        Assert.Null(after.People[esme.Id].TimberFrom);
    }
}
