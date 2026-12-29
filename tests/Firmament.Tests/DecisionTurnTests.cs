using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class DecisionTurnTests
{
    [Theory]
    [InlineData(RuleSet.CoastalFounders)]
    [InlineData(RuleSet.SettlementStreets)]
    public void AChildSeesFruitBeforeFollowingTheCarerAndReceivingAShare(RuleSet rules)
    {
        var serial = new World(2326, rules: rules) { DecisionWorkers = 1 };
        var parallel = new World(2326, rules: rules) { DecisionWorkers = 4 };
        var start = serial.Observe() with { Tick = 3, Events = [] };
        var parent = start.People[0];
        var child = start.People[1];
        var fruit = start.Patches[child.Memory[0].PatchId];
        start.People[0] = parent with
        {
            Goal = new(Act.SavedShare, "Saved a third of the meal.", 3, parent.Memory[0].PatchId)
        };
        start.People[1] = child with
        {
            At = fruit.Site,
            BornAt = 1,
            ParentId = 0,
            Hunger = 25,
            Memory = [new(fruit.Id, 0, 3)]
        };
        World.ReplayIndex.Resume(serial, start);
        World.ReplayIndex.Resume(parallel, start);

        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        var fed = result.People[1];
        Assert.Equal(6, fed.Hunger);
        Assert.Equal(parent.At, fed.At);
        Assert.Contains(fed.Memory, sight => sight.PatchId == fruit.Id && sight.Tick == 4 && sight.Portions > 0);
        Assert.Equal([Act.Feed, Act.Saw, Act.Fed], result.Events
            .Where(e => e.PersonId == 0 && e.Code == Act.Feed ||
                e.PersonId == 1 && (e.Code == Act.Fed || e.Code == Act.Saw && e.PatchId == fruit.Id))
            .Select(e => e.Code));
    }
}
