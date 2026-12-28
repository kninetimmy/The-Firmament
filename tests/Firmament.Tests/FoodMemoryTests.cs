using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodMemoryTests
{
    [Fact]
    public void NewAndChangedSightingsKeepDiscoveryOrder()
    {
        var world = new World(1551, regrowth: false, rules: RuleSet.CoastalFounders);
        world.Advance();
        var first = world.Observe();
        var esme = first.People.Single(p => p.Name == "Esme Ash");
        Assert.Equal(new Sighting[] { new(32, 6, 1), new(37, 6, 1), new(53, 4, 1) }, esme.Memory);
        Assert.Equal([37, 53], first.Events.Where(e => e.Tick == 1 && e.PersonId == esme.Id && e.Code == Act.Saw)
            .Select(e => e.PatchId!.Value));

        for (int hour = 2; hour <= 22; hour++) world.Advance();
        var tavi = world.Observe().People.Single(p => p.Name == "Tavi Brook");
        world.Advance();
        var next = world.Observe();

        // A new grove and a changed count at the bush share the same old array position.
        Assert.Equal(new Sighting[] { new(15, 3, 21), new(16, 2, 16), new(46, 3, 22), new(49, 4, 14) }, tavi.Memory);
        Assert.Equal(new Sighting[] { tavi.Memory[0], tavi.Memory[1], new(17, 6, 23), new(46, 2, 23), tavi.Memory[3] },
            next.People[tavi.Id].Memory);
        Assert.Equal([(Act.Saw, (int?)17), (Act.Saw, 46), (Act.Drank, null)],
            next.Events.Where(e => e.Tick == 23 && e.PersonId == tavi.Id).Select(e => (e.Code, e.PatchId)));
    }

    [Fact]
    public void WeatherComesBeforeNewSightingsOnTheSameWalk()
    {
        var start = new World(1551, regrowth: false, rules: RuleSet.CoastalFounders).Observe();
        var esme = start.People.Single(p => p.Name == "Esme Ash");
        start.People[esme.Id] = esme with { Fatigue = 0, Thirst = 48, Hunger = 0 };
        var grid = start.Ecology!;
        int region = grid.Index(esme.At);
        grid.Regions[region] = grid.Regions[region] with { Weather = WeatherKind.Snow };

        var world = new World(start.Seed, regrowth: false, rules: start.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(world, start);
        world.Advance();

        var next = world.Observe();
        Assert.Equal(2, next.People[esme.Id].Fatigue);
        Assert.Equal(WeatherKind.Snow, next.People[esme.Id].LocalWeather);
        Assert.Equal([(Act.SawWeather, (int?)null), (Act.Saw, 37), (Act.Saw, 53)],
            next.Events.Where(e => e.Tick == 1 && e.PersonId == esme.Id && e.Code is Act.SawWeather or Act.Saw)
                .Select(e => (e.Code, e.PatchId)));
    }

    [Fact]
    public void AQuietRecountLeavesAnUnreadSnapshotAlone()
    {
        var world = new World(1551, regrowth: false, rules: RuleSet.CoastalFounders);
        for (int i = 0; i < 58; i++) world.Advance();
        var gwen = world.Observe().People.Single(p => p.Name == "Gwen Dell");
        world.Advance();
        var next = world.Observe();
        var refreshed = next.People[gwen.Id].Memory;

        // Long memories are copied on first read, deliberately after the recount.
        Assert.Equal(new Sighting[] { new(101, 4, 58), new(102, 4, 58) }, gwen.Memory[^2..]);
        Assert.Equal(new Sighting[] { new(101, 4, 59), new(102, 4, 59) }, refreshed[^2..]);
        Assert.Equal(gwen.Memory[..^2], refreshed[..^2]);
        Assert.DoesNotContain(next.Events, e => e.Tick == 59 && e.PersonId == gwen.Id && e.Code is Act.Saw or Act.Empty);
    }

    [Fact]
    public void StillEmptyPatchesAreOnlyReportedAgainAfterAFullDay()
    {
        var world = new World(1551, regrowth: false, rules: RuleSet.CoastalFounders);
        for (int i = 0; i < 59; i++) world.Advance();
        var bram = world.Observe().People.Single(p => p.Name == "Bram Pike");
        Assert.Equal(new Sighting[] { new(1, 0, 36), new(10, 0, 36) }, bram.Memory);
        world.Advance();
        var day = world.Observe();
        Assert.Equal(new Sighting[] { new(1, 0, 60), new(10, 0, 60) }, day.People[bram.Id].Memory);
        Assert.Equal(new Incident[]
        {
            new(60, bram.Id, Act.Empty, "Shore pears (5653, -1259) is still empty. Last checked at hour 36.", 1),
            new(60, bram.Id, Act.Empty, "Shore pears (5654, -1260) is still empty. Last checked at hour 36.", 10)
        }, day.Events.Where(e => e.Tick == 60 && e.PersonId == bram.Id && e.Code is Act.Saw or Act.Empty));

        for (int hour = 61; hour <= 81; hour++) world.Advance();
        var ena = world.Observe().People.Single(p => p.Name == "Ena Pike");
        Assert.Contains(new Sighting(8, 0, 59), ena.Memory);
        world.Advance();
        var recheck = world.Observe();
        Assert.Contains(new Sighting(8, 0, 82), recheck.People[ena.Id].Memory);
        Assert.Contains(new Sighting(14, 0, 82), recheck.People[ena.Id].Memory);
        Assert.DoesNotContain(recheck.Events, e => e.Tick == 82 && e.PersonId == ena.Id && e.Code is Act.Saw or Act.Empty);
    }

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
