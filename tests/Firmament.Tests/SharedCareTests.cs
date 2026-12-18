using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SharedCareTests
{
    private static World Run(int hour, int seed = 1430)
    {
        var world = new World(seed, rules: RuleSet.SharedCare);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Theory]
    [InlineData(RuleSet.ExpeditionParties)]
    [InlineData(RuleSet.Boats)]
    public void EsmeFeedsFenAfterTakingThemInAndStopsSeekingFoodForThemAtTwelve(RuleSet rules)
    {
        var world = new World(1415, rules: rules);
        for (int i = 0; i < 222; i++) world.Advance();

        // Put a hungry orphan beside Esme, who has a pear stored under her roof.
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var people = (Person[])typeof(World).GetField("people", fields)!.GetValue(world)!;
        var fen = people.Single(p => p.Name == "Fen");
        var esme = people.Single(p => p.Name == "Esme");
        int parent = fen.ParentId!.Value;
        people[parent] = people[parent] with { At = esme.At, Goal = new(Act.Starved, "Died of hunger.", 222) };
        people[fen.Id] = fen with { At = esme.At, Hunger = 60 };

        world.Advance();
        var found = world.Observe();
        Assert.Equal(new Caregiver(esme.Id, 223), found.People[fen.Id].Caregiver);
        Assert.Equal(Act.TakeIn, found.People[esme.Id].Goal.Code);
        world.Advance();
        var reserved = world.Observe();
        Assert.Equal(Act.StoredShare, reserved.People[esme.Id].Goal.Code);
        Assert.Equal(60, reserved.People[fen.Id].Hunger);
        world.Advance();
        var fed = world.Observe();
        Assert.Equal(Act.Feed, fed.People[esme.Id].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[fen.Id].Goal.Code);
        Assert.Equal(41, fed.People[fen.Id].Hunger);

        // Keep Fen hungry and Esme full across the last hour of care.
        int independent = fen.BornAt!.Value + fed.CareHours!.Value;
        typeof(World).GetField("tick", fields)!.SetValue(world, independent - 2);
        world.Advance();
        Assert.Equal(Act.SeekFood, world.Observe().People[esme.Id].Goal.Code);
        world.Advance();
        var grown = world.Observe();
        Assert.Equal(Act.ReturningToCover, grown.People[esme.Id].Goal.Code);
        Assert.Equal(Act.Scouting, grown.People[fen.Id].Goal.Code);
    }

    [Fact]
    public void AFreeHourAtTheRiverLetsYaraTakeIrisIn()
    {
        var before = Run(747).Observe();
        var iris = before.People.Single(p => p.Name == "Iris");
        var zev = before.People[iris.ParentId!.Value];
        var yara = before.People.Single(p => p.Name == "Yara");
        Assert.Equal("Died", zev.Goal.Action);
        Assert.Equal("Without care", iris.Goal.Action);
        Assert.Equal(1, iris.At.Distance(yara.At));
        var world = World.Restore(before);
        world.Advance();
        var found = world.Observe();
        var child = found.People[iris.Id];
        Assert.Equal(zev.Id, child.ParentId);
        Assert.Equal(new Caregiver(yara.Id, 748), child.Caregiver);
        Assert.Equal(yara.At, child.At);
        Assert.Equal(yara.At, found.People[yara.Id].At);
        Assert.Equal("Took in child", found.People[yara.Id].Goal.Action);
        Assert.True(child.Hunger >= iris.Hunger);
        Assert.Null(child.Lesson);
        Assert.Null(World.Revisit(found, 747, TestContext.Current.CancellationToken).People[iris.Id].Caregiver);

        before.People[yara.Id] = yara with { Hunger = 79 };
        var missed = World.Restore(before);
        missed.Advance();
        var away = missed.Observe();
        Assert.Equal("Seeking Pear grove", away.People[yara.Id].Goal.Action);
        Assert.Null(away.People[iris.Id].Caregiver);
        for (int i = 748; i < 892; i++) missed.Advance();
        var alone = missed.Observe();
        Assert.DoesNotContain(alone.Events, e => e.PersonId == iris.Id && e.Tick >= 748 && e.Kind == "Received food");
        Assert.Equal("Died", alone.People[iris.Id].Goal.Action);
    }

    [Fact]
    public void YarasReservedPortionAndBothAccountsSurviveReopening()
    {
        var world = Run(753);
        var saved = world.Observe();
        var iris = saved.People.Single(p => p.Name == "Iris");
        var yara = saved.People[iris.Caregiver!.PersonId];
        Assert.Equal("Saved a share", yara.Goal.Action);
        var patch = Assert.IsType<int>(yara.Goal.PatchId);
        Assert.Equal(3, saved.Patches[patch].Portions);
        var resumed = World.Restore(saved);
        resumed.Advance();
        world.Advance();
        var meal = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(meal));
        Assert.Equal("Feeding a child", meal.People[yara.Id].Goal.Action);
        Assert.Equal(yara.At, meal.People[yara.Id].At);
        Assert.Equal(58, meal.People[iris.Id].Hunger);
        Assert.Contains(yara.Name, meal.People[iris.Id].Goal.Reason);
        Assert.Equal(3, meal.Patches[patch].Portions);

        var missing = meal.Events.Where(e => e.Kind != "New caregiver");
        Assert.Throws<InvalidDataException>(() => World.Restore(meal with { Events = [.. missing] }));
        meal.People[iris.Id] = meal.People[iris.Id] with { Caregiver = null };
        Assert.Throws<InvalidDataException>(() => World.Restore(meal));
    }

    [Fact]
    public void BeingPickedUpDoesNotRestartTheStarvationClock()
    {
        var world = Run(875, seed: 1415);
        var rescue = world.Observe();
        var mina = rescue.People.Single(p => p.Name == "Mina");
        Assert.Equal("Ivo", rescue.People[mina.Caregiver!.PersonId].Name);
        Assert.Equal(rescue.Tick, mina.Caregiver.Since);
        Assert.Equal("Out of leads", mina.Goal.Action);
        Assert.Equal(813, mina.Goal.Since);
        var resumed = World.Restore(rescue);
        for (int i = 0; i < 10; i++) resumed.Advance();
        var last = resumed.Observe().People[mina.Id];
        Assert.Equal("Died", last.Goal.Action);
        Assert.Equal(885, last.Goal.Since);
    }

    [Fact]
    public void IrisCanWatchHerCaregiverOrPracticeWithHerLater()
    {
        var state = Run(3833).Observe();
        var iris = state.People.Single(p => p.Name == "Iris");
        var yara = state.People[iris.Caregiver!.PersonId];
        Assert.NotEqual(iris.ParentId, yara.Id);
        Assert.Equal("Laid roof", yara.Goal.Action);
        Assert.Equal(new ShelterLesson(state.Tick, yara.Id), iris.Lesson);
        Assert.Equal(iris.Caregiver, World.Restore(state).Observe().People[iris.Id].Caregiver);

        // Keep the finished roof but remove just Iris's observation of it.
        state.People[iris.Id] = iris with { Lesson = null };
        var unseen = state.Events.Where(e => e.PersonId != iris.Id || e.Kind != "Learned shelter");
        var missed = World.Restore(state with { Events = [.. unseen] });
        for (int i = 0; i < 5; i++) missed.Advance();
        var practice = missed.Observe();
        Assert.Equal("Taught shelter", practice.People[yara.Id].Goal.Action);
        Assert.Equal(new ShelterLesson(3838, yara.Id) { Practiced = true }, practice.People[iris.Id].Lesson);
        Assert.Equal(practice.Events, World.Restore(practice).Observe().Events);
    }
}
