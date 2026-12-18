using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodMemoryTests
{
    [Fact]
    public void ZevCanSeeTheGroveSoAnOlderCountCannotChangeHisWalk()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        for (int i = 0; i < 409; i++) world.Advance();
        var state = world.Observe();
        var zev = state.People.Single(p => p.Name == "Zev");
        var grove = state.Patches.Single(p => p.Name == "Pear grove");
        var token = TestContext.Current.CancellationToken;
        var previous = World.Revisit(state, 363, token).People[zev.Id];
        Assert.Equal(new Sighting(grove.Id, 1, 321), previous.Memory.Single(m => m.PatchId == grove.Id));
        Assert.Equal(new Sighting(grove.Id, 0, 409), zev.Memory.Single(m => m.PatchId == grove.Id));
        var report = World.CompareFoodMemory(state, zev.Id, 409, token);
        Assert.NotNull(report);
        Assert.Null(report.Comparison);
        Assert.Contains("Zev could see Pear grove", report.Reason);
    }

    [Fact]
    public void BelasUpdatedCountMakesTheShorterWalkWorthTaking()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        for (int i = 0; i < 67; i++) world.Advance();
        var published = world.Observe();
        var before = JsonSerializer.Serialize(published);
        var token = TestContext.Current.CancellationToken;
        var choice = World.Revisit(published, 64, token);
        var bela = choice.People.Single(p => p.Name == "Bela");
        var grove = choice.Patches.Single(p => p.Name == "Pear grove");
        var bend = choice.Patches.Single(p => p.Name == "Bend pears");
        Assert.Equal(new Sighting(bend.Id, 6, 0), bela.Memory.Single(m => m.PatchId == bend.Id));
        Assert.Equal(Act.SeekFood, bela.Goal.Code);
        Assert.Equal(bend.Id, bela.Goal.PatchId);
        Assert.Contains("Shortest known walk to food: 3 steps", bela.Goal.Reason);
        Assert.Equal(2, grove.Portions);
        Assert.Equal(5, bend.Portions);

        var comparison = World.CompareFoodMemory(published, bela.Id, 64, token).Comparison;
        Assert.Equal(new FoodMemoryComparison(20, new(grove.Id, 8, 0), new(grove.Id, 6, 25), grove.Id), comparison);
        var retold = choice.Events.Select(e => e.PersonId == bela.Id && e.Tick == 64 && e.Code == Act.SeekFood
            ? e with { Kind = "Heading for the bend" } : e).ToArray();
        Assert.Contains(retold, e => e.Kind == "Heading for the bend");
        Assert.Equal(comparison, World.CompareFoodMemory(choice with { Events = retold }, bela.Id, 64, token).Comparison);
        Assert.Equal("Ate", published.People[bela.Id].Goal.Action);
        Assert.Equal(bend.Id, published.People[bela.Id].Goal.PatchId);
        Assert.Equal(before, JsonSerializer.Serialize(published));
        Assert.Equal(before, JsonSerializer.Serialize(World.Restore(published).Observe()));

        var altered = published.Events.ToArray();
        var sight = Array.FindIndex(altered, e => e.PersonId == bela.Id && e.Tick == 25 && e.Kind == "Saw");
        altered[sight] = altered[sight] with { Detail = "An inconsistent count." };
        Assert.Throws<InvalidDataException>(() =>
            World.CompareFoodMemory(published with { Events = altered }, bela.Id, 64, token));
    }

    [Fact]
    public void OnlyWalksToRememberedFruitAreComparable()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        for (int i = 0; i < 675; i++) world.Advance();
        var state = world.Observe();
        var walks = state.Events.Where(e => e.Code == Act.SeekFood).ToArray();
        Assert.NotEmpty(walks);
        Assert.All(walks, e => Assert.Equal($"Seeking {state.Patches[e.PatchId!.Value].Name}", e.Kind));
        Assert.Contains(state.Events, e => e.Code == Act.SeekWater);
        Assert.All(state.Events.Where(e => e.Kind is "Seeking timber" or "Seeking the river" or "Seeking water"),
            e => Assert.NotEqual(Act.SeekFood, e.Code));
        var view = JsonSerializer.SerializeToElement(walks[0], JsonSerializerOptions.Web);
        Assert.Equal("SeekFood", view.GetProperty("code").GetString());
    }

    [Fact]
    public void AChangedCountCanLeaveCorasDestinationAlone()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        for (int i = 0; i < 89; i++) world.Advance();
        var state = world.Observe();
        var cora = state.People.Single(p => p.Name == "Cora");
        var hill = state.Patches.Single(p => p.Name == "Hill pears");
        var token = TestContext.Current.CancellationToken;
        void Unavailable(int hour, string why)
        {
            var report = World.CompareFoodMemory(state, cora.Id, hour, token);
            Assert.Null(report.Comparison);
            Assert.Contains(why, report.Reason);
        }
        Unavailable(1, "first walk");
        Unavailable(46, "No walk");
        Unavailable(89, "same for both walks");
        Assert.Equal(hill.Id, World.Revisit(state, 45, token).People[cora.Id].Goal.PatchId);
        Assert.Equal(new FoodMemoryComparison(1, new(hill.Id, 5, 0), new(hill.Id, 4, 6), hill.Id),
            World.CompareFoodMemory(state, cora.Id, 45, token).Comparison);
    }
}
