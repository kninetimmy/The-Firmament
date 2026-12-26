using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ParallelDecisionTests
{
    [Fact]
    public void DistantHerdersStillSpendTheLastBrowseInResidentOrder()
    {
        var state = new World(2473, rules: RuleSet.GrowerFirst).Observe();
        var grid = state.Ecology!;
        int region = grid.Index(state.People[0].At);
        var other = state.People.First(p => grid.Index(p.At) == region && p.At.Distance(state.People[0].At, true) > 2);
        var keepers = new[] { state.People[0], other }.Select((p, id) => p with
        {
            Id = id,
            Hunger = 0,
            Thirst = 0,
            Detour = 0,
            Seamanship = 2,
            ParentId = null,
            Pursuit = new(Ambition.Provide, 0),
            Goal = new(Act.FedHerd, "Fed the goats.", -17),
            Base = new(p.At, p.Memory[0].PatchId, -24)
        }).ToArray();
        grid.Regions[region] = grid.Regions[region] with { Forage = 1 };
        var start = state with
        {
            People = keepers,
            Events = [],
            Camps = [.. keepers.Select(p => new Camp(p.At, p.Id, -24, 0, 1, 72)
            {
                Shelter = new(p.At, [], 0, false, []),
                Herd = new(1, p.Id, p.Base!.PatchId, -17, -24, null)
            })]
        };
        var serial = new World(start.Seed, rules: start.Level) { DecisionWorkers = 1 };
        var parallel = new World(start.Seed, rules: start.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(serial, start);
        World.ReplayIndex.Resume(parallel, start);
        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        Assert.Equal(Act.FedHerd, result.People[0].Goal.Code);
        Assert.Equal(Act.NoBrowse, result.People[1].Goal.Code);
        Assert.Equal(0, result.Ecology!.Regions[region].Forage);
    }

    [Theory]
    [InlineData(2326, 2)]
    [InlineData(2473, 3)]
    [InlineData(1430, 8)]
    [InlineData(2326, 4, RuleSet.LocalIdentities)]
    public void WorkerCountPreservesPrivateStateAndEveryIncidentAcrossAReopen(int seed, int workers,
        RuleSet rules = RuleSet.GrowerFirst)
    {
        var control = new World(seed, rules: rules) { DecisionWorkers = 1 };
        var parallel = new World(seed, rules: rules) { DecisionWorkers = workers };
        DeepState.SameAhead(control, parallel, 168);

        var saved = parallel.CaptureKeyframe();
        var resumed = new World(seed, rules: saved.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(resumed, saved);
        DeepState.SameAhead(control, resumed, 168);
        var journal = resumed.ReadJournal().Events;
        Assert.Contains(journal, e => e.Code == Act.Born);
        Assert.Contains(journal, e => e.Code == Act.CampMeal);
        Assert.Contains(journal, e => e.Code is Act.TamedHorse or Act.CaughtGoat or Act.Hunted);
    }
}
