using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ResidentIndexTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Lookup<T>(World world, string name) where T : Delegate =>
        typeof(World).GetMethod(name, Private)!.CreateDelegate<T>(world);

    private static void CheckNeighbors(World world, Cell site)
    {
        var state = world.Observe();
        var within = state.People.Where(p => p.At.Distance(site, state.Wraps) <= 1);
        List<int> ids = [];
        Lookup<Action<Cell, List<int>, bool>>(world, "FindNearby")(site, ids, false);
        Assert.Equal(within.Where(p => !p.Dead).Select(p => p.Id), ids);
        Lookup<Action<Cell, List<int>>>(world, "FindPeopleWithinStep")(site, ids);
        Assert.Equal(within.Select(p => p.Id), ids);
        var here = Lookup<Func<Cell, IEnumerable<Person>>>(world, "PeopleAt")(site);
        Assert.Equal(state.People.Where(p => p.At == site).Select(p => p.Id), here.Select(p => p.Id));
    }

    [Fact]
    public void DeathsOutOfBirthOrderLeaveTheSameNeighborsAfterReopening()
    {
        var state = new World(2339, rules: RuleSet.SettlementStreets).Observe();
        var site = state.People[0].At;
        foreach (int id in new[] { 1, 2, 3, 4 })
            state.People[id] = state.People[id] with { At = site };
        state.People[3] = state.People[3] with { Goal = new(Act.Died, "Died at the meeting place.", 0) };
        foreach (int id in new[] { 1, 4 })
            state.People[id] = state.People[id] with { BornAt = -90 * Frontier.HoursPerYear };

        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = 1 };
        World.ReplayIndex.Resume(world, state);
        CheckNeighbors(world, site);
        world.Advance();
        CheckNeighbors(world, site);
        var saved = world.CaptureKeyframe();
        Assert.All(new[] { 1, 3, 4 }, id => Assert.True(saved.People[id].Dead));
        var parallel = new World(state.Seed, rules: state.Level) { DecisionWorkers = 4 };
        CheckNeighbors(parallel, site);
        World.ReplayIndex.Resume(parallel, saved);
        CheckNeighbors(parallel, site);
        DeepState.SameAhead(world, parallel, 3);
    }

    [Theory]
    [InlineData("bare", true)]
    [InlineData("timber", false)]
    [InlineData("older resident", false)]
    [InlineData("claim", false)]
    [InlineData("base", false)]
    public void AnEarlierAddressCanStillBlockReuse(string obstacle, bool expected)
    {
        var state = new World(2339, rules: RuleSet.SettlementStreets).Observe();
        var site = new Cell(500, 500);
        foreach (int id in new[] { 3, 5 })
        {
            var p = state.People[id];
            state.People[id] = p with
            {
                Home = site,
                Goal = id == 3 && obstacle == "older resident" ? p.Goal : new(Act.Died, "Died at home.", 10)
            };
            state.Shelters![id] = new(site, [], 0, id == 3 && obstacle == "timber", []);
        }
        if (obstacle == "claim") state.People[7] = state.People[7] with { Claim = new(3, 3, 11) };
        if (obstacle == "base") state.People[7] = state.People[7] with { Base = new(site, 0, 11) };
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        Assert.Equal(expected, Lookup<Func<Cell, bool>>(world, "AbandonedPlot")(site));
    }

    [Fact]
    public void AChildJoinsTheLivingAtAnAddressThatStillBelongsToHistory()
    {
        var world = new World(2573, rules: RuleSet.VacantPlots) { DecisionWorkers = 1 };
        for (int i = 0; i < 982; i++) world.Advance();
        var saved = world.CaptureKeyframe();
        var parallel = new World(saved.Seed, rules: saved.Level) { DecisionWorkers = 3 };
        World.ReplayIndex.Resume(parallel, saved);
        DeepState.SameAhead(world, parallel, 1);
        var state = world.Observe();
        var child = Assert.Single(state.People, p => p.ParentId == 133 && p.BornAt == 983);
        Assert.Contains(state.People, p => p.Dead && p.Home == child.Home);
        CheckNeighbors(world, child.At);
        CheckNeighbors(parallel, child.At);
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(11, 5)]
    public void OnlyALaterDeathSupersedesAnEarlierClaimOnTheSamePlot(int death, int expected)
    {
        var state = new World(2339, rules: RuleSet.GrowerFirst).Observe();
        var site = new Cell(500, 500);
        state.People[3] = state.People[3] with { Home = site, Goal = new(Act.Died, "Died at home.", 10) };
        state.People[5] = state.People[5] with { Claim = new(3, 3, 10), Goal = new(Act.Died, "Died here.", death) };
        state.Shelters![3] = new(site, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 3, 1)]);
        var heir = state.People[7] with { At = site, ParentId = 3 };
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        var vacant = Lookup<Func<Person, ILookup<Cell, Person>, Person?>>(world, "VacantBed");
        var beds = state.People.Where(p => p.Dead).ToLookup(p => state.Shelters[p.PlotId].Site);
        Assert.Equal(expected, vacant(heir, beds)?.Id);
    }

    [Fact]
    public void ADeadResidentsHomeStillBlocksLandfall()
    {
        var (world, people, _) = SeafaringTests.AtCoast();
        people[3] = people[3] with { Home = new(3881, -1983), Goal = new(Act.Died, "Died on the far shore.", 0) };
        for (int i = 0; i < 50 && people[0].Goal.Code != Act.TurnedShip; i++) world.Advance();
        Assert.Equal(Act.TurnedShip, people[0].Goal.Code);
        Assert.Contains("No room here for a bed and two plots.", people[0].Goal.Reason);
        Assert.DoesNotContain(world.ReadJournal().Events, e => e.Code == Act.FoundedPort);
    }
}
