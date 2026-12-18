using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SettlementTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Orchard(Snapshot state) => state.Camps!.Single(c => c.Site == new Cell(13, -10));

    [Fact]
    public void EnaRenewsTheSharedRoofWithMarasPoleBeforeTheOldCoverFails()
    {
        var world = new World(1430, rules: RuleSet.Settlements);
        var before = Advance(world, 1393);
        var camp = Orchard(before);
        var mara = before.People.Single(p => p.Name == "Mara");
        var ena = before.People.Single(p => p.Name == "Ena");
        var pole = camp.Woodpile![0];
        Assert.Equal(mara.Id, pole.SupplierId);
        Assert.Equal(2, camp.Woodpile.Length);
        Assert.Contains(before.Fellings!, cut => cut.Site == pole.Tree && cut.PersonId == mara.Id &&
            cut.Tick < pole.StoredAt);
        Assert.True(camp.Shelter!.Covered);
        var oldRoof = camp.Shelter.Parts[^1];
        var resumed = World.Restore(before);
        var after = Advance(resumed, 1);
        var renewed = Orchard(after);
        Assert.True(renewed.Shelter!.Covered);
        Assert.True(after.Tick < oldRoof.Tick + Frontier.HoursPerYear);
        Assert.Equal(camp.Shelter.Parts[..^1], renewed.Shelter.Parts[..^1]);
        var replacement = renewed.Shelter.Parts[^1];
        Assert.Equal(ena.Id, replacement.BuilderId);
        Assert.Equal(pole, replacement.Pole);
        Assert.Equal(camp.Woodpile[1], Assert.Single(renewed.Woodpile!));
        Assert.Equal(camp.Mandate, renewed.Mandate);
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 1)), JsonSerializer.Serialize(after));

        camp.Woodpile[0] = camp.Woodpile[1];
        Assert.Throws<InvalidDataException>(() => World.Restore(before));
        Assert.Equal(pole, Orchard(resumed.Observe()).Shelter!.Parts[^1].Pole);
    }

    [Fact]
    public void MinaUsesTheSpareNextDoorAndTheReservedPoleStillCoversTheCamp()
    {
        var world = new World(1430, rules: RuleSet.Settlements);
        var before = Advance(world, 9406);
        var camp = Orchard(before);
        var mina = before.People.Single(p => p.Name == "Mina");
        Assert.Contains(before.Events, e => e.PersonId == mina.Id && e.Kind == "Born" && e.CampSite == camp.Site);
        Assert.Null(mina.Base);
        Assert.Equal(1, mina.Home.Distance(camp.Site, true));
        Assert.False(before.Shelters![mina.Id].Covered);
        var reserved = camp.Woodpile![0];
        var spare = camp.Woodpile[1];
        Assert.Equal(mina.ParentId, spare.SupplierId);

        var after = Advance(world, 1);
        var home = after.Shelters![mina.Id];
        Assert.True(home.Covered);
        Assert.Equal(mina.Id, home.Parts[^1].BuilderId);
        Assert.Equal(spare, home.Parts[^1].Pole);
        Assert.Equal(reserved, Assert.Single(Orchard(after).Woodpile!));
        Assert.Contains(after.Events, e => e.Tick == after.Tick && e.PersonId == mina.Id &&
            e.Tree == spare.Tree && e.CampSite == camp.Site && World.IsSettlementEvent(e));
        var later = Advance(world, 214);
        Assert.Equal(reserved, Orchard(later).Shelter!.Parts[^1].Pole);
        Assert.Equal(spare, later.Shelters![mina.Id].Parts[^1].Pole);
    }

    [Fact]
    public void AbandoningTheCampLosesTheReservedPoleExactlyOnce()
    {
        var world = new World(1425, rules: RuleSet.Settlements);
        var site = new Cell(17, 20);
        var camp = Advance(world, 1510).Camps!.Single(c => c.Site == site);
        var pole = Assert.Single(camp.Woodpile!);
        var state = Advance(world, 2);
        var ruins = state.Camps!.Single(c => c.Site == site);
        Assert.True(ruins.IsRuin(state.Tick));
        Assert.Null(ruins.Woodpile);
        var loss = Assert.Single(state.Events, e => e.Kind == "Woodpile lost" && e.Tree == pole.Tree);
        Assert.Equal(camp.LastUsed + camp.DecayHours, loss.Tick);
        Assert.Equal(pole.SupplierId, loss.PersonId);
    }
}
