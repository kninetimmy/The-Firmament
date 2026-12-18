using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TimberRegrowthTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void YaraTakesOneNewStemFromTavisSiteAfterReopening()
    {
        var world = new World(1425, rules: RuleSet.TimberRegrowth);
        var before = Advance(world, 3833);
        var site = new Cell(25, 19);
        var first = Assert.Single(before.Fellings!, f => f.Site == site);
        Assert.Equal("Tavi", before.People[first.PersonId].Name);
        Assert.Equal(267, first.Tick);
        Assert.Equal(5 * Frontier.HoursPerYear, before.TimberRegrowHours);
        Assert.True(first.Tick + before.TimberRegrowHours <= before.Tick);

        var resumed = World.Restore(before);
        var after = Advance(resumed, 1);
        var yara = after.People.Single(p => p.Name == "Yara");
        Assert.Equal(site, yara.TimberFrom);
        Assert.Equal([first, new Felling(site, after.Tick, yara.Id)], after.Fellings!.Where(f => f.Site == site));
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 1)), JsonSerializer.Serialize(after));

        // Losing the old cut must invalidate the save even though the current stump still agrees.
        var missing = after.Fellings!.Where(c => c != first).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(after with { Fellings = missing }));
    }

    [Fact]
    public void SettlementWorldsKeepTheirStumpsAndTheFiniteControlDisablesBothKindsOfGrowth()
    {
        var original = Advance(new World(1425, rules: RuleSet.Settlements), 3834);
        Assert.Null(original.TimberRegrowHours);
        Assert.Single(original.Fellings!, c => c.Site == new Cell(25, 19));
        Assert.DoesNotContain(original.Fellings!, c => c.Tick == original.Tick);

        var finite = new World(1425, rules: RuleSet.TimberRegrowth, regrowth: false).Observe();
        Assert.Equal(RuleSet.TimberRegrowth.Label(), finite.Rules);
        Assert.Null(finite.TimberRegrowHours);
        Assert.All(finite.Patches, patch => Assert.Equal(0, patch.RegrowHours));
    }
}
