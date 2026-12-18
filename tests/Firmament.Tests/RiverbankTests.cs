using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RiverbankTests
{
    private static Snapshot Run(int seed, int hour, bool banks = true)
    {
        var world = new World(seed, rules: banks ? RuleSet.Riverbanks : RuleSet.Migration);
        for (int i = 0; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AHotBankCanFeedDinaAndSupportACamp()
    {
        var state = Run(1425, 234);
        var land = new Frontier(state.Seed, planet: true);
        var tree = Assert.Single(state.Patches, p => !Frontier.InVale(p.Site));
        Assert.Equal('d', land.Terrain(tree.Site));
        Assert.Contains(land.Neighbors(tree.Site), c => Frontier.Fresh(land.Terrain(c)));
        var dina = state.People.Single(p => p.Name == "Dina");
        Assert.Equal(tree.Id, dina.Base?.PatchId);
        Assert.Equal(1, tree.Portions);
        Assert.Contains(state.Events, e => e.PersonId == dina.Id && e.Kind == "Ate" && e.PatchId == tree.Id);
        var resumed = World.Restore(state);
        resumed.Advance();
        Assert.Equal("Resting at camp", resumed.Observe().People[dina.Id].Goal.Action);

        var old = Run(1425, 234, banks: false);
        Assert.DoesNotContain(old.Patches, p => p.Site == tree.Site);
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Rules = RuleSet.Migration.Label() }));
    }

    [Fact]
    public void FindingFoodDoesNotGuaranteeACampAndWaterDoesNotGuaranteeFood()
    {
        var edge = Run(1426, 672);
        var tree = Assert.Single(edge.Patches, p => !Frontier.InVale(p.Site));
        Assert.Contains(edge.Events, e => e.Kind == "Ate" && e.PatchId == tree.Id);
        Assert.Empty(edge.Camps!);

        var dry = Run(1429, 672);
        Assert.Contains(dry.Events, e => e.Kind == "Drank" && e.Detail.Contains("spring"));
        Assert.DoesNotContain(dry.Patches, p => !Frontier.InVale(p.Site));
        Assert.Empty(dry.Camps!);
    }
}
