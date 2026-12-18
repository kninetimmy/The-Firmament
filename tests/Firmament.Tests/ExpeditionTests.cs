using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ExpeditionTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void RaeResumesFromHerMarkMovesOnlyAfterEatingAndBuildsFromHerNewBase()
    {
        var world = new World(1430, rules: RuleSet.Expeditions);
        var before = Advance(world, 1117);
        int id = before.People.Single(p => p.Name == "Rae").Id;
        var old = before.People[id].Base!;
        var packed = Advance(world, 1);
        var trip = Assert.IsType<TimberExpedition>(packed.People[id].Expedition);
        var food = Assert.IsType<Provision>(trip.Food);
        Assert.Equal(old.Site, trip.From);
        Assert.Equal(before.Patches[food.PatchId].Portions - 1, packed.Patches[food.PatchId].Portions);
        Assert.True(packed.Patches[food.PatchId].Portions > 0);

        var stop = Advance(world, 8);
        var rae = stop.People[id];
        Assert.Equal("Timber stop", rae.Goal.Action);
        Assert.Equal(old, rae.Base);
        Assert.Contains(stop.Camps!, c => c.Site == rae.At && c.LastUsed == stop.Tick);
        var mark = Assert.IsType<Cell>(rae.Expedition!.ResumeAt);
        Assert.NotEqual(mark, rae.At);
        Assert.Contains(mark, rae.Trail!);
        var resumed = World.Restore(stop);
        Assert.Equal(mark, Advance(resumed, 6).People[id].At);
        Assert.Null(Advance(resumed, 1).People[id].Expedition!.ResumeAt);

        var meal = Advance(resumed, 28);
        Assert.Equal("Ate on the timber trail", meal.People[id].Goal.Action);
        Assert.Equal(old, meal.People[id].Base);
        var eaten = Assert.Single(meal.Events, e => e.PersonId == id && e.Kind == "Ate trail food" &&
            e.Tick >= trip.Since);
        Assert.Equal(food.PatchId, eaten.PatchId);
        Assert.True(eaten.Tick < food.SpoilsAt);

        var adopted = Advance(resumed, 1);
        var home = Assert.IsType<CampBase>(adopted.People[id].Base);
        Assert.Equal(new Cell(17, 25), home.Site);
        Assert.Equal(adopted.Tick, home.Since);
        Assert.Null(adopted.People[id].Expedition);
        Assert.True(adopted.Patches[home.PatchId].Portions > 0);
        Assert.Contains(adopted.Events, e => e.PersonId == id && e.Tick == home.Since &&
            e.Kind == "Left camp" && e.CampSite == old.Site);
        var next = Advance(resumed, 6);
        Assert.Equal(home.Site, next.People[id].Expedition!.From);
        var roofed = Advance(resumed, 32);
        Assert.Equal(home, roofed.People[id].Base);
        Assert.True(roofed.Camps!.Single(c => c.Site == home.Site).Shelter!.Covered);
        Assert.Equal(2, roofed.Events.Count(e => e.PersonId == id && e.Tick > home.Since && e.Kind == "Delivered timber"));
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 74)), JsonSerializer.Serialize(roofed));
    }

    [Fact]
    public void EnaRunsOutOfFoodWithoutClaimingTheTemporaryBed()
    {
        var world = new World(1425, rules: RuleSet.Expeditions);
        var stop = Advance(world, 506);
        var ena = stop.People.Single(p => p.Name == "Ena");
        Assert.Equal("Timber stop", ena.Goal.Action);
        Assert.NotEqual(ena.At, ena.Base!.Site);
        Assert.Null(ena.Expedition!.Food);
        var ended = Advance(world, 27).People[ena.Id];
        Assert.Equal("Ended timber search", ended.Goal.Action);
        Assert.True(ended.Hunger >= World.Hungry);
        Assert.Null(ended.Expedition);
        Assert.Null(ended.TimberFrom);
        Assert.Equal(ena.Base, ended.Base);
        Assert.Equal("Ate", Advance(world, 2).People[ena.Id].Goal.Action);
    }

    [Fact]
    public void CoraTurnsBackForHerUnattendedCampAndSleepsOneHourBeforeItWouldDecay()
    {
        var world = new World(1421, rules: RuleSet.TimberReturn);
        var before = Advance(world, 1643);
        var cora = before.People.Single(p => p.Name == "Cora");
        var trip = Assert.IsType<TimberExpedition>(cora.Expedition);
        var bed = before.Camps!.Single(c => c.Site == trip.From);
        Assert.Equal(1626, trip.Since);
        Assert.Equal(trip.Since, bed.LastUsed);
        Assert.Equal(bed.DecayHours, trip.CampDecayHours);
        int expiry = bed.LastUsed + bed.DecayHours;

        var old = Advance(new World(1421, rules: RuleSet.Traditions), expiry);
        Assert.Equal(before.Events, old.Events.TakeWhile(e => e.Tick <= before.Tick));
        Assert.True(old.Camps!.Single(c => c.Site == bed.Site).IsRuin(expiry));

        var turn = Advance(world, 1);
        Assert.Null(turn.People[cora.Id].Expedition);
        var reason = Assert.Single(turn.Events, e => e.PersonId == cora.Id && e.Code == Act.EndedSearch && e.Tick == turn.Tick);
        Assert.Equal(bed.Site, reason.CampSite);
        Assert.Contains("18 hours ago", reason.Detail);
        Assert.Contains("15 steps back", reason.Detail);
        var after = Advance(world, expiry - turn.Tick);
        Assert.Contains(after.Events, e => e.PersonId == cora.Id && e.Code == Act.SleepUnderRoof &&
            e.Tick == expiry - 1 && e.CampSite == bed.Site);
        Assert.False(after.Camps!.Single(c => c.Site == bed.Site).IsRuin(expiry));
        Assert.Equal(cora.Base, after.People[cora.Id].Base);
    }

    [Fact]
    public void OnlyTheBuilderWhoSawAnEmptyCampAtDepartureBudgetsForDecay()
    {
        var world = new World(1430, rules: RuleSet.TimberReturn);
        var before = Advance(world, 490);
        var tavi = before.People.Single(p => p.Name == "Tavi");
        var wren = before.People.Single(p => p.Name == "Wren");
        Assert.Equal(tavi.At, wren.At);
        var shared = Advance(world, 1);
        var first = Assert.IsType<TimberExpedition>(shared.People[tavi.Id].Expedition);
        Assert.Contains(shared.Events, e => e.Tick == shared.Tick && e.PersonId == tavi.Id && e.Code == Act.StockRun);
        Assert.Null(first.CampDecayHours);

        var alone = Advance(world, 18);
        var second = Assert.IsType<TimberExpedition>(alone.People[wren.Id].Expedition);
        Assert.Equal(first.From, second.From);
        Assert.Equal(48, second.CampDecayHours);
        Assert.Null(alone.People[tavi.Id].Expedition!.CampDecayHours);
    }

    [Fact]
    public void ACheckpointCannotMoveTheTrailMarkOrEraseThePackedMeal()
    {
        var stop = Advance(new World(1430, rules: RuleSet.Expeditions), 370);
        var quin = stop.People.Single(p => p.Name == "Quin");
        var trip = Assert.IsType<TimberExpedition>(quin.Expedition);
        Assert.NotEqual(quin.At, trip.ResumeAt);
        Assert.NotNull(trip.Food);
        foreach (var altered in new[] { trip with { ResumeAt = quin.At }, trip with { Food = null } })
        {
            var people = stop.People.ToArray();
            people[quin.Id] = quin with { Expedition = altered };
            Assert.Throws<InvalidDataException>(() => World.Restore(stop with { People = people }));
        }
    }
}
