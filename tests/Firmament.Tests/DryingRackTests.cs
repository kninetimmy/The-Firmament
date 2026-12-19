using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class DryingRackTests
{
    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static List<Camp> Camps(World world) =>
        (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void BelaCarriesTheMethodToAnotherCampAndTeachesAna()
    {
        const int bela = 56, bram = 91, ana = 90;
        var world = new World(2201, rules: RuleSet.DryingRacks);
        var before = At(world, 762);
        var lesson = new RackLesson(bram, 274);
        Assert.Equal(new RackMaking(Lesson: lesson), before.People[bela].RackMaking);
        var original = Assert.Single(before.Events, e => e.Code == Act.LearnedRack && e.PersonId == bela);
        var site = before.People[bela].At;
        Assert.NotEqual(site, original.CampSite);
        var stock = before.Camps!.Single(c => c.Site == site).Woodpile!;
        Assert.Equal(2, stock.Length);

        var made = At(world, 763);
        var camp = made.Camps!.Single(c => c.Site == site);
        Assert.Equal(stock[0], Assert.Single(camp.Woodpile!));
        Assert.Equal(new DryingRack(bela, 763, stock[1]), camp.Rack);
        Assert.Equal(new RackMaking(BuiltAt: 763, Lesson: lesson), made.People[bela].RackMaking);
        Assert.Equal(new RackLesson(bela, 763), made.People[ana].RackMaking!.Lesson);
        Assert.Equal(Act.BuiltRack, made.People[bela].Goal.Code);
        Assert.Equal(Act.LearnedRack, made.People[ana].Goal.Code);
        Assert.Equal(site, made.People[ana].At);

        var earlier = World.Revisit(made, 274, TestContext.Current.CancellationToken);
        Assert.Equal(bram, earlier.Camps!.Single(c => c.Site == original.CampSite).Rack!.MakerId);
        Assert.Null(earlier.People[bela].RackMaking!.BuiltAt);

        // Replay the same decision with only the roof reserve left.
        var shortOfWood = World.Restore(before);
        var camps = Camps(shortOfWood);
        int index = camps.FindIndex(c => c.Site == site);
        camps[index] = camps[index] with { Woodpile = [stock[0]] };
        var missed = At(shortOfWood, 763);
        Assert.Equal(stock[0], Assert.Single(missed.Camps![index].Woodpile!));
        Assert.Null(missed.Camps[index].Rack);
        Assert.Null(missed.People[ana].RackMaking);
        Assert.Null(missed.People[bela].RackMaking!.BuiltAt);
    }

    [Fact]
    public void ADoubleLoadKeepsBothHarvestDatesAndPaysJustOneWage()
    {
        const int bela = 56;
        var world = new World(2201, rules: RuleSet.DryingRacks);
        var prior = At(world, 941);
        var site = prior.People[bela].At;
        var camp = prior.Camps!.Single(c => c.Site == site);
        Assert.Equal(0, camp.Rack!.Batches);
        var shelf = camp.Reserve!;
        var after = At(world, 942);
        var work = Assert.Single(after.Events, e => e.PersonId == bela && e.Tick == 942 && e.Code == Act.PreservedStock);
        var job = work.DryingJob!;
        Assert.Equal(shelf[0], job.Wage);
        Assert.Equal(job.Wage, after.People[bela].Wage);
        Assert.Equal(camp.Rack with { Batches = 1 }, job.Batch!.Rack);
        var remaining = after.Camps!.Single(c => c.Site == site);
        Assert.Equal(job.Batch.Rack, remaining.Rack);
        Assert.Equal(new[] { job.Stock, job.Batch.Extra }, remaining.Reserve);
        for (int i = 0; i < 2; i++)
        {
            var original = shelf[i + 1];
            var portion = remaining.Reserve![i];
            Assert.Equal(original with { Food = original.Food with { DriedAt = 942 } }, portion);
            Assert.Equal(original.Food.PackedAt + 14 * 24, portion.Food.SpoilsAt);
        }
        var fed = At(world, 943);
        Assert.Null(fed.People[bela].Wage);
        Assert.Equal(Act.CampMeal, fed.People[bela].Goal.Code);
        var events = after.Events.ToArray();
        int index = Array.IndexOf(events, work);
        events[index] = work with { DryingJob = job with { Batch = null } };
        Assert.Throws<InvalidDataException>(() => World.Restore(after with { Events = events }));
    }

    [Fact]
    public void AFailedAttemptCostsAPoleAndTheBracedRackSurvivesOnlyTwoDoubleLoads()
    {
        const int ari = 115;
        var world = new World(2175, rules: RuleSet.DryingRacks);
        var before = At(world, 390);
        var site = before.People[ari].At;
        Camp Here(int hour) => At(world, hour).Camps!.Single(c => c.Site == site);
        var poles = before.Camps!.Single(c => c.Site == site).Woodpile!;
        var split = At(world, 391);
        Assert.Equal(new RackMaking(SplitAt: 391), split.People[ari].RackMaking);
        Assert.Equal(poles[0], Assert.Single(Here(391).Woodpile!));
        Assert.Null(Here(391).Rack);
        var rack = Here(461).Rack!;
        Assert.Equal(ari, rack.MakerId);
        Assert.Equal(444, rack.Pole.StoredAt);
        Assert.NotEqual(poles[1], rack.Pole);
        Assert.Equal(rack with { Batches = 1 }, Here(534).Rack);
        Assert.Equal(rack with { Batches = 1 }, Here(1339).Rack);
        Assert.Null(Here(1341).Rack);
        var events = world.ReadJournal().Events.Where(e => e.CampSite == site).ToArray();
        Assert.Contains(events, e => e.Code == Act.SplitRackPole && e.Tree == poles[1].Tree);
        Assert.Contains(events, e => e.Tick == 534 && e.PersonId != ari && e.DryingJob?.Batch?.Rack.MakerId == ari);
        Assert.Contains(events, e => e.Tick == 1341 && e.DryingJob?.Batch?.Rack.Batches == 2);
        Assert.Contains(events, e => e.Tick == 1341 && e.Code == Act.LostRack);
    }

    [Fact]
    public void KiraStudiesTheBraceAloneAndTeachesLioAtAnotherCamp()
    {
        const int dara = 124, kira = 130, lio = 131;
        var world = new World(2190, rules: RuleSet.RackStudy);
        var before = At(world, 282);
        var student = before.People[kira];
        var site = student.At;
        Assert.Equal(student, Assert.Single(before.People, p => p.At == site));
        Assert.Null(student.RackMaking);
        var original = before.Camps!.Single(c => c.Site == site);
        Assert.Equal(dara, original.Rack!.MakerId);
        Assert.Equal(186, original.Rack.BuiltAt);

        var after = At(world, 283);
        var study = new RackStudy(dara, 186, 283);
        var learned = after.People[kira];
        Assert.Equal(Act.StudiedRack, learned.Goal.Code);
        Assert.Equal(student.Fatigue + 2, learned.Fatigue);
        Assert.Equal(new RackMaking { Study = study }, learned.RackMaking);
        var used = after.Camps!.Single(c => c.Site == site);
        Assert.Equal(original.Rack, used.Rack);
        Assert.Equal(original.Woodpile, used.Woodpile);
        Assert.Equal(original.Reserve, used.Reserve);
        var entry = Assert.Single(after.Events, e => e.PersonId == kira && e.Code == Act.StudiedRack);
        Assert.Equal(site, entry.CampSite);
        Assert.True(World.IsSettlementEvent(entry));

        var made = At(world, 687);
        var copy = made.Camps!.Single(c => c.Site == made.People[kira].At);
        Assert.NotEqual(site, copy.Site);
        Assert.Equal(kira, copy.Rack!.MakerId);
        Assert.Equal(new RackMaking(BuiltAt: 687) { Study = study }, made.People[kira].RackMaking);
        Assert.Equal(new RackLesson(kira, 687), made.People[lio].RackMaking!.Lesson);
        var job = Assert.Single(At(world, 963).Events, e => e.Tick == 963 &&
            e.CampSite == copy.Site && e.Code == Act.PreservedStock);
        Assert.NotEqual(kira, job.PersonId);
        Assert.Equal(copy.Rack with { Batches = 1 }, job.DryingJob!.Batch!.Rack);
    }

    [Fact]
    public void WithoutTheRackKiraMustWaitForADemonstration()
    {
        const int kira = 130;
        var before = At(new World(2190, rules: RuleSet.RackStudy), 282);
        var without = World.Restore(before);
        var camps = Camps(without);
        var site = before.People[kira].At;
        int index = camps.FindIndex(c => c.Site == site);
        Assert.NotNull(camps[index].Rack);
        camps[index] = camps[index] with { Rack = null };

        var earlier = At(new World(2190, rules: RuleSet.DryingRacks), 283);
        Assert.NotNull(earlier.Camps!.Single(c => c.Site == site).Rack);
        foreach (var state in new[] { earlier, At(without, 283) })
        {
            Assert.Null(state.People[kira].RackMaking);
            Assert.Equal(Act.StockedCamp, state.People[kira].Goal.Code);
        }
        Assert.Equal(new RackMaking(Lesson: new(124, 332)), At(without, 332).People[kira].RackMaking);
    }

    [Fact]
    public void ASecondRoadLessonStillCostsTheHourIvoCouldSpendStudying()
    {
        const int ivo = 153;
        var world = new World(2173, rules: RuleSet.RackStudy);
        var before = At(world, 77);
        var teacher = before.People[ivo];
        var site = teacher.At;
        Assert.NotNull(before.Camps!.Single(c => c.Site == site).Rack);

        // Give Ivo one route to explain to the two residents beside the rack.
        var people = (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        people[ivo] = teacher with { Road = new(ivo, 60, [site with { X = site.X - 1 }, site]) };
        var after = At(world, 79);
        foreach (int hour in new[] { 78, 79 })
        {
            Assert.Single(after.People, p => p.Road?.TeacherId == ivo && p.Road.LearnedAt == hour);
            Assert.Contains(after.Events, e => e.Tick == hour && e.PersonId == ivo && e.Code == Act.TaughtRoad);
        }
        Assert.Null(after.People[ivo].RackMaking);
    }

    [Fact]
    public void EarlierRulesLeaveTheSparePoleAlone()
    {
        var old = At(new World(1667, rules: RuleSet.TravelRations), 129);
        var current = At(new World(1667, rules: RuleSet.DryingRacks), 129);
        var attempt = Assert.Single(current.Events, e => e.Code == Act.SplitRackPole);
        Assert.Equal(129, attempt.Tick);
        Assert.Null(old.People[attempt.PersonId].RackMaking);
        Assert.Equal(2, old.Camps!.Single(c => c.Site == attempt.CampSite).Woodpile!.Length);
        Assert.Single(current.Camps!.Single(c => c.Site == attempt.CampSite).Woodpile!);
    }
}
