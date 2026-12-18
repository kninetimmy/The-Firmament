using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FamilyTests
{
    private static World Run(int hour)
    {
        var world = new World(1430, rules: RuleSet.Families);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void AChildAppearsOnlyAtBirthWithNoBorrowedKnowledge()
    {
        var before = Run(365).Observe();
        var world = World.Restore(before);
        world.Advance();
        var birth = world.Observe();
        var kit = birth.People.Last();
        var bela = birth.People.Single(p => p.Name == "Bela");
        Assert.Equal(before.People.Length, kit.Id);
        Assert.Equal("Kit", kit.Name);
        Assert.Equal(366, kit.BornAt);
        Assert.Equal(bela.Id, kit.ParentId);
        Assert.Equal(bela.At, kit.At);
        Assert.True(birth.Shelters![bela.Id].Covered);
        Assert.DoesNotContain(before.People, p => p.Home == kit.Home);
        Assert.Empty(kit.Memory);
        Assert.Null(kit.Lesson);
        Assert.Null(kit.Trail);
        Assert.Null(kit.Base);
        Assert.Null(kit.WedgeAt);
        Assert.Single(birth.Events, e => e.PersonId == kit.Id && e.Kind == "Born");
        var past = World.Revisit(birth, 365, TestContext.Current.CancellationToken);
        Assert.Equal(before.People.Length, past.People.Length);
        Assert.Equal(before.Events, past.Events);
        Assert.Equal(birth.People.Length, World.Restore(birth).Observe().People.Length);
        birth.People[kit.Id] = kit with { ParentId = 0 };
        Assert.Throws<InvalidDataException>(() => World.Restore(birth));
    }

    [Fact]
    public void AReservedThirdCostsBelaFoodAndTheNextHourEvenAcrossAReopening()
    {
        var world = Run(450);
        var saved = world.Observe();
        var bela = saved.People.Single(p => p.Name == "Bela");
        var kit = saved.People.Single(p => p.Name == "Kit");
        Assert.Equal("Saved a share", bela.Goal.Action);
        Assert.Equal(10, bela.Hunger);
        Assert.Equal(28, kit.Hunger);
        var grove = Assert.IsType<int>(bela.Goal.PatchId);
        Assert.Equal(0, saved.Patches[grove].Portions);
        var resumed = World.Restore(saved);
        resumed.Advance();
        world.Advance();
        var next = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(next));
        Assert.Equal("Feeding a child", next.People[bela.Id].Goal.Action);
        Assert.Equal(bela.At, next.People[bela.Id].At);
        Assert.Equal(11, next.People[bela.Id].Hunger);
        Assert.Equal(8, next.People[kit.Id].Hunger);
        Assert.Equal(0, next.Patches[grove].Portions);
        var missing = next.Events.Where(e => e.Tick != 451 || e.Kind != "Feeding a child");
        Assert.Throws<InvalidDataException>(() => World.Restore(next with { Events = [.. missing] }));
    }

    [Fact]
    public void KitLearnsAtCampIfBelaHasAnHourToSpare()
    {
        var prior = Run(3053).Observe();
        var kit = prior.People.Single(p => p.Name == "Kit");
        var bela = prior.People[kit.ParentId!.Value];
        Assert.Null(kit.Lesson);
        Assert.Equal(bela.Base?.Site, kit.At);
        Assert.True(prior.Events.Count(e => e.PersonId == kit.Id && e.Kind == "Received food") > 40);
        var world = World.Restore(prior);
        world.Advance();
        var lesson = world.Observe();
        Assert.Equal(new ShelterLesson(3054, bela.Id) { Practiced = true }, lesson.People[kit.Id].Lesson);
        Assert.Equal("Taught shelter", lesson.People[bela.Id].Goal.Action);
        Assert.Equal(lesson.Events, World.Restore(lesson).Observe().Events);

        prior.People[bela.Id] = bela with { Thirst = 46 };
        var missed = World.Restore(prior);
        missed.Advance();
        var away = missed.Observe();
        Assert.Equal("Seeking water", away.People[bela.Id].Goal.Action);
        Assert.Equal(away.People[bela.Id].At, away.People[kit.Id].At);
        Assert.Null(away.People[kit.Id].Lesson);
    }

    [Fact]
    public void ADeadCaregiverCannotProvideAnotherMeal()
    {
        var state = Run(900).Observe();
        var iris = state.People.Single(p => p.Name == "Iris");
        var parent = state.People[iris.ParentId!.Value];
        Assert.Equal("Died", parent.Goal.Action);
        Assert.Contains(state.Events, e => e.PersonId == iris.Id && e.Kind == "Without care");
        Assert.DoesNotContain(state.Events, e => e.PersonId == iris.Id &&
            e.Tick >= parent.Goal.Since && e.Kind == "Received food");
        Assert.Equal("Died", iris.Goal.Action);
        Assert.Contains("hunger", iris.Goal.Reason);
    }

    [Fact]
    public void AtTwelveKitCanForageAndUseTheMethodOnAnotherPlot()
    {
        var state = Run(8495).Observe();
        var kit = state.People.Single(p => p.Name == "Kit");
        var independent = kit.BornAt + state.CareHours;
        var history = state.Events.Where(e => e.PersonId == kit.Id).ToArray();
        Assert.DoesNotContain(history, e => e.Kind == "Received food" && e.Tick >= independent);
        Assert.Contains(history, e => e.Kind == "Ate" && e.Tick >= independent);
        Assert.Equal(kit.Id, state.Shelters![kit.Id].Parts.Single(p => p.Kind == PartKind.Roof).BuilderId);
        Assert.Equal(kit.ParentId, kit.Lesson?.TeacherId);
        Assert.Equal(state.Events, World.Restore(state).Observe().Events);
    }
}
