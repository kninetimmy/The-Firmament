using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodTallyTests
{
    private static readonly Cell Bin = new(-30920, -5695);
    private const int Wren = 172, Lio = 191;

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    [Fact]
    public void TheSameMarksLeadOneWalkerToAMealAndAnotherToAnEmptyBin()
    {
        var world = DeepState.Control(2339, RuleSet.FoodTallies, 167);
        var before = world.Observe().Camps!.Single(c => c.Site == Bin);
        world.Advance();
        var marked = world.Observe();
        var camp = marked.Camps!.Single(c => c.Site == Bin);
        Assert.Equal(new FoodTally(58, 168, 2, 192), camp.Commons!.FoodTally);
        Assert.Equal(before.Granary!.Stock, camp.Granary!.Stock);
        Assert.Equal(Act.MarkedFoodTally, marked.People[58].Goal.Code);
        for (int hour = 169; hour <= 174; hour++) world.Advance();
        var walker = world.Observe().People[Wren];
        Assert.Equal(camp.Commons.FoodTally, walker.Sites!.Single(s => s.Site == Bin).FoodTally);
        Assert.Equal(5, walker.At.Distance(Bin, true));
        for (int steps = 4; steps > 0; steps--)
        {
            world.Advance();
            var next = world.Observe().People[Wren];
            Assert.Equal(Act.SoughtGranary, next.Goal.Code);
            Assert.Equal(steps, next.At.Distance(Bin, true));
            Assert.Equal(walker.Base, next.Base);
        }
        world.Advance();
        var fed = world.Observe().People[Wren];
        Assert.Equal((Act.GranaryMeal, 0), (fed.Goal.Code, fed.Hunger));
        for (int hour = 180; hour <= 186; hour++) world.Advance();
        var late = world.Observe();
        var miss = Assert.Single(late.Events, e => e.PersonId == Lio && e.Code == Act.FoundEmptyBin);
        Assert.Equal((186, Bin), (miss.Tick, miss.CampSite));
        Assert.True(World.IsSettlementEvent(miss));
        Assert.Empty(late.Camps!.Single(c => c.Site == Bin).Granary!.Stock);
        Assert.Null(late.People[Lio].Sites!.Single(s => s.Site == Bin).FoodTally);
        Assert.True(late.People[Lio].Hunger >= World.Hungry);
        world.Advance();
        Assert.Equal(Act.SeekFood, world.Observe().People[Lio].Goal.Code);

        var earlier = DeepState.Control(2339, RuleSet.TownWork, 175).Observe();
        Assert.Equal(Act.SeekFood, earlier.People[Wren].Goal.Code);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.MarkedFoodTally);
    }

    [Theory]
    [InlineData("no report")]
    [InlineData("expires on arrival")]
    [InlineData("too tired")]
    [InlineData("too thirsty")]
    public void AFullGranaryDoesNotGuaranteeAWalk(string reason)
    {
        var state = DeepState.Control(2339, RuleSet.FoodTallies, 174).Observe();
        var walker = state.People[Wren];
        var sites = walker.Sites!;
        int index = Array.FindIndex(sites, s => s.Site == Bin);
        var sight = sites[index];
        switch (reason)
        {
            case "no report": sites[index] = sight with { FoodTally = null }; break;
            case "expires on arrival": sites[index] = sight with { FoodTally = sight.FoodTally! with { Until = 179 } }; break;
            case "too tired": state.People[Wren] = walker with { Fatigue = 22 }; break;
            case "too thirsty": state.People[Wren] = walker with { Thirst = 40 }; break;
            default: throw new ArgumentOutOfRangeException(nameof(reason));
        }
        var world = Resume(state);
        world.Advance();
        Assert.NotEqual(Act.SoughtGranary, world.Observe().People[Wren].Goal.Code);
    }

    [Fact]
    public void AHouseholdCanStayForTheNeighboringGranary()
    {
        const int yara = 53;
        var state = DeepState.Control(2339, RuleSet.FoodTallies, 139).Observe();
        var withNews = Resume(state);
        withNews.Advance();
        var stayed = withNews.Observe();
        Assert.Null(stayed.People[yara].Pressure);
        Assert.Contains(stayed.Events, e => e.Tick == 140 && e.PersonId == yara &&
            e.Code == Act.StayedForStores && e.CampSite == Bin);

        var sites = state.People[yara].Sites!;
        int index = Array.FindIndex(sites, s => s.Site == Bin);
        sites[index] = sites[index] with { FoodTally = null };
        var withoutNews = Resume(state);
        withoutNews.Advance();
        Assert.NotNull(withoutNews.Observe().People[yara].Pressure);
    }

    [Fact]
    public void ACheckpointCannotInventMoreFoodThanFitsInTheBin()
    {
        var saved = DeepState.Control(2339, RuleSet.FoodTallies, 174).Observe();
        var sites = saved.People[Wren].Sites!;
        int index = Array.FindIndex(sites, s => s.Site == Bin);
        var invalid = sites[index].FoodTally! with { Portions = World.GranaryCapacity + 1 };
        sites[index] = sites[index] with { FoodTally = invalid };
        Assert.Throws<InvalidDataException>(() => Resume(saved));
        Assert.Throws<InvalidDataException>(() => World.Restore(saved));
    }

    [Fact]
    public void TheWalkReplaysAcrossWorkerCountsAndRestore()
    {
        var serial = DeepState.Control(2339, RuleSet.FoodTallies, 174);
        var parallel = new World(2339, rules: RuleSet.FoodTallies) { DecisionWorkers = 4, CampSightingGroups = 4 };
        for (int i = 0; i < 174; i++) parallel.Advance();
        Assert.Equal(serial.ReadJournal().Events, parallel.ReadJournal().Events);
        var restored = World.Restore(serial.Observe());
        DeepState.SameAhead(serial, parallel, 13);
        for (int i = 0; i < 13; i++) restored.Advance();
        DeepState.Same(serial, restored);
        Assert.Equal(serial.ReadJournal().Events, restored.ReadJournal().Events);
    }
}
