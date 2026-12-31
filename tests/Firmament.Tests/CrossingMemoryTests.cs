using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CrossingMemoryTests
{
    private static readonly Cell Launch = new(3850, -1983);

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, state.Patches[0].RegrowHours != 0, state.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot Coast(RuleSet rules = RuleSet.CrossingMemory, int adults = 2)
    {
        var start = SeafaringTests.AtCoast(regrowth: false, rules: rules, adults: adults).World.Observe();
        var land = new Frontier(start.Seed, true, true);
        return start with
        {
            People = start.People[..adults],
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = start.People[..adults].Select(p => land.Bed(p.Home)).ToArray(),
            Events = []
        };
    }

    [Theory]
    [InlineData(RuleSet.PassageEstimates, true)]
    [InlineData(RuleSet.CrossingMemory, false)]
    public void BothHandsRememberTheFailedLandingWhenTheMateTakesCommand(RuleSet rules, bool repeat)
    {
        var start = Coast(rules);
        var world = Resume(start);
        world.History!.Add(World.ReplayPoint.InMemory(start));
        var back = SeaRouteTests.Cross(world);
        Assert.Contains(back.Events, e => e.Code == Act.TurnedShip && e.Detail.Contains("No crop"));
        Assert.All(back.People, p =>
        {
            Assert.Equal(Act.ReturnedShip, p.Goal.Code);
            Assert.Equal(!repeat, p.Goal.Reason.Contains("wait a year"));
            if (repeat) Assert.Null(p.FailedPassages);
            else Assert.Equal(new FailedPassage(Launch, 0, back.Tick), Assert.Single(p.FailedPassages!));
        });
        var replay = World.Revisit(back, back.Tick, TestContext.Current.CancellationToken);
        var json = JsonSerializer.Serialize(back);
        Assert.Equal(json, JsonSerializer.Serialize(replay));
        var saved = JsonSerializer.Deserialize<Snapshot>(json)!;

        // After the storm, offer the crew a fresh hull and four portions at
        // the same launch. Neither the provisions nor the roles are a barrier.
        var crew = saved.People.Select(p => p with
        {
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            LocalWeather = WeatherKind.Clear,
            Seamanship = p.Id == 1 ? 2 : 0,
            Pressure = new(Launch, 95, 2, 0),
            Boat = p.Id == 1 ? new(Launch, Launch, true, 0) : null
        }).ToArray();
        var tree = saved.Patches.Single(p => p.Site == Launch);
        saved.Patches[tree.Id] = tree with { Portions = 4 };
        var retry = Resume(saved with { Tick = 95, People = crew });
        retry.Advance();
        var result = retry.Observe();
        Assert.Equal(repeat ? 1 : 4, result.Patches[tree.Id].Portions);
        Assert.All(result.People, p => Assert.Equal(repeat ? 1 : (int?)null, p.Crossing?.LeaderId));
        Assert.Equal(repeat ? 2 : 0, result.Events.Count(e => e.Tick == 96 && e.Code == Act.PlannedCrossing));
    }

    [Theory]
    [InlineData(0, 671, false)]
    [InlineData(1, 671, false)]
    [InlineData(1, 672, true)]
    public void EitherSailorCanDeclineUntilAYearAfterReturning(int witness, int elapsed, bool sail)
    {
        var start = Coast();
        const int ready = 800;
        var crew = start.People.Select(p => p with
        {
            Pressure = new(Launch, ready, 2, 0),
            LastTrekAt = ready - 1,
            FailedPassages = p.Id == witness ? [new(Launch, 0, ready + 1 - elapsed)] : null
        }).ToArray();
        var world = Resume(start with { Tick = ready, People = crew });
        world.Advance();
        var after = world.Observe();
        Assert.Equal(sail ? 1 : 4, after.Patches.Single(p => p.Site == Launch).Portions);
        Assert.All(after.People, p => Assert.Equal(sail ? 0 : (int?)null, p.Crossing?.Heading));
    }

    [Fact]
    public void ARefusalLeavesTheRouteOpenToTwoOtherSailors()
    {
        var start = Coast(adults: 3);
        start.People[1] = start.People[1] with { FailedPassages = [new(Launch, 0, 80)] };
        var home = new Cell(3849, -1983);
        start.People[2] = start.People[2] with { Home = home, Trail = [home, Launch] };
        start.Shelters![2] = new Frontier(start.Seed, true, true).Bed(home);
        var world = Resume(start with { Tick = 90 });
        world.Advance();
        var after = world.Observe();
        Assert.Null(after.People[1].Crossing);
        var ship = Assert.IsType<SeaCrossing>(after.People[0].Crossing);
        Assert.Equal(2, ship.MateId);
        Assert.Equal(ship, after.People[2].Crossing);
        Assert.Equal(0, ship.Heading);
    }

    [Fact]
    public void OnlyUntriedOceanNeighborsAtThisLaunchRemainOpen()
    {
        // East is dry. South and west each sent one sailor back; only
        // the northward failure belongs to a different launch.
        var site = new Cell(496, -2960);
        var start = Coast();
        var crew = start.People.Select(p => p with
        {
            At = site,
            Pressure = new(site, 90, 2, 0),
            FailedPassages = p.Id == 0 ? [new(site, 1, 60), new(new Cell(3850, -1984), 3, 80)] : [new(site, 2, 70)]
        }).ToArray();
        var well = new Camp(site, 0, 1, 90, 1, 168)
        {
            Well = new(0, 1) { Stage = Well.Hole },
            Shelter = new(site, [], 3, false, [])
        };
        var patch = start.Patches.Single(p => p.Site == Launch);
        start.Patches[patch.Id] = patch with { Site = site };
        var world = Resume(start with { Tick = 90, People = crew, Camps = [well] });
        world.Advance();
        var plan = world.Observe();
        Assert.All(plan.People, p => Assert.Equal(3, p.Crossing!.Heading));
        Assert.Equal(1, plan.Patches[patch.Id].Portions);
    }

    [Fact]
    public void AFailedSettlementDoesNotCloseTheSupplyRouteOrRenewTheMemory()
    {
        var state = PortYardTests.AtYard(RuleSet.WellLifecycle).Observe();
        var port = state.Camps![0];
        var failure = new FailedPassage(port.Site, port.Origin!.ReturnHeading!.Value, 91);
        state.People[1] = state.People[1] with { FailedPassages = [failure] };
        var world = Resume(state with { Rules = RuleSet.CrossingMemory.Label() });
        for (int i = 0; i < 3; i++) world.Advance();
        Assert.Equal(port.Origin.From, world.Observe().People[1].Crossing!.SupplyShore);
        var back = SeaRouteTests.Cross(world);
        Assert.Contains(back.Events, e => e.Code == Act.SuppliedPort);
        Assert.Null(back.People[0].FailedPassages);
        Assert.Equal(failure, Assert.Single(back.People[1].FailedPassages!));
    }

    [Fact]
    public void ReopeningRejectsImpossibleOrUnsupportedMemories()
    {
        var state = Coast() with { Tick = 90 };
        var sailor = state.People[0];
        var failure = new FailedPassage(Launch, 0, 80);
        foreach (var invalid in new[]
        {
            failure with { ReturnedAt = 91 }, failure with { ReturnedAt = 0 },
            failure with { Heading = 4 }, failure with { Launch = new(0, Frontier.Radius) }
        })
        {
            state.People[0] = sailor with { FailedPassages = [invalid] };
            Assert.Throws<InvalidDataException>(() => Resume(state));
        }
        state.People[0] = sailor with { FailedPassages = [failure, failure with { ReturnedAt = 81 }] };
        Assert.Throws<InvalidDataException>(() => Resume(state));
        state.People[0] = sailor with { FailedPassages = [failure] };
        var old = state with { Rules = RuleSet.PassageEstimates.Label() };
        Assert.Throws<InvalidDataException>(() => Resume(old));
        Assert.Contains("crossing memory", Assert.Throws<InvalidDataException>(() => World.Restore(old)).Message);
    }
}
