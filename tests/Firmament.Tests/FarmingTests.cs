using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FarmingTests
{
    private static Snapshot At(World world, int hour)
    {
        while (world.ReadJournal().Tick < hour) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void CoraSowsHerOwnSparePortionTendsAndLearnsFromTwoHarvests()
    {
        var world = new World(1423, rules: RuleSet.Farming);
        var site = new Cell(8, -2);
        Camp CampAt(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        Person CoraAt(Snapshot view) => view.People.Single(p => p.Name == "Cora");

        var before = At(world, 196);
        var reserve = Assert.IsType<CampPortion[]>(CampAt(before).Reserve);
        Assert.Equal(2, reserve.Length);
        var seed = reserve[0];
        Assert.Equal(CoraAt(before).Id, seed.GathererId);
        Assert.Null(CampAt(before).Field);

        var sowing = At(world, 197);
        var field = Assert.IsType<FieldPlot>(CampAt(sowing).Field);
        Assert.Equal(seed.Food.PatchId, field.SeedPatchId);
        Assert.Equal(CoraAt(sowing).Id, field.GrowerId);
        Assert.Equal(197, field.SownAt);
        Assert.Equal(0, field.Portions);
        Assert.Equal(reserve[1], Assert.Single(CampAt(sowing).Reserve!));
        Assert.Equal(CoraAt(before).At, CoraAt(sowing).At);
        Assert.Equal(CoraAt(before).Fatigue + 2, CoraAt(sowing).Fatigue);
        Assert.Equal(Act.Sowed, CoraAt(sowing).Goal.Code);

        var beforeTending = At(world, 205);
        var tended = At(world, 206);
        Assert.Equal(Act.TendedCrop, CoraAt(tended).Goal.Code);
        Assert.Equal(CoraAt(beforeTending).Fatigue + 2, CoraAt(tended).Fatigue);
        Assert.Equal(206, CampAt(tended).Field!.TendedAt);
        Assert.Null(field.TendedAt);
        Assert.Equal(0, CampAt(At(world, field.RipeAt - 1)).Field!.Portions);
        Assert.Equal(2, CampAt(At(world, field.RipeAt)).Field!.Portions);

        var hungry = At(world, 261);
        var harvest = At(world, 262);
        var cora = CoraAt(harvest);
        Assert.Equal(1, CampAt(harvest).Field!.Portions);
        Assert.Equal(Act.Harvested, cora.Goal.Code);
        Assert.Equal(39, CoraAt(hungry).Hunger);
        Assert.Equal(0, cora.Hunger);
        Assert.Equal(new FarmingExperience(1, 197, false), cora.Farming);

        var second = At(world, 382);
        Assert.Equal(new FarmingExperience(2, 339, false), CoraAt(second).Farming);
        Assert.Contains(second.Events, e => e is { Code: Act.LearnedFarming, Tick: 382 } &&
            e.CampSite == site && e.PersonId == cora.Id);
        var wider = At(world, 416);
        Assert.Equal(3, CampAt(wider).Field!.Yield);
        Assert.Equal(Act.Sowed, CoraAt(wider).Goal.Code);

        var replay = World.Revisit(wider, second.Tick, TestContext.Current.CancellationToken);
        Assert.Equal(CampAt(second).Field, CampAt(replay).Field);
        Assert.Equal(CoraAt(second).Farming, CoraAt(replay).Farming);
    }

    [Fact]
    public void FrostDestroysMarasRowAndSheKeepsHerSpareFoodNextAutumn()
    {
        var world = new World(1421, rules: RuleSet.Farming);
        var site = new Cell(13, -8);
        Camp CampAt(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        Person MaraAt(Snapshot view) => view.People.Single(p => p.Name == "Mara");

        var autumn = At(world, 503);
        Assert.Equal(433, CampAt(autumn).Field!.SownAt);
        Assert.Equal(2, CampAt(autumn).Field!.Portions);
        Assert.Null(MaraAt(autumn).Farming);

        var winter = At(world, 504);
        Assert.Null(CampAt(winter).Field);
        var mara = MaraAt(winter);
        Assert.Equal(site, mara.At);
        Assert.Equal(new FarmingExperience(0, null, true), mara.Farming);
        var loss = Assert.Single(winter.Events, e => e is { Code: Act.CropFailed, Tick: 504 } && e.PersonId == mara.Id);
        Assert.Equal(site, loss.CampSite);
        Assert.Contains("frost", loss.Detail);

        // She still tries in spring. The lesson is about autumn, not a ban on farming.
        var nextSpring = At(world, 697);
        Assert.Equal(697, CampAt(nextSpring).Field!.SownAt);
        Assert.Equal(Act.Sowed, MaraAt(nextSpring).Goal.Code);

        var spare = At(world, 1056);
        var stored = Assert.IsType<CampPortion[]>(CampAt(spare).Reserve);
        Assert.Equal(2, stored.Length);
        Assert.Contains(stored, p => p.GathererId == mara.Id);
        Assert.Equal(site, MaraAt(spare).At);
        Assert.Equal(Act.StockedCamp, MaraAt(spare).Goal.Code);
        var decision = At(world, 1057);
        Assert.Equal("Autumn", decision.Season);
        Assert.Equal(Act.AtCamp, MaraAt(decision).Goal.Code);
        Assert.Null(CampAt(decision).Field);
        Assert.Equal(stored, CampAt(decision).Reserve);
    }

    [Fact]
    public void OnlyAWitnessedLossChangesTheNextChoiceBetweenFieldAndShelf()
    {
        var world = new World(1421, rules: RuleSet.HarvestFirst);
        var site = new Cell(13, -8);
        Camp Bed(Snapshot state) => state.Camps!.Single(c => c.Site == site);
        var before = At(world, 169);
        var mara = before.People.Single(p => p.Name == "Mara");
        Assert.Equal(site, mara.At);
        Assert.Null(mara.Farming);
        Assert.Equal(2, Bed(before).Field!.Portions);
        var failed = At(world, 170);
        Assert.True(failed.People[mara.Id].Farming!.PickFirst);
        Assert.Null(Bed(failed).Field);
        Assert.Contains(failed.Events, e => e.Tick == 170 && e.Code == Act.LearnedFarming && e.PersonId == mara.Id);

        var away = At(world, 248).People.Single(p => p.Name == "Dara");
        var other = At(world, 249);
        var loss = Assert.Single(other.Events, e => e.Tick == 249 && e.Code == Act.CropFailed && e.PersonId == away.Id);
        Assert.NotEqual(loss.CampSite, away.At);
        Assert.False(other.People[away.Id].Farming?.PickFirst ?? false);

        var meal = At(world, 254);
        var control = At(new World(1421, rules: RuleSet.Weather), 254);
        Assert.Equal(Act.CampMeal, control.People[mara.Id].Goal.Code);
        Assert.Equal(2, Bed(control).Field!.Portions);
        Assert.Null(Bed(control).Reserve);
        Assert.Equal(Act.Harvested, meal.People[mara.Id].Goal.Code);
        Assert.Equal(1, Bed(meal).Field!.Portions);
        Assert.Equal(241, Assert.Single(Bed(meal).Reserve!).Food.PackedAt);
        Assert.Equal(control.People[mara.Id].Hunger, meal.People[mara.Id].Hunger);
    }

    [Fact]
    public void HarvestAndChildShareUseOnePortionAndTwoHours()
    {
        var world = new World(1427, rules: RuleSet.HarvestFirst);
        var site = new Cell(23, 21);
        var before = At(world, 1099);
        int dina = before.People.Single(p => p.Name == "Dina").Id;
        int kit = before.People.Single(p => p.Name == "Kit").Id;
        Assert.Equal(2, before.Camps!.Single(c => c.Site == site).Field!.Portions);
        var picked = At(world, 1100);
        Assert.Equal(Act.SavedShare, picked.People[dina].Goal.Code);
        Assert.Single(picked.Events, e => e.Tick == 1100 && e.PersonId == dina && e.Code == Act.Harvested);
        var fed = At(world, 1101);
        Assert.Equal(Act.Feed, fed.People[dina].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[kit].Goal.Code);
        Assert.Equal(13, fed.People[kit].Hunger);
        Assert.Equal(1, fed.Camps!.Single(c => c.Site == site).Field!.Portions);
    }

    [Fact]
    public void AnUntendedRowDiesBeforeItGivesFood()
    {
        var world = new World(1421, rules: RuleSet.Farming);
        var site = new Cell(8, -2);
        var row = At(world, 479).Camps!.Single(c => c.Site == site).Field!;
        Assert.Equal(462, row.SownAt);
        Assert.Null(row.TendedAt);
        Assert.Equal(0, row.Portions);
        var loss = At(world, 480);
        Assert.Null(loss.Camps!.Single(c => c.Site == site).Field);
        var failure = Assert.Single(loss.Events, e => e is { Tick: 480, Code: Act.CropFailed } && e.CampSite == site);
        Assert.Contains("without tending", failure.Detail);
    }

    [Theory]
    [InlineData(RuleSet.Blackberries, true)]
    [InlineData(RuleSet.Farming, false)]
    public void OlderRulesAndFiniteWorldsDoNotGrowCrops(RuleSet rules, bool regrowth)
    {
        var view = At(new World(1423, regrowth, rules), 416);
        Assert.All(view.Camps!, camp => Assert.Null(camp.Field));
        Assert.All(view.People, p => Assert.Null(p.Farming));
        Assert.DoesNotContain(view.Events, e => e.Code is
            Act.Sowed or Act.TendedCrop or Act.Harvested or Act.CropFailed or Act.LearnedFarming);
    }
}
