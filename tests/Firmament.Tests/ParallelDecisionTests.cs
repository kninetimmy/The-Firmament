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

    [Fact]
    public void AFireAtTheOldHomeSeesTheSailorsChangeOfPlotInResidentOrder()
    {
        var (coast, _, _) = SeafaringTests.AtCoast(rules: RuleSet.PortWatch, adults: 3);
        var start = coast.Observe();
        var land = new Frontier(start.Seed, true, true);
        var crew = start.People[..2];
        World.ReplayIndex.Resume(coast, start with
        {
            People = crew,
            Events = [],
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = crew.Select(p => land.Bed(p.Home)).ToArray()
        });
        for (int i = 0; i < 65 && coast.Observe().People[0].Goal.Code != Act.PlantedOrchard; i++)
            coast.Advance();
        var arrival = coast.Observe();
        Assert.Equal(Act.PlantedOrchard, arrival.People[0].Goal.Code);

        // The hearth still uses the sailor's plot ID. Founding the port replaces
        // that plot before the neighbor at the old site checks for a bough.
        var neighbor = start.People[2] with
        {
            SawFireAt = arrival.Tick,
            Mount = new(0, 0, 0),
            Pursuit = new(Ambition.Provide, 0),
            Goal = new(Act.AtCover, "At home beside the fire.", arrival.Tick)
        };
        arrival.Shelters![0] = arrival.Shelters[0] with { Branches = 0 };
        var covered = new ShelterPlot(neighbor.Home, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 2, 1), new(PartKind.Roof, Corner.NW, Corner.NE, 2, 2)]);
        var state = arrival with
        {
            People = [.. arrival.People, neighbor],
            Shelters = [.. arrival.Shelters, covered],
            Fire = new Hearth(0, arrival.Tick - 1, arrival.Tick + 3)
        };
        var serial = new World(state.Seed, rules: state.Level) { DecisionWorkers = 1 };
        var parallel = new World(state.Seed, rules: state.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(serial, state);
        World.ReplayIndex.Resume(parallel, state);
        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        Assert.Contains(result.Events, e => e.Tick == result.Tick && e.Code == Act.FoundedPort);
        Assert.Equal(Act.Tended, result.People[2].Goal.Code);
    }

    [Theory]
    [InlineData(22, Act.AtCover, Act.AtCover)]
    [InlineData(23, Act.AtCover, Act.GatheredWood)]
    [InlineData(46, Act.AtCover, Act.GatheredWood)]
    [InlineData(47, Act.AtCover, Act.Resting)]
    [InlineData(23, Act.Resting, Act.Resting)]
    public void AResidentCanOnlyWorkOnTheRoofBetweenRestAndExhaustion(int fatigue, Act before, Act expected)
    {
        var start = new World(2326, rules: RuleSet.CoastalFounders).Observe();
        var adult = start.People[0] with
        {
            Hunger = 0,
            Thirst = 0,
            Fatigue = fatigue,
            Lesson = new(0, null),
            Goal = new(before, "At the home plot.", 0)
        };
        var bed = start.Shelters![0] with { Branches = 1 };
        start = start with { People = [adult], Shelters = [bed], Events = [] };
        var serial = new World(start.Seed, rules: start.Level) { DecisionWorkers = 1 };
        var parallel = new World(start.Seed, rules: start.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(serial, start);
        World.ReplayIndex.Resume(parallel, start);

        DeepState.SameAhead(serial, parallel, 1);
        var result = parallel.Observe();
        Assert.Equal(expected, result.People[0].Goal.Code);
        Assert.Equal(expected == Act.GatheredWood, result.Shelters![0].Gathered);
    }

    [Theory]
    [InlineData(2326, 2)]
    [InlineData(2473, 3)]
    [InlineData(1430, 8)]
    [InlineData(2326, 4, RuleSet.LocalIdentities)]
    [InlineData(2326, 8, RuleSet.PortWatch)]
    [InlineData(19368018, 4, RuleSet.GranaryAccess)]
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
