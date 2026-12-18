using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class LifetimeTests
{
    private static World Run(int seed, int hours, bool regrowth = true)
    {
        var world = new World(seed, regrowth, rules: RuleSet.Lifetimes);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    [Fact]
    public void ZevCanTeachWhatHisParentShowedHimAfterSheDies()
    {
        var world = Run(1488, 447);
        var before = world.Observe();
        var yara = before.People.Single(p => p.Name == "Yara");
        var zev = before.People.Single(p => p.Name == "Zev");
        Assert.Equal(yara.Id, zev.ParentId);
        Assert.True(zev.BornAt - yara.BornAt >= 20 * Frontier.HoursPerYear);
        Assert.Equal(new ShelterLesson(203, yara.Id) { Practiced = true }, zev.Lesson);
        Assert.True(before.Shelters![zev.Id].Covered);
        Assert.Equal("Out of leads", yara.Goal.Action);
        var resumed = World.Restore(before);
        world.Advance();
        resumed.Advance();
        var last = resumed.Observe().People[yara.Id];
        Assert.Equal("Died", last.Goal.Action);
        Assert.Equal(72, last.Goal.Since - yara.Goal.Since);
        Assert.Null(last.Base);
        Assert.Contains("hunger", last.Goal.Reason);
        resumed = World.Restore(resumed.Observe());
        for (int i = 449; i <= 470; i++)
        {
            world.Advance();
            resumed.Advance();
        }
        var after = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(after));
        Assert.Equal(last.Goal, after.People[yara.Id].Goal);
        Assert.DoesNotContain(after.Events, e => e.PersonId == yara.Id && e.Tick > last.Goal.Since);
        Assert.Equal("Taught shelter", after.People[zev.Id].Goal.Action);
        var bela = after.People.Single(p => p.Name == "Bela");
        Assert.Equal(new ShelterLesson(470, zev.Id) { Practiced = true }, bela.Lesson);
        Assert.Equal(before.Events, World.Revisit(after, 447, TestContext.Current.CancellationToken).Events);
    }

    [Fact]
    public void ACompletedRoofSurvivesTheLastPersonWhoKnewHowToMakeOne()
    {
        var world = Run(1429, 216, regrowth: false);
        var before = world.Observe();
        var last = Assert.Single(before.People, p => p.Goal.Action != "Died" && p.Lesson != null);
        Assert.Equal("Bram", last.Name);
        world.Advance();
        var lost = world.Observe();
        var survivor = Assert.Single(lost.People, p => p.Goal.Action != "Died");
        Assert.Null(survivor.Lesson);
        Assert.Contains(lost.Shelters!, s => s.Covered);
        Assert.NotNull(lost.People[last.Id].Lesson);

        var resumed = World.Restore(lost);
        for (int i = 218; i <= 300; i++) resumed.Advance();
        var end = resumed.Observe();
        Assert.All(end.People, p => Assert.Equal("Died", p.Goal.Action));
        Assert.Equal(220, end.Events.Last().Tick);
        Assert.Equal(30, end.Events.Count(e => e.Kind == "Died"));
        Assert.Equal(300, World.Restore(end).Observe().Tick);
    }

    [Fact]
    public void PiasLastBirthdayAndRecordAreBoundToTheSeedAndClock()
    {
        var world = Run(1429, 540);
        var earlier = world.Observe();
        var pia = earlier.People.Single(p => p.Name == "Pia");
        Assert.Equal(71, (earlier.Tick - pia.BornAt) / Frontier.HoursPerYear);
        Assert.NotEqual("Died", pia.Goal.Action);
        world.Advance();
        var state = world.Observe();
        var death = state.People[pia.Id].Goal;
        Assert.Equal("Died", death.Action);
        Assert.Contains("old age", death.Reason);
        Assert.Contains("aged 72", death.Reason);
        Assert.Equal(death, World.Restore(state).Observe().People[pia.Id].Goal);
        var extra = new Incident(541, pia.Id, Act.Saw, "A sighting after death.", 0);
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Events = [.. state.Events, extra] }));
        state.People[pia.Id] = pia;
        var omitted = state.Events.Where(e => e.PersonId != pia.Id || e.Kind != "Died");
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Events = [.. omitted] }));
        earlier.People[pia.Id] = pia with { BornAt = pia.BornAt + 1 };
        Assert.Throws<InvalidDataException>(() => World.Restore(earlier));
    }
}
