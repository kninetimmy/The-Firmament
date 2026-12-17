using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodMemoryTests
{
    [Fact]
    public void BelasUpdatedCountMakesTheShorterWalkWorthTaking()
    {
        var world = new World(1427, foodAndWater: true);
        for (int i = 0; i < 67; i++) world.Advance();
        var published = world.Observe();
        var before = JsonSerializer.Serialize(published);
        var token = TestContext.Current.CancellationToken;
        var choice = World.Revisit(published, 64, token);
        var bela = choice.People.Single(p => p.Name == "Bela");
        var grove = choice.Patches.Single(p => p.Name == "Pear grove");
        var bend = choice.Patches.Single(p => p.Name == "Bend pears");
        Assert.Equal(new Sighting(bend.Id, 6, 0), bela.Memory.Single(m => m.PatchId == bend.Id));
        Assert.Equal(bend.Id, bela.Goal.PatchId);
        Assert.Contains("Shortest known walk to food: 3 steps", bela.Goal.Reason);
        Assert.Equal(2, grove.Portions);
        Assert.Equal(5, bend.Portions);

        var comparison = World.CompareFoodMemory(published, bela.Id, 64, token);
        Assert.Equal(new FoodMemoryComparison(20, new(grove.Id, 8, 0), new(grove.Id, 6, 25), grove.Id), comparison);
        Assert.Equal("Ate", published.People[bela.Id].Goal.Action);
        Assert.Equal(bend.Id, published.People[bela.Id].Goal.PatchId);
        Assert.Equal(before, JsonSerializer.Serialize(published));
        Assert.Equal(before, JsonSerializer.Serialize(World.Restore(published).Observe()));

        var sight = Array.FindIndex(published.Events, e => e.PersonId == bela.Id && e.Tick == 25 && e.Kind == "Saw");
        published.Events[sight] = published.Events[sight] with { Detail = "An inconsistent count." };
        Assert.Throws<InvalidDataException>(() => World.CompareFoodMemory(published, bela.Id, 64, token));
    }

    [Fact]
    public void AChangedCountCanLeaveCorasDestinationAlone()
    {
        var world = new World(1427, foodAndWater: true);
        for (int i = 0; i < 89; i++) world.Advance();
        var state = world.Observe();
        var cora = state.People.Single(p => p.Name == "Cora");
        var hill = state.Patches.Single(p => p.Name == "Hill pears");
        var token = TestContext.Current.CancellationToken;
        Assert.Null(World.CompareFoodMemory(state, cora.Id, 1, token)); // First walk.
        Assert.Null(World.CompareFoodMemory(state, cora.Id, 46, token)); // Already walking.
        Assert.Null(World.CompareFoodMemory(state, cora.Id, 89, token)); // Same remembered count.
        Assert.Equal(hill.Id, World.Revisit(state, 45, token).People[cora.Id].Goal.PatchId);
        Assert.Equal(new FoodMemoryComparison(1, new(hill.Id, 5, 0), new(hill.Id, 4, 6), hill.Id),
            World.CompareFoodMemory(state, cora.Id, 45, token));
    }
}
