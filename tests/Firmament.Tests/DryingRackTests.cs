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
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(shortOfWood)!;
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
