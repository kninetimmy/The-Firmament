using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class CopperTests
{
    private const int Quin = 76, Cora = 92, Dina = 118;
    private static readonly Cell Site = new(15086, -7618);
    private static readonly Cell Stone = new(15086, -7619);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Workshop(Snapshot state) => state.Camps!.Single(c => c.Site == Site);
    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void ThePottersWageStillPrecedesTheFirstFind()
    {
        var prior = At(new World(2326, rules: RuleSet.VacantPlots), 437);
        var now = At(new World(2326, rules: RuleSet.Copper), 437);
        Assert.Equal(prior.Events, now.Events);
        Assert.Null(prior.Excavations);
        Assert.Empty(now.Excavations!);
        var pot = now.Camps!.Single(c => c.Site == new Cell(15088, -7628)).Pot!;
        Assert.Equal((49, 428, 42, 345), (pot.MakerId, pot.ShapedAt, pot.Job!.Wage.GathererId, pot.Job.Wage.Food.PackedAt));
        Assert.Equal(436, pot.FiredAt);
        Assert.DoesNotContain("Excavations", JsonSerializer.Serialize(prior));
        Assert.Throws<InvalidDataException>(() => World.Restore(prior with { Excavations = [] }));
    }

    [Fact]
    public void OnlyFiringRevealsTheGradeAndBothBatchesCostTheSame()
    {
        var rich = new World(2326, rules: RuleSet.Copper);
        var ready = At(rich, 961);
        var lean = World.Restore(ready);
        // Same visible rock, same two loads. Change only the metal underneath it.
        foreach (var world in new[] { rich, lean })
            Field<Dictionary<Cell, (int, bool)>>(world, "workings")[Stone] = (0, world == rich);
        var sight = At(rich, 962);
        Assert.Equal(new RockSight(Stone, 962), sight.People[Quin].Streak);
        Assert.Equal(Act.ExaminedRock, sight.People[Quin].Goal.Code);
        var there = At(rich, 969);
        Assert.Equal(Stone, there.People[Quin].At);
        Assert.Null(there.People[Quin].Rock);
        var dug = At(rich, 970);
        var load = new RockLoad(Quin, sight.People[Quin].Streak!, 970, Site);
        Assert.Equal(load, dug.People[Quin].Rock);
        var home = At(rich, 971);
        Assert.Equal(Site, home.People[Quin].At);
        Assert.Equal(Act.HaulingRock, home.People[Quin].Goal.Code);
        Assert.True(Workshop(home).Ore.IsDefaultOrEmpty);
        var delivery = At(rich, 972);
        Assert.Null(delivery.People[Quin].Rock);
        Assert.Equal(load with { DeliveredAt = 972 }, Assert.Single(Workshop(delivery).Ore));
        Assert.Equal(JsonSerializer.Serialize(delivery), JsonSerializer.Serialize(At(lean, 972)));
        var before = Workshop(delivery);
        var success = At(rich, 973);
        var failure = At(lean, 973);
        var bead = Workshop(success).LastSmelt!;
        Assert.True(bead.Bead);
        Assert.Equal((Cora, 973, 150), (bead.MakerId, bead.Tick, bead.PracticeAt));
        Assert.Equal(bead with { Bead = false }, Workshop(failure).LastSmelt);
        Assert.Equal(1, Workshop(success).Beads);
        Assert.Equal(0, Workshop(failure).Beads);
        Assert.Null(failure.People[Cora].Smelting);
        Assert.Equal(Act.FailedSmelt, failure.People[Cora].Goal.Code);
        Assert.Equal(Act.SmeltedCopper, success.People[Cora].Goal.Code);
        Assert.Equal(success.People[Cora].Fatigue, failure.People[Cora].Fatigue);
        foreach (var state in new[] { success, failure })
        {
            var camp = Workshop(state);
            Assert.True(camp.Ore.IsDefaultOrEmpty);
            Assert.Equal(before.Woodpile![0], Assert.Single(camp.Woodpile!));
            Assert.Equal(before.Woodpile[1], camp.LastSmelt!.Fuel);
            var entry = Assert.Single(ValleyClock.CampEvents(state, Site, state.Tick), e => e.Smelt != null);
            Assert.Equal(camp.LastSmelt, entry.Smelt);
            Assert.Equal(new Felling(new(15079, -7614), 944, Quin), entry.Smelt!.Cut);
            Assert.Contains(state.Events, e => e.Tick == 944 && e.PersonId == Quin && e.Code == Act.Fell && e.Tree == entry.Tree);
            Assert.Equal(957, entry.Smelt.Fuel.StoredAt);
        }
    }

    [Fact]
    public void OnlyOneOfTwoDiggersGetsTheLastLoad()
    {
        var world = new World(2326, rules: RuleSet.Copper);
        At(world, 969);
        var people = Field<Person[]>(world, "people");
        // Give a second unencumbered adult the same approach to the outcrop.
        const int rae = 107;
        people[rae] = people[Quin] with { Id = rae, Name = people[rae].Name };
        Field<Dictionary<Cell, (int, bool)>>(world, "workings")[Stone] = (1, true);
        var result = At(world, 970);
        Assert.NotNull(result.People[Quin].Rock);
        Assert.Null(result.People[rae].Rock);
        Assert.Equal(Act.SpentOutcrop, result.People[rae].Goal.Code);
        Assert.Equal(970, result.People[rae].Streak!.SpentAt);
        Assert.Null(result.People[Quin].Streak!.SpentAt);
        Assert.Equal(2, result.Excavations!.Single(x => x.Site == Stone).Taken);
    }

    [Fact]
    public void ALessonCostsBothResidentsAnHourAndThePupilUsesAnotherLoad()
    {
        var world = new World(2326, rules: RuleSet.Copper);
        var lesson = At(world, 1085);
        var record = new SmeltingLesson(Cora, 973, 1085);
        Assert.Equal(record, lesson.People[Dina].Smelting!.Lesson);
        Assert.Null(lesson.People[Dina].LastPotFiredAt);
        Assert.Null(lesson.People[Dina].Smelting!.FirstBeadAt);
        Assert.Equal(Act.LearnedSmelting, lesson.People[Dina].Goal.Code);
        Assert.Equal(Act.TaughtSmelting, lesson.People[Cora].Goal.Code);
        Assert.Equal(1085, lesson.People[Cora].Goal.Since);
        Assert.Equal(1085, lesson.People[Dina].Goal.Since);
        var waiting = Workshop(lesson);
        Assert.Single(waiting.Woodpile!);
        Assert.Equal(975, Assert.Single(waiting.Ore).DugAt);
        var next = At(world, 1254);
        var batch = Workshop(next).LastSmelt!;
        Assert.Equal(record, batch.Lesson);
        Assert.Equal(Dina, batch.MakerId);
        Assert.Equal(1254, next.People[Dina].Smelting!.FirstBeadAt);
        Assert.Equal(2, Workshop(next).Beads);
        Assert.Equal(977, batch.Load.DeliveredAt);
        Assert.Equal(1253, batch.Fuel.StoredAt);
        Assert.Equal(1241, batch.Cut!.Tick);
        Assert.Single(next.Events, e => e.Tick == 1254 && e.Smelt != null && e.PersonId == Dina);
        Assert.Equal(Act.SpentOutcrop, At(world, 1262).People[Quin].Goal.Code);
        var later = At(world, 1344);
        var failed = Assert.Single(later.Events, e => e.Code == Act.FailedSmelt);
        Assert.Equal((42, 1172, 1338, 1343, 1274), (failed.PersonId, failed.Smelt!.Load.Sight.SeenAt,
            failed.Smelt.Load.DugAt, failed.Smelt.Load.DeliveredAt, failed.Smelt.Cut!.Tick));
        Assert.Equal(1344, failed.Tick);
        Assert.False(failed.Smelt.Bead);
    }

    [Fact]
    public void ReopenMidHaulAndAfterTeachingMatchesUninterruptedHistory()
    {
        var directory = Directory.CreateTempSubdirectory("firmament-copper-");
        string path = Path.Combine(directory.FullName, "valley.sqlite3");
        try
        {
            var control = new World(2326, rules: RuleSet.Copper);
            using (var create = new WorldStore(path, create: true))
                create.Initialize(control.Observe(), ClockMode.Running, legacy: false, weekly: true);
            foreach (int hour in new[] { 971, 1085, 1344 })
            {
                using var archive = new IncidentArchive();
                using var store = new WorldStore(path, create: false) { Archive = archive };
                var (world, mode) = store.Load();
                Assert.Equal(ClockMode.Running, mode);
                Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(world.Observe()));
                var clock = new ValleyClock(world, store, mode);
                while (clock.Published.Tick < hour)
                {
                    clock.Advance();
                    Assert.Null(clock.Failure);
                }
                var expected = At(control, hour);
                Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(clock.Published));
                if (hour == 971) Assert.NotNull(clock.Published.People[Quin].Rock);
                if (hour == 1085) Assert.NotNull(clock.Published.People[Dina].Smelting!.Lesson);
            }
            using var final = new WorldStore(path, create: false);
            var (restored, _) = final.Load();
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(restored.Observe()));
            var earlier = World.Revisit(restored.Observe(), 1254, TestContext.Current.CancellationToken);
            Assert.Equal(Dina, Workshop(earlier).LastSmelt!.MakerId);
            Assert.Equal(2, earlier.Excavations!.Single(e => e.Site == Stone).Taken);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheRoofReserveAndAMealDueBothKeepTheRockWaiting()
    {
        var world = new World(2326, rules: RuleSet.Copper);
        var ready = At(world, 972);
        var pending = Assert.Single(Workshop(ready).Ore);
        var hungry = World.Restore(ready);
        var people = Field<Person[]>(hungry, "people");
        people[Quin] = people[Quin] with { Hunger = World.Hungry - 1 };

        var camps = Field<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == Site);
        var reserve = camps[index].Woodpile![0];
        camps[index] = camps[index] with { Woodpile = [reserve] };
        var noSpare = Workshop(At(world, 973));
        Assert.Equal(reserve, Assert.Single(noSpare.Woodpile!));
        Assert.Equal(pending, Assert.Single(noSpare.Ore));
        Assert.Null(noSpare.LastSmelt);
        var meal = Workshop(At(hungry, 973));
        Assert.Equal(Workshop(ready).Woodpile, meal.Woodpile);
        Assert.Equal(pending, Assert.Single(meal.Ore));
        Assert.Null(meal.LastSmelt);
    }

    [Fact]
    public void ARepairDueTomorrowHasPriorityOverTodaysBatch()
    {
        var world = new World(2326, rules: RuleSet.Copper);
        var before = At(world, 1342);
        var camp = Workshop(before);
        var people = Field<Person[]>(world, "people");
        // As in the matched pit timing, stage one additional delivery.
        people[Quin] = people[Quin] with { Rock = camp.LastSmelt!.Load with { DugAt = 1341, DeliveredAt = null } };
        var result = At(world, 1344);
        var repaired = Workshop(result);
        Assert.Equal(1344, repaired.Shelter!.Parts[^1].Tick);
        Assert.Equal(camp.Woodpile![1], Assert.Single(repaired.Woodpile!));
        Assert.Equal(1343, Assert.Single(repaired.Ore).DeliveredAt);
        Assert.Equal(camp.LastSmelt, repaired.LastSmelt);
        Assert.Contains(result.Events, e => e.Code == Act.Renewed && e.Tick == 1344 && e.CampSite == Site);
    }

    [Fact]
    public void LeavingTheSpareForThePotterChangesTheFiringHour()
    {
        var world = new World(2326, rules: RuleSet.Copper);
        var ready = At(world, 972);
        var withoutRock = World.Restore(ready);
        var camps = Field<List<Camp>>(withoutRock, "camps");
        int index = camps.FindIndex(c => c.Site == Site);
        camps[index] = camps[index] with { Ore = default };
        var waiting = Workshop(At(world, 976));
        var fired = Workshop(At(withoutRock, 976));
        Assert.Equal(961, waiting.Pot!.ShapedAt);
        Assert.Null(waiting.Pot.FiredAt);
        Assert.Equal(976, fired.Pot!.FiredAt);
        Assert.Equal(waiting.LastSmelt!.Fuel, fired.Pot.Fuel);
    }
}
