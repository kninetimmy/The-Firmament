using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class GranaryTests
{
    private static readonly Cell SharedBin = new(29681, -3323);
    private static readonly Cell RackSite = new(15609, 4181);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Here(Snapshot state, Cell site) => state.Camps!.Single(c => c.Site == site);

    private static List<Camp> Camps(World world) =>
        (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static Person[] People(World world) =>
        (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void AFullShelfAndASparePoleLeadToOneBinForTwoCamps()
    {
        const int builder = 163, neighbor = 169;
        var world = new World(1432, rules: RuleSet.Granaries);
        var before = At(world, 121);
        var camp = Here(before, SharedBin);
        Assert.Equal(World.ReserveCapacity, camp.Reserve!.Length);
        var poles = camp.Woodpile!;
        var built = At(world, 122);
        var bin = Here(built, SharedBin).Granary!;
        Assert.Equal((builder, 122, poles[1]), (bin.BuilderId, bin.BuiltAt, bin.Pole));
        Assert.Empty(bin.Stock);
        Assert.Equal(poles[0], Assert.Single(Here(built, SharedBin).Woodpile!));
        Assert.Equal(Act.BuiltGranary, built.People[builder].Goal.Code);
        Assert.Equal(before.People[builder].Fatigue + 2, built.People[builder].Fatigue);

        var nextDoor = built.People[neighbor].At;
        Assert.Equal(1, SharedBin.Distance(nextDoor, true));
        var shelf = Here(built, nextDoor).Reserve!;
        var contributed = At(world, 123);
        Assert.Equal(shelf[..^1], Here(contributed, nextDoor).Reserve);
        Assert.Equal(shelf[^1], Assert.Single(Here(contributed, SharedBin).Granary!.Stock));
        Assert.Equal(nextDoor, contributed.People[neighbor].At);
        Assert.Equal(Act.StockedGranary, contributed.People[neighbor].Goal.Code);
        Assert.Equal(built.People[neighbor].Fatigue + 2, contributed.People[neighbor].Fatigue);
        var pooled = Here(At(world, 124), SharedBin).Granary!.Stock;
        Assert.Equal(new[] { neighbor, builder }, pooled.Select(s => s.GathererId));
        Assert.Empty(bin.Stock);
        Assert.Equal(Act.CampMeal, At(world, 125).People[neighbor].Goal.Code);

        var old = At(new World(1432, rules: RuleSet.LocalIdentities), 124);
        Assert.DoesNotContain(old.Events, e => e.Code == Act.BuiltGranary);
        Assert.DoesNotContain("Granary", JsonSerializer.Serialize(Here(old, SharedBin)));
    }

    [Fact]
    public void TheOnlyRoofPoleAndTheLastFoodAreNotSurplus()
    {
        var world = new World(1432, rules: RuleSet.Granaries);
        At(world, 121);
        var camps = Camps(world);
        int index = camps.FindIndex(c => c.Site == SharedBin);
        var pole = camps[index].Woodpile![0];
        camps[index] = camps[index] with { Woodpile = [pole] };
        var without = At(world, 122);
        Assert.Null(Here(without, SharedBin).Granary);
        Assert.Equal(pole, Assert.Single(Here(without, SharedBin).Woodpile!));

        var stocked = new World(1432, rules: RuleSet.Granaries);
        var built = At(stocked, 122);
        var nextDoor = built.People[169].At;
        camps = Camps(stocked);
        index = camps.FindIndex(c => c.Site == nextDoor);
        var last = camps[index].Reserve![^1];
        camps[index] = camps[index] with { Reserve = [last] };
        var after = At(stocked, 123);
        Assert.Contains(last, Here(after, nextDoor).Reserve!);
        Assert.DoesNotContain(last, Here(after, SharedBin).Granary!.Stock);
    }

    [Fact]
    public void AVisitorEatsTheOldestPortionAndTheNextOneExpiresOnTime()
    {
        const int visitor = 96;
        var world = new World(1432, rules: RuleSet.Granaries);
        var before = At(world, 133);
        var stock = Here(before, SharedBin).Granary!.Stock;
        Assert.NotEqual(SharedBin, before.People[visitor].Base?.Site);
        Assert.NotEqual(visitor, stock[0].GathererId);
        var meal = At(world, 134);
        Assert.Equal(Act.GranaryMeal, meal.People[visitor].Goal.Code);
        Assert.Equal(39, before.People[visitor].Hunger);
        Assert.Equal(0, meal.People[visitor].Hunger);
        Assert.Equal(before.People[visitor].At, meal.People[visitor].At);
        Assert.Equal(before.People[visitor].Fatigue + 1, meal.People[visitor].Fatigue);
        Assert.Equal(stock.Skip(1), Here(meal, SharedBin).Granary!.Stock);
        Assert.Equal(173, stock[1].Food.SpoilsAt);
        Assert.Contains(stock[1], Here(At(world, 172), SharedBin).Granary!.Stock);
        var lost = At(world, 173);
        Assert.DoesNotContain(stock[1], Here(lost, SharedBin).Granary!.Stock);
        Assert.Contains(lost.Events, e => e.Tick == 173 && e.Code == Act.LostGranaryFood &&
            e.CampSite == SharedBin && e.PersonId == stock[1].GathererId);
    }

    [Fact]
    public void AChildsThirdStillTakesAnotherHourToHandOver()
    {
        const int parent = 96, child = 212;
        var world = new World(1432, rules: RuleSet.Granaries);
        At(world, 133);
        var people = People(world);
        Assert.Equal(parent, people[child].ParentId);
        people[child] = people[child] with { Hunger = World.Hungry };
        var saved = At(world, 134);
        Assert.Equal(Act.CampShare, saved.People[parent].Goal.Code);
        Assert.True(saved.People[child].Hunger >= World.Hungry);
        var fed = At(world, 135);
        Assert.Equal(Act.Feed, fed.People[parent].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[child].Goal.Code);
        Assert.True(fed.People[child].Hunger < World.Hungry);
    }

    [Fact]
    public void HungerReachingEightyLeavesNoThirdToGiveAway()
    {
        const int parent = 96, child = 212;
        var world = new World(1432, rules: RuleSet.Granaries);
        var stock = Here(At(world, 133), SharedBin).Granary!.Stock;
        var people = People(world);
        people[parent] = people[parent] with { Hunger = 79 };
        people[child] = people[child] with { Hunger = World.Hungry };
        var meal = At(world, 134);
        Assert.Equal(Act.GranaryMeal, meal.People[parent].Goal.Code);
        Assert.Equal(20, meal.People[parent].Hunger);
        Assert.Equal(stock.Skip(1), Here(meal, SharedBin).Granary!.Stock);
        Assert.DoesNotContain(meal.Events, e => e.Tick == 134 && e.PersonId == parent && e.Code == Act.CampShare);
    }

    [Fact]
    public void AStormCanUseUpTheVisitorsLastSpareHour()
    {
        const int visitor = 96;
        var before = At(new World(1432, rules: RuleSet.Granaries), 133);
        var weather = before.Ecology!;
        int region = weather.Index(SharedBin);
        weather.Regions[region] = weather.Regions[region] with { Weather = WeatherKind.Storm };
        before.People[visitor] = before.People[visitor] with { Fatigue = 22 };
        var world = new World(1432, rules: RuleSet.Granaries);
        World.ReplayIndex.Resume(world, before);
        var after = At(world, 134);
        Assert.Equal(WeatherKind.Storm, after.People[visitor].LocalWeather);
        Assert.NotEqual(Act.GranaryMeal, after.People[visitor].Goal.Code);
        Assert.Equal(Here(before, SharedBin).Granary!.Stock, Here(after, SharedBin).Granary!.Stock);
    }

    [Fact]
    public void TheGrowerWhoSawSpoilagePicksTheRowBeforeAskingAtTheBin()
    {
        var world = new World(1432, rules: RuleSet.Granaries);
        At(world, 133);
        var camps = Camps(world);
        int index = camps.FindIndex(c => c.Site == SharedBin);
        var camp = camps[index];
        var row = camp.Field!;
        var people = People(world);
        var grower = people[row.GrowerId];
        Assert.Equal(SharedBin, grower.At);
        Assert.NotEmpty(camp.Granary!.Stock);
        // The same hungry visitor can use the granary. Give the grower a
        // ripe row, the storage lesson and no household reserve to mask it.
        camps[index] = camp with
        {
            Reserve = null,
            Field = row with { SownAt = 109, TendedAt = 122, RipeAt = 133, Portions = row.Yield }
        };
        people[grower.Id] = grower with
        {
            Hunger = World.Hungry - 1,
            Farming = new(1, null, false) { PickFirst = true, SawSpoilageAt = 108 }
        };
        var after = At(world, 134);
        Assert.Equal(Act.Harvested, after.People[grower.Id].Goal.Code);
        Assert.Equal(row.Yield - 1, Here(after, SharedBin).Field!.Portions);
        Assert.Equal(Act.GranaryMeal, after.People[96].Goal.Code);
        Assert.Equal(camp.Granary.Stock.Skip(1), Here(after, SharedBin).Granary!.Stock);
    }

    [Fact]
    public void TwoLoadsWearOutOneRackAndLeaveFoodForTheRoad()
    {
        const int worker = 122, pupil = 127;
        var world = new World(2201, rules: RuleSet.BulkPreservation);
        // A visitor eats Gwen's earlier dried portion as soon as she delivers
        // it. Only the four portions dried on this rack remain after two loads.
        var delivered = At(world, 125);
        Assert.Equal(Act.StockedGranary, delivered.People[pupil].Goal.Code);
        Assert.Equal(Act.GranaryMeal, delivered.People[168].Goal.Code);
        Assert.Empty(Here(delivered, RackSite).Granary!.Stock);
        var before = At(world, 129);
        var camp = Here(before, RackSite);
        var stock = camp.Granary!.Stock;
        Assert.Equal(2, stock.Count(s => s.Food.DriedAt == null));
        var first = At(world, 130);
        var used = Here(first, RackSite);
        Assert.Equal(camp.Rack! with { Batches = 1 }, used.Rack);
        Assert.Equal(Act.DriedBatch, first.People[worker].Goal.Code);
        Assert.Equal(before.People[worker].Fatigue + 2, first.People[worker].Fatigue);
        Assert.Equal(stock.Count, used.Granary!.Stock.Count);
        foreach (var portion in stock)
        {
            var food = portion.Food;
            var kept = food.DriedAt != null ? food : food with { DriedAt = 130 };
            Assert.Contains(portion with { Food = kept }, used.Granary.Stock);
            Assert.Equal(food.FreshFrom + 14 * 24, kept.SpoilsAt);
        }

        var second = At(world, 133);
        Assert.Null(Here(second, RackSite).Rack);
        Assert.Contains(second.Events, e => e.Tick == 133 && e.Code == Act.LostRack && e.CampSite == RackSite);
        Assert.Equal(Act.LearnedBatch, second.People[pupil].Goal.Code);
        Assert.Equal(new SkillLesson(worker, 133, 130), second.People[pupil].Drying!.Lesson);
        var loads = Here(second, RackSite).Granary!.Stock;
        Assert.Equal([127, 128, 129, 131], loads.Select(s => s.Food.PackedAt));
        Assert.Equal([130, 130, 133, 133], loads.Select(s => s.Food.DriedAt));
        var reopened = World.Restore(second);
        var provisions = Here(At(reopened, 218), RackSite).Granary!.Stock;
        Assert.Equal(8, provisions.Count);
        Assert.Equal(loads, provisions.Take(loads.Count));
        Assert.All(provisions, s => Assert.NotNull(s.Food.DriedAt));
        Assert.Equal(World.GranaryCapacity, Here(At(reopened, 271), RackSite).Granary!.Stock.Count);
    }

    [Fact]
    public void AFullGranaryCannotTakeAnotherContribution()
    {
        var world = new World(1432, rules: RuleSet.BulkPreservation);
        var full = Here(At(world, 314), SharedBin).Granary!.Stock;
        Assert.Equal(World.GranaryCapacity, full.Count);
        Assert.All(full, s => Assert.NotNull(s.Food.DriedAt));
        var later = At(world, 336);
        Assert.Equal(full, Here(later, SharedBin).Granary!.Stock);
        Assert.DoesNotContain(later.Events, e => e.CampSite == SharedBin &&
            e.Code == Act.StockedGranary && e.Tick is > 314 and <= 336);
    }

    [Fact]
    public void WithoutTheRackOrTheNewPracticeTheFruitStaysFreshOnlyForTwoDays()
    {
        var world = new World(2201, rules: RuleSet.BulkPreservation);
        var before = At(world, 129);
        var camps = Camps(world);
        int index = camps.FindIndex(c => c.Site == RackSite);
        camps[index] = camps[index] with { Rack = null };
        var portion = Here(before, RackSite).Granary!.Stock[0];
        Assert.Equal(175, portion.Food.SpoilsAt);
        var older = new World(2201, rules: RuleSet.Granaries);
        foreach (var after in new[] { At(world, 130), At(older, 130) })
        {
            Assert.DoesNotContain(after.Events, e => e.Code == Act.DriedBatch);
            Assert.Contains(portion, Here(after, RackSite).Granary!.Stock);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LosingCoverSpoilsEvenDriedFoodAndRuinAlsoDestroysTheBin(bool ruin)
    {
        var world = new World(2201, rules: RuleSet.BulkPreservation);
        At(world, 271);
        var camps = Camps(world);
        int index = camps.FindIndex(c => c.Site == RackSite);
        var camp = camps[index];
        var bed = camp.Shelter!;
        Assert.Equal(World.GranaryCapacity, camp.Granary!.Stock.Count);
        camps[index] = ruin ? camp with { LastUsed = 272 - camp.DecayHours }
            : camp with { Shelter = bed with { Parts = bed.Parts[..^1] } };
        var after = At(world, 272);
        var lost = after.Events.Where(e => e.Tick == 272 && e.CampSite == RackSite).ToArray();
        Assert.Equal(camp.Granary!.Stock.Count, lost.Count(e => e.Code == Act.LostGranaryFood));
        Assert.Equal(ruin, lost.Any(e => e.Code == Act.LostGranary));
        if (ruin) Assert.Null(Here(after, RackSite).Granary);
        else Assert.Empty(Here(after, RackSite).Granary!.Stock);
    }
}
