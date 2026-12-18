using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RouteTeachingTests
{
    private static World Run(int hour)
    {
        var world = new World(1430, rules: RuleSet.RouteTeaching);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void DirectionsCostBothAnHourButDoNotGiveLioMarasSightingsOrTrail()
    {
        var world = Run(1023);
        var before = world.Observe();
        var mara = before.People.Single(p => p.Name == "Mara");
        var lio = before.People.Single(p => p.Name == "Lio");
        Assert.Equal(mara.Home, mara.At);
        Assert.True(mara.At.Distance(lio.At) <= 1);
        world.Advance();
        var after = world.Observe();
        var learner = after.People[lio.Id];
        var route = Assert.IsType<RouteLesson>(learner.Directions);
        Assert.Equal(mara.Id, route.TeacherId);
        Assert.Equal(57, route.Since);
        Assert.Equal(mara.Trip!.Course.Take(route.Course.Length), route.Course);
        Assert.Equal("Taught a route", after.People[mara.Id].Goal.Action);
        Assert.Equal("Learned a route", learner.Goal.Action);
        Assert.Equal(mara.At, after.People[mara.Id].At);
        Assert.Equal(lio.At, learner.At);
        Assert.Equal(lio.Trail, learner.Trail);
        Assert.DoesNotContain(learner.Memory, s => s.PatchId == route.PatchId);
        var missing = after.Events.Where(e => e.Kind != "Taught a route");
        Assert.Throws<InvalidDataException>(() => World.Restore(after with { Events = [.. missing] }));
        route.Course[^1] = lio.Home;
        Assert.Throws<InvalidDataException>(() => World.Restore(after));
        Assert.NotEqual(lio.Home, world.Observe().People[lio.Id].Directions!.Course[^1]);

        before.People[lio.Id] = lio with { Thirst = 47 };
        var thirsty = World.Restore(before);
        thirsty.Advance();
        Assert.Null(thirsty.Observe().People[lio.Id].Directions);
    }

    [Fact]
    public void TwoStudentsCanReachTheSameTreeAndFindDifferentSupplies()
    {
        var world = World.Restore(Run(1024).Observe());
        for (int i = 1024; i < 1141; i++) world.Advance();
        var stop = world.Observe();
        var lio = stop.People.Single(p => p.Name == "Lio");
        Assert.True(lio.Trip!.Guided);
        Assert.Equal(1134, lio.Trip.AteAt);
        Assert.DoesNotContain(lio.Memory, m => m.PatchId == lio.Directions!.PatchId);
        var resumed = World.Restore(stop);
        for (int i = 1141; i < 1153; i++) resumed.Advance();
        var first = resumed.Observe().People[lio.Id];
        int patch = first.Directions!.PatchId;
        Assert.Equal("Checked a route", first.Goal.Action);
        Assert.Equal(first.Directions.Course, first.Trip!.Course);
        Assert.Equal(1, first.Memory.Single(s => s.PatchId == patch).Portions);

        for (int i = 1153; i < 1552; i++) resumed.Advance();
        var after = resumed.Observe();
        var finn = after.People.Single(p => p.Name == "Finn");
        Assert.Equal("Checked a route", finn.Goal.Action);
        Assert.Equal(patch, finn.Directions!.PatchId);
        Assert.NotEqual(first.Directions.TeacherId, finn.Directions.TeacherId);
        Assert.Equal(finn.Directions.Course, finn.Trip!.Course);
        Assert.Equal(0, finn.Memory.Single(s => s.PatchId == patch).Portions);
        Assert.Null(finn.Base);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(World.Restore(after).Observe()));
        Assert.Equal(after.Events, World.Revisit(after, 1552, TestContext.Current.CancellationToken).Events);
    }
}
