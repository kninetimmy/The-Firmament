using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TraditionTests
{
    [Theory]
    [InlineData(1422, 3204, "Kit", "Dara", 776, true)]
    [InlineData(1430, 5862, "Mina", "Mara", 5861, false)]
    public void AChildLearnsTheLocalVoteInAnHourWithTheirCaregiver(
        int seed, int hour, string learner, string teacher, int vote, bool share)
    {
        var world = new World(seed, rules: RuleSet.Traditions);
        for (int i = 1; i < hour; i++) world.Advance();
        var before = world.Observe();
        var child = before.People.Single(p => p.Name == learner);
        var parent = before.People.Single(p => p.Name == teacher);
        Assert.Null(child.Custom);
        Assert.Equal(parent.Id, child.ParentId);
        Assert.Equal(child.At, parent.At);
        Assert.Equal(parent.Base!.Site, child.At);
        Assert.InRange(hour - child.BornAt!.Value, 4 * 672, 12 * 672 - 1);
        var rule = before.Camps!.Single(c => c.Site == child.At).Mandate!;
        Assert.Equal(vote, rule.Since);
        Assert.Equal(share, rule.Open);
        world.Advance();
        var lesson = world.Observe();
        Assert.Equal("Taught a custom", lesson.People[parent.Id].Goal.Action);
        Assert.Equal("Learned a custom", lesson.People[child.Id].Goal.Action);
        Assert.Equal(new CampCustom(parent.Id, hour, child.At, parent.Id, vote, child.At, share),
            lesson.People[child.Id].Custom);
        Assert.Single(lesson.People, p => p.Custom != null);
        var reopened = World.Restore(lesson);
        world.Advance();
        reopened.Advance();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(reopened.Observe()));
    }
}
