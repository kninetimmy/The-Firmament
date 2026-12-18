using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class AspirationTests
{
    private static void Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
    }

    private static Person Find(Snapshot state, string name) => state.People.Single(p => p.Name == name);

    [Fact]
    public void SeededAimsChangeWorkAndTravelWithoutChangingFoodDetours()
    {
        var old = new World(1429, rules: RuleSet.Waterways);
        var world = new World(1429, rules: RuleSet.Aspirations);
        var start = world.Observe();
        var other = new World(1430, rules: RuleSet.Aspirations).Observe();
        Assert.Equal(4, start.People.Select(p => p.Pursuit!.Aim).Distinct().Count());
        Assert.NotEqual(start.People.Select(p => p.Pursuit), other.People.Select(p => p.Pursuit));
        Assert.All(start.People, p => Assert.Equal(new Pursuit(p.Pursuit!.Aim, 0), p.Pursuit));
        Assert.Equal("\"Build\"", JsonSerializer.Serialize(Find(start, "Zev").Pursuit!.Aim));

        Advance(old, 42);
        Advance(world, 41);
        var before = world.Observe();
        world.Advance();
        var early = world.Observe();
        var zev = Find(early, "Zev");
        Assert.Equal(Act.AtCover, Find(old.Observe(), "Zev").Goal.Code);
        Assert.Equal(Act.GatheredWood, zev.Goal.Code);
        Assert.True(early.Shelters![zev.Id].Gathered);
        Assert.Equal(before.Shelters![zev.Id].Branches - 1, early.Shelters[zev.Id].Branches);
        Assert.Equal(before.People[zev.Id].Fatigue + 2, zev.Fatigue);

        Advance(old, 27);
        Advance(world, 27);
        var control = old.Observe();
        Assert.All(control.People, p => Assert.Null(p.Pursuit));
        Assert.Null(Find(control, "Bram").Trip);
        var bram = Find(world.Observe(), "Bram");
        Assert.Equal(0, bram.Detour);
        Assert.Equal(Ambition.Explore, bram.Pursuit!.Aim);
        Assert.Null(bram.Directions);
        Assert.Equal(Act.Departed, bram.Goal.Code);
        Assert.Equal(49, bram.Trip!.Food.StoredAt);
        Assert.Null(bram.Provision);
    }

    [Fact]
    public void CoraSpendsAnHourWithEnaThenPracticesBeforeTeachingFinn()
    {
        var world = new World(1429, rules: RuleSet.Aspirations);
        Advance(world, 95);
        var before = world.Observe();
        var ena = Find(before, "Ena");
        var cora = Find(before, "Cora");
        Assert.Equal(Ambition.Teach, cora.Pursuit!.Aim);
        Assert.Null(cora.Pursuit.Building);
        Assert.True(ena.At.Distance(cora.At) <= 1);

        world.Advance();
        var after = world.Observe();
        Assert.Equal(Act.TaughtSkill, after.People[ena.Id].Goal.Code);
        Assert.Equal(Act.LearnedSkill, after.People[cora.Id].Goal.Code);
        foreach (var p in new[] { ena, cora })
        {
            Assert.Equal(p.At, after.People[p.Id].At);
            Assert.Equal(p.Hunger + 1, after.People[p.Id].Hunger);
            Assert.Equal(p.Fatigue + 1, after.People[p.Id].Fatigue);
        }
        var lesson = new SkillLesson(ena.Id, 96, 60);
        Assert.Equal(60, ena.Pursuit!.Building!.PracticedAt);
        Assert.Equal(new Skill(0, null, lesson), after.People[cora.Id].Pursuit!.Building);

        var resumed = World.Restore(after);
        Advance(resumed, 5);
        var practiced = resumed.Observe();
        Assert.Equal(Act.SetPost, practiced.People[cora.Id].Goal.Code);
        Assert.Equal(new Skill(1, 101, lesson), practiced.People[cora.Id].Pursuit!.Building);
        Assert.Contains(practiced.Events, e => e.PersonId == cora.Id && e.Tick == 100 && e.Code == Act.TriedSkill);
        Assert.DoesNotContain(practiced.Events, e => e.PersonId == cora.Id && e.Code == Act.TaughtSkill);

        Advance(resumed, 11);
        var taught = resumed.Observe();
        var finn = Find(taught, "Finn");
        Assert.NotEqual(cora.Id, finn.ParentId);
        Assert.Equal(Ambition.Explore, finn.Pursuit!.Aim);
        Assert.Equal(new SkillLesson(cora.Id, 112, 101), finn.Pursuit.Building!.Lesson);
        Assert.Equal(Act.TaughtSkill, taught.People[cora.Id].Goal.Code);
        Advance(world, 16);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(taught));
        after.People[cora.Id] = after.People[cora.Id] with { Pursuit = cora.Pursuit };
        Assert.Throws<InvalidDataException>(() => World.Restore(after));
    }

    [Fact]
    public void AProviderUsesTheActualStoredMealBeforeSummerSpoilage()
    {
        var world = new World(1433, rules: RuleSet.Aspirations);
        Advance(world, 258);
        var before = Find(world.Observe(), "Gwen");
        Assert.Equal(Ambition.Provide, before.Pursuit!.Aim);
        Assert.Equal(1, before.Pursuit.Provisioning!.Practice);
        Assert.Null(before.Pursuit.Provisioning.Lesson);
        Assert.Equal(261, before.Provision!.SpoilsAt);
        Assert.True(before.Hunger + 1 < World.Hungry);

        world.Advance();
        var after = Find(world.Observe(), "Gwen");
        Assert.Equal(Act.AteStored, after.Goal.Code);
        Assert.Equal(before.Provision.PatchId, after.Goal.PatchId);
        Assert.Null(after.Provision);
        Assert.Equal(0, after.Hunger);
        Assert.Equal(2, after.Pursuit!.Provisioning!.Practice);
    }

    [Fact]
    public void AnExperiencedTeacherCanChangeAimButAReportStillNeedsChecking()
    {
        var world = new World(1429, rules: RuleSet.Aspirations);
        Advance(world, 229);
        Assert.Equal(Ambition.Explore, Find(world.Observe(), "Pia").Pursuit!.Aim);
        world.Advance();
        var changed = world.Observe();
        var pia = Find(changed, "Pia");
        Assert.Equal(Ambition.Teach, pia.Pursuit!.Aim);
        Assert.Equal(230, pia.Pursuit.Since);
        Assert.Equal(230, pia.Pursuit.Teaching!.PracticedAt);
        Assert.Contains(changed.Events, e => e.PersonId == pia.Id && e.Tick == 230 && e.Code == Act.RevisedAim);

        world.Advance();
        var nell = Find(world.Observe(), "Nell");
        var report = Assert.IsType<RouteLesson>(nell.Directions);
        Assert.Equal(pia.Id, report.TeacherId);
        Assert.Null(report.CheckedAt);
        Assert.Null(nell.Pursuit!.Navigation);
        Assert.Equal(changed.People[nell.Id].Trail, nell.Trail);
        Assert.DoesNotContain(nell.Memory, m => m.PatchId == report.PatchId);

        Advance(world, 201);
        var checkedRoute = Find(world.Observe(), "Nell");
        Assert.Equal(432, checkedRoute.Directions!.CheckedAt);
        Assert.Equal(432, checkedRoute.Pursuit!.Navigation!.PracticedAt);
        Assert.Equal(report.Course, checkedRoute.Trip!.Course);
        Assert.Contains(checkedRoute.Memory, m => m.PatchId == report.PatchId && m.Tick == 432);
        Assert.Null(report.CheckedAt);
    }

    [Fact]
    public void AChildsOwnQuestionCanSurviveAChangeOfAmbition()
    {
        var world = new World(1414, rules: RuleSet.Aspirations);
        Advance(world, 8616);
        var child = Find(world.Observe(), "Iris");
        Assert.Null(child.Pursuit!.Curiosity);
        Assert.Equal(Ambition.Explore, child.Pursuit.Aim);
        world.Advance();
        var sighting = world.Observe();
        var curious = sighting.People[child.Id];
        var question = new BankInterest(new(12, 4), 8617);
        Assert.Equal(question, curious.Pursuit!.Curiosity);
        Assert.Equal(1, curious.At.Distance(question.Water));
        Assert.Single(sighting.Events, e => e.Code == Act.WonderedAboutRiver && e.PersonId == child.Id);

        Advance(world, 13316 - 8617);
        var journey = world.Observe();
        var adult = journey.People[child.Id];
        Assert.Equal(0, adult.Detour);
        Assert.Equal(Ambition.Provide, adult.Pursuit!.Aim);
        Assert.Equal(question, adult.Pursuit.Curiosity);
        Assert.Null(adult.Pursuit.Navigation);
        Assert.Null(adult.Directions);
        Assert.Equal(Act.Departed, adult.Goal.Code);
        Assert.False(adult.Trip!.Guided);
        Assert.Equal(13299, adult.Trip.Food.StoredAt);
        Assert.Contains(journey.Events, e => e.Tick == 13316 && e.Code == Act.TriedSkill &&
            e.PersonId == adult.Id && e.Detail.Contains("hour 8617"));
    }

    [Fact]
    public void AChildhoodLessonCanLeadToAnIndependentJourneyWithoutDirections()
    {
        var world = new World(1421, rules: RuleSet.Aspirations);
        Advance(world, 548);
        var newborn = Find(world.Observe(), "Fen");
        Assert.Equal(548, newborn.BornAt);
        Assert.Equal(new Pursuit(newborn.Pursuit!.Aim, 548), newborn.Pursuit);

        Advance(world, 3239 - 548);
        var child = Find(world.Observe(), "Fen");
        var lesson = Assert.IsType<SkillLesson>(child.Pursuit!.Navigation!.Lesson);
        Assert.Equal(3239, lesson.Tick);
        Assert.Equal(165, lesson.PracticedAt);
        Assert.Null(child.Trip);
        Assert.Null(child.Directions);

        Advance(world, 12862 - 3239);
        var adult = Find(world.Observe(), "Fen");
        Assert.Equal(0, adult.Detour);
        Assert.Equal(Ambition.Provide, adult.Pursuit!.Aim);
        Assert.Equal(new Skill(0, null, lesson), adult.Pursuit.Navigation);
        Assert.Null(adult.Trip);
        Assert.Null(adult.Directions);
        Assert.Equal(12850, adult.Provision!.StoredAt);
        world.Advance();
        var explorer = Find(world.Observe(), "Fen");
        Assert.Equal(Act.Departed, explorer.Goal.Code);
        Assert.False(explorer.Trip!.Guided);
        Assert.Equal(adult.Provision, explorer.Trip.Food);
        Assert.Null(explorer.Provision);
    }
}
