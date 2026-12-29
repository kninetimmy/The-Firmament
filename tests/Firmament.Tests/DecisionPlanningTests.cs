using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class DecisionPlanningTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void SparseDecisionGroupsStillFollowLivingAndDeadCarers(int workers)
    {
        var start = new World(2326, rules: RuleSet.CoastalFounders).Observe() with { Tick = 2 };
        List<Person> sites = [start.People[0]];
        foreach (var p in start.People.Skip(2))
        {
            if (sites.Any(other => p.At.Distance(other.At, start.Wraps) <= 2)) continue;
            sites.Add(p);
            if (sites.Count == 4) break;
        }
        Assert.Equal(4, sites.Count);
        var carer = sites[0] with { Hunger = 0, Thirst = 48 };
        foreach (var p in start.People)
            start.People[p.Id] = p with { Goal = new(Act.Died, "Died at home.", 2) };
        start.People[carer.Id] = carer;
        for (int i = 1; i < sites.Count; i++)
        {
            var child = sites[i];
            start.People[child.Id] = child with { BornAt = 1, ParentId = i == 1 ? carer.Id : 1 };
        }

        var (serial, parallel) = Resume(start, workers);
        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        Assert.True(result.People[1].Dead);
        Assert.Equal(Act.InCare, result.People[sites[1].Id].Goal.Code);
        Assert.Equal(result.People[carer.Id].At, result.People[sites[1].Id].At);
        Assert.All(sites.Skip(2), p => Assert.Equal(Act.WithoutCare, result.People[p.Id].Goal.Code));
        DeepState.SameAhead(serial, parallel, 2);
    }

    [Theory]
    [InlineData(167, 2, 0)]
    [InlineData(168, 4, 1)]
    [InlineData(336, 2, 0)]
    public void AReservedHourStillLearnsAndUpdatesNeedsAtTheSeasonBoundary(int hour, int workers, int heat)
    {
        var start = new World(2326, rules: RuleSet.CoastalFounders).Observe() with { Tick = hour - 1 };
        var p = start.People[0];
        var fruit = start.Patches[p.Memory[0].PatchId];
        var goal = new Goal(Act.HeardRoute, "Spent the hour listening to directions.", hour);
        start.People[0] = p with
        {
            At = fruit.Site,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Goal = goal,
            Memory = [new(fruit.Id, 0, hour - 1)]
        };
        int terrainThirst = Frontier.ThirstCost(new Frontier(start.Seed, true, true).Terrain(fruit.Site));

        var (serial, parallel) = Resume(start, workers);
        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        var listener = result.People[0];
        Assert.Equal(goal, listener.Goal);
        Assert.Equal(fruit.Site, listener.At);
        Assert.Equal(1, listener.Hunger);
        Assert.Equal(terrainThirst + heat, listener.Thirst);
        Assert.Contains(listener.Memory, m => m.PatchId == fruit.Id && m.Tick == hour && m.Portions > 0);
        Assert.Contains(result.Events, e => e.Tick == hour && e.PersonId == p.Id && e.PatchId == fruit.Id && e.Code == Act.Saw);
    }

    private static (World Serial, World Parallel) Resume(Snapshot start, int workers)
    {
        var serial = new World(start.Seed, rules: start.Level) { DecisionWorkers = 1 };
        var parallel = new World(start.Seed, rules: start.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(serial, start);
        World.ReplayIndex.Resume(parallel, start);
        return (serial, parallel);
    }
}
