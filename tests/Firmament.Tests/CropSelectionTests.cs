using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class CropSelectionTests
{
    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void SeedActionsAreSettlementRecordsButNotLegacyHistory()
    {
        Act[] actions = [Act.KeptSeed, Act.Replanted, Act.LostSeed];
        Assert.Equal(Enumerable.Range(326, 3), actions.Select(a => (int)a));
        var old = new World().Observe();
        foreach (var action in actions)
        {
            var e = new Incident(0, 0, action, "Kept seed.");
            Assert.True(World.IsSettlementEvent(e));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, e] }));
        }
        var altered = old.Events[0] with { TwinSeed = new(0, 0, 0, 0) };
        Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [altered, .. old.Events.Skip(1)] }));
    }

    [Fact]
    public void TaviGivesUpOnePortionAndYaraReplantsItOnceWithoutSpendingAnotherMeal()
    {
        var site = new Cell(-30918, -5704);
        Camp Here(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var previous = new World(2339, rules: RuleSet.Irrigation);
        var world = new World(2339, rules: RuleSet.CropSelection);
        var before = At(world, 335);
        Assert.Equal(282, before.People[49].Farming!.LastSuccessfulSowing);
        Assert.Equal(2, Here(before).Field!.Portions);
        var control = Here(At(previous, 336));
        Assert.Equal(282, control.Field!.SownAt);
        Assert.Equal(2, control.Field.Portions);
        Assert.DoesNotContain("TwinSeed", JsonSerializer.Serialize(control));

        var kept = At(world, 336);
        var lot = new SeedLot(49, 6, 282, 336);
        Assert.Equal(lot, Here(kept).TwinSeed);
        Assert.Equal(1, Here(kept).Field!.Portions);
        Assert.Equal(Act.KeptSeed, kept.People[49].Goal.Code);
        Assert.Equal(before.People[49].Fatigue + 2, kept.People[49].Fatigue);
        Assert.Equal(before.People[49].Hunger + 1, kept.People[49].Hunger);
        var restored = World.Restore(kept);
        var shelf = Assert.IsType<CampPortion[]>(Here(At(world, 353)).Reserve);
        var sown = At(world, 354);
        Assert.Null(Here(sown).TwinSeed);
        Assert.Equal(shelf, Here(sown).Reserve);
        Assert.Null(sown.People[53].Farming);
        Assert.Equal(Act.Replanted, sown.People[53].Goal.Code);
        var row = Here(sown).Field!;
        Assert.Equal((53, 6, 354, 378, 3), (row.GrowerId, row.SeedPatchId, row.SownAt, row.RipeAt, row.Yield));
        Assert.Equal(lot, row.TwinSeed);
        var duplicate = sown.Camps!.Select(c => c.Site == site ? c with { TwinSeed = lot } : c).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(sown with { Camps = duplicate }));
        Assert.Equal(0, Here(At(world, 377)).Field!.Portions);
        Assert.Equal(3, Here(At(world, 378)).Field!.Portions);

        var meal = At(world, 382);
        Assert.Equal(2, Here(meal).Field!.Portions);
        Assert.Equal(Act.Harvested, meal.People[49].Goal.Code);
        Assert.Equal(Act.CampMeal, At(previous, 360).People[49].Goal.Code);
        Assert.Equal(Act.AtCamp, At(previous, 382).People[49].Goal.Code);
        var trail = ValleyClock.CampEvents(meal, site, meal.Tick).Where(e => e.TwinSeed == lot);
        Assert.Equal([Act.KeptSeed, Act.Replanted, Act.TendedCrop, Act.Harvested], trail.Select(e => e.Code));
        Assert.Equal(JsonSerializer.Serialize(meal), JsonSerializer.Serialize(At(restored, 382)));
        Assert.Equal(lot, Here(World.Revisit(meal, 336, TestContext.Current.CancellationToken)).TwinSeed);
    }

    [Fact]
    public void RepeatedSelectionKeepsTheTraitWithoutStackingItAndFrostCanEndTheLine()
    {
        var world = new World(1430, rules: RuleSet.CropSelection);
        var site = new Cell(30806, 4555);
        Camp Here(int hour) => At(world, hour).Camps!.Single(c => c.Site == site);
        var parent = Here(288);
        Assert.Equal(3, parent.Field!.Yield);
        Assert.Equal(new SeedLot(50, 89, 217, 288), parent.TwinSeed);
        var offspring = Here(313).Field!;
        Assert.Equal(parent.TwinSeed, offspring.TwinSeed);
        Assert.Equal(300, offspring.Diversion!.Tick);
        Assert.Equal(4, offspring.Portions);
        var meal = At(world, 327);
        Assert.Equal(Act.Harvested, meal.People[50].Goal.Code);
        Assert.Contains("kept at hour 288", meal.People[50].Goal.Reason);
        var saved = Here(328);
        Assert.Equal(2, saved.Field!.Portions);
        Assert.Equal(parent.TwinSeed, saved.Field.TwinSeed);
        Assert.Equal(new SeedLot(50, 89, 289, 328), saved.TwinSeed);

        // The grower now spaces plants better, but nobody finishes the canal.
        var third = Here(385);
        Assert.Null(third.TwinSeed);
        Assert.Equal(saved.TwinSeed, third.Field!.TwinSeed);
        Assert.Null(third.Field.Diversion);
        Assert.Equal(4, third.Field.Portions);
        var last = Here(409).TwinSeed;
        Assert.Equal(new SeedLot(50, 89, 361, 409), last);
        Assert.Equal(4, Here(443).Field!.Yield);
        var ripe = Here(457).Field!;
        Assert.Equal(444, ripe.Diversion!.Tick);
        Assert.Equal(5, ripe.Portions);
        Assert.Equal(3, Here(503).Field!.Portions);
        var winter = At(world, 504);
        var frozen = winter.Camps!.Single(c => c.Site == site);
        Assert.Null(frozen.Field);
        var failure = Assert.Single(ValleyClock.CampEvents(winter, site, 504),
            e => e.Tick == 504 && e.Code == Act.CropFailed);
        Assert.Equal(last, failure.TwinSeed);
        Assert.Equal(ripe.Diversion, failure.Diversion);
        Assert.Contains("frost", failure.Detail);
        Assert.Equal(failure, frozen.LastSeedLoss);
        Assert.DoesNotContain(winter.Events, e => e.Code == Act.LostSeed && e.TwinSeed == last);
    }

    [Fact]
    public void FrostAlsoDestroysUnplantedSeedWithoutReturningTheMeal()
    {
        var world = new World(2325, rules: RuleSet.CropSelection);
        var site = new Cell(-2002, 7779);
        Camp Here(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var last = At(world, 503);
        var lot = new SeedLot(198, 40, 433, 476);
        Assert.Equal(lot, Here(last).TwinSeed);
        Assert.Equal(1, Here(last).Field!.Portions);
        var winter = At(world, 504);
        Assert.Null(Here(winter).TwinSeed);
        Assert.Null(Here(winter).Field);
        Assert.Equal(last.Camps!.Single(c => c.Site == site).Reserve, Here(winter).Reserve);
        var loss = Assert.Single(ValleyClock.CampEvents(winter, site, 504), e => e.Code == Act.LostSeed);
        Assert.Equal((504, lot), (loss.Tick, loss.TwinSeed));
        Assert.Contains("frost", loss.Detail);
        var spring = At(world, 700);
        Assert.Equal(loss, Here(spring).LastSeedLoss);
        Assert.DoesNotContain(spring.Events, e => e.Code == Act.Replanted && e.TwinSeed == lot);
    }
}
