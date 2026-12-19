using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class LivelihoodTests
{
    private const int Oren = 134, Bram = 181;

    private static void Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
    }

    [Fact]
    public void OrenLearnsAtTheShelfThenWorksWhileBramIsAway()
    {
        var world = new World(1551, rules: RuleSet.Livelihoods);
        Advance(world, 316);
        var lesson = world.Observe();
        var learned = new SkillLesson(Bram, 316, 246);
        Assert.Equal(new Skill(0, null, learned), lesson.People[Oren].Drying);
        var taught = Assert.Single(lesson.Events, e => e.Tick == 316 && e.PersonId == Oren && e.Code == Act.LearnedDrying);
        Assert.Equal(Oren, taught.DryingJob!.ApprenticeId);
        Assert.Equal(Bram, taught.DryingJob.WorkerId);
        Assert.Equal(3, lesson.People[Bram].Drying!.Practice);
        Assert.Equal(Oren, lesson.People[Bram].Wage!.GathererId);
        Assert.Contains(lesson.Events, e => e.PersonId == Bram && e.Code == Act.PreservedStock &&
            e.Tick == 316 && e.DryingJob == taught.DryingJob);

        Advance(world, 29);
        var before = world.Observe();
        var site = before.People[Oren].At;
        var shelf = before.Camps!.Single(c => c.Site == site).Reserve!;
        world.Advance();
        var paid = world.Observe();
        var worker = paid.People[Oren];
        Assert.NotEqual(site, paid.People[Bram].At);
        Assert.Equal(new Skill(1, 346, learned), worker.Drying);
        var work = Assert.Single(paid.Events, e => e.Tick == 346 && e.PersonId == Oren && e.Code == Act.PreservedStock);
        var job = work.DryingJob!;
        Assert.Equal(learned, job.Lesson);
        Assert.Equal(Bram, job.Wage.GathererId);
        Assert.Equal(shelf[0], worker.Wage);
        Assert.Equal(job.Wage, worker.Wage);
        Assert.Contains(job.Stock with { Food = job.Stock.Food with { DriedAt = null } }, shelf);
        Assert.Equal(346, job.Stock.Food.DriedAt);
        Assert.Equal(671, job.Stock.Food.SpoilsAt);
        var remaining = paid.Camps!.Single(c => c.Site == site).Reserve!;
        Assert.Contains(job.Stock, remaining);
        Assert.DoesNotContain(job.Wage, remaining);

        var resumed = World.Restore(paid);
        Advance(world, 2);
        Advance(resumed, 2);
        var fed = resumed.Observe();
        Assert.Equal(world.ReadJournal().Events, fed.Events);
        Assert.Null(fed.People[Oren].Wage);
        Assert.Contains(fed.Events, e => e.PersonId == Oren && e.Tick == 347 && e.Code == Act.CampShare);
        Assert.Contains(fed.Events, e => e.PersonId == Oren && e.Tick == 348 && e.Code == Act.Feed);
        Assert.Contains(fed.Events, e => e.Tick == 348 && e.Code == Act.Fed && fed.People[e.PersonId].ParentId == Oren);
    }

    [Fact]
    public void ARealLessonLetsEsmeEarnAMealBeforeSheHasProvisioningExperience()
    {
        var world = new World(1422, rules: RuleSet.Livelihoods);
        Advance(world, 418);
        var state = world.Observe();
        var esme = state.People[179];
        Assert.Equal(0, esme.Pursuit!.Provisioning!.Practice);
        Assert.Equal(new Skill(1, 418, new(159, 358, 318)), esme.Drying);
        var job = Assert.Single(state.Events, e => e.Tick == 418 && e.PersonId == esme.Id &&
            e.Code == Act.PreservedStock).DryingJob!;
        Assert.Equal(150, job.Stock.GathererId);
        Assert.Equal(405, job.Stock.Food.PackedAt);
        Assert.Equal(150, job.Wage.GathererId);
        Assert.Equal(397, job.Wage.Food.PackedAt);
        world.Advance();
        var paid = world.Observe().People[esme.Id];
        Assert.Equal(Act.CampMeal, paid.Goal.Code);
        Assert.Equal(0, paid.Hunger);
    }

    [Fact]
    public void AShortfallSendsBramPikeBackToCompetingForFruit()
    {
        const int pike = 61;
        var world = new World(1551, rules: RuleSet.Livelihoods);
        Advance(world, 161);
        var events = world.ReadJournal().Events.Where(e => e.PersonId == pike).ToArray();
        Assert.Contains(events, e => e.Tick == 116 && e.Code == Act.PreservedStock);
        Assert.Contains(events, e => e.Tick == 157 && e.Code == Act.NoDryingWork);
        Assert.Contains(events, e => e.Tick == 157 && e.Code == Act.MissedOut);
        Assert.Contains(events, e => e.Tick == 160 && e.Code == Act.SavedShare);
        Assert.Contains(events, e => e.Tick == 161 && e.Code == Act.Feed);
    }

    [Fact]
    public void WithoutRegrowthTheSameHouseholdLosesItsFoodBeforeTheLesson()
    {
        var world = new World(1551, regrowth: false, RuleSet.Livelihoods);
        Advance(world, 316);
        var state = world.Observe();
        foreach (int id in new[] { Bram, Oren })
        {
            Assert.Equal(Act.Starved, state.People[id].Goal.Code);
            Assert.Null(state.People[id].Drying);
        }
        Assert.Contains(state.Events, e => e.Tick == 34 && e.Code == Act.Leave && e.PersonId == Bram);
    }

    [Fact]
    public void ReplayRejectsAReassignedWageAndOlderRulesDoNotIssueOne()
    {
        var world = new World(1551, rules: RuleSet.Livelihoods);
        Advance(world, 38);
        var state = world.Observe();
        var events = state.Events.ToArray();
        int index = Array.FindIndex(events, e => e.Code == Act.PreservedStock);
        var work = events[index];
        var job = work.DryingJob!;
        events[index] = work with { DryingJob = job with { Wage = job.Wage with { GathererId = job.WorkerId } } };
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Events = events }));

        var earlier = new World(1551, rules: RuleSet.CaregiverTrade);
        Advance(earlier, 38);
        Assert.DoesNotContain(earlier.ReadJournal().Events, e => e.DryingJob != null);
    }
}
