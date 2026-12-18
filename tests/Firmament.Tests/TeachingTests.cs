using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TeachingTests
{
    private static World Run(int hour, bool teaching = true)
    {
        var world = new World(1408, rules: teaching ? RuleSet.Teaching : RuleSet.SharedCamps);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void CoraStopsForALessonBesideFinnsRoofAndBuildsHerOwn()
    {
        var world = Run(36);
        var before = world.Observe();
        var finn = before.People.Single(p => p.Name == "Finn");
        var cora = before.People.Single(p => p.Name == "Cora");
        Assert.Equal(1, finn.At.Distance(cora.At));
        Assert.True(before.Shelters![finn.Id].Covered);
        Assert.Null(cora.Lesson);
        world.Advance();
        var lesson = world.Observe();
        var teacher = lesson.People[finn.Id];
        var student = lesson.People[cora.Id];
        Assert.Equal("Taught shelter", teacher.Goal.Action);
        Assert.Equal("Practiced shelter", student.Goal.Action);
        Assert.Equal(finn.At, teacher.At);
        Assert.Equal(cora.At, student.At);
        Assert.Equal(finn.Fatigue + 2, teacher.Fatigue);
        Assert.Equal(cora.Fatigue + 2, student.Fatigue);
        Assert.Equal(new ShelterLesson(37, finn.Id) { Practiced = true }, student.Lesson);
        var restored = World.Restore(lesson);
        for (int i = 38; i <= 59; i++)
        {
            restored.Advance();
            world.Advance();
        }
        Assert.True(restored.Observe().Shelters![cora.Id].Covered);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(restored.Observe()));
        var without = Run(59, teaching: false).Observe();
        Assert.Null(without.People[cora.Id].Lesson);
        Assert.False(without.Shelters![cora.Id].Covered);
    }

    [Fact]
    public void WaterCanCostTheTeacherTheOpportunity()
    {
        var state = Run(36).Observe();
        var finn = state.People.Single(p => p.Name == "Finn");
        var cora = state.People.Single(p => p.Name == "Cora");
        state.People[finn.Id] = finn with { Thirst = 46 };
        var missed = World.Restore(state);
        missed.Advance();
        var next = missed.Observe();
        Assert.Equal("Seeking water", next.People[finn.Id].Goal.Action);
        Assert.Equal(cora.Home, next.People[cora.Id].At);
        Assert.Null(next.People[cora.Id].Lesson);

        var taught = Run(37).Observe();
        var incomplete = taught.Events.Where(e => e.Tick != 37 || e.PersonId != finn.Id || e.Kind != "Taught shelter");
        Assert.Throws<InvalidDataException>(() => World.Restore(taught with { Events = [.. incomplete] }));
    }
}
