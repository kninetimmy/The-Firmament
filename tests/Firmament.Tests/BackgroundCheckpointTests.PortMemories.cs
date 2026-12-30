using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    private static readonly Cell Landing = new(3881, -1983);
    private const int PortHour = 44;

    // Stage only the launch. Both sailors have seen timber on the old shore.
    // A recurring patch at the landing lets them settle without knowing how to sow.
    private static World Sailors(RuleSet rules, bool food = true, bool dieAfterLanding = false)
    {
        var (world, _, _) = SeafaringTests.AtCoast(rules: rules);
        var start = world.Observe();
        var land = new Frontier(start.Seed, true, true);
        var tree = Enumerable.Range(1, 40).Select(i => new Cell(3850 - i, -1983)).First(land.HasTimber);
        var crew = start.People.Take(2).Select(p => p with
        {
            Trail = [tree, .. p.Trail!],
            KnownStems = [new(tree, 1)],
            BornAt = dieAfterLanding
                ? PortHour + 1 - (72 + land.Sample(p.Home.X, p.Home.Y, 30) % 13) * Frontier.HoursPerYear
                : p.BornAt
        }).ToArray();
        var fruit = new Patch(start.Patches.Length, "Shore pears", Landing, 4, 4, 12);
        World.ReplayIndex.Resume(world, start with
        {
            Tick = 1,
            People = crew,
            Patches = food ? [.. start.Patches, fruit] : start.Patches,
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = crew.Select(p => land.Bed(p.Home)).ToArray()
        });
        return world;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APortVisitAndReopenKeepBothSailorsEarlierSightings(bool afterDeath)
    {
        const RuleSet rules = RuleSet.SowingDiscovery;
        var world = Sailors(rules, dieAfterLanding: afterDeath);
        using (var first = Found(1422, rules))
        {
            first.Store.Save(world);
            var clock = new ValleyClock(world, first.Store, ClockMode.Running);
            int checkpoint = afterDeath ? PortHour + 1 : PortHour;
            for (int hour = 2; hour <= checkpoint; hour++) clock.Advance();
            Assert.Null(clock.Failure);
            var saved = clock.Published;
            Assert.Single(saved.Events, e => e.Code == Act.FoundedPort && e.Tick == PortHour);
            Assert.All(saved.People, p =>
            {
                Assert.Equal(afterDeath, p.Dead);
                Assert.Equal([Landing, p.Home], p.Trail!);
                Assert.False(new TrailLookup(p.Trail, true).WithinStep(Assert.Single(p.KnownStems).Site));
            });
            Assert.Throws<InvalidDataException>(() => World.ReplayIndex.Resume(new(1422, rules: rules), saved));

            first.Store.WriteKeyframe(world);
            clock.Advance();
            Assert.Null(clock.Failure);
            var visit = World.Revisit(clock.Published, checkpoint, TestContext.Current.CancellationToken, out var recent);
            Assert.NotNull(recent);
            Assert.All(visit.People, p => Assert.Equal(saved.People[p.Id].KnownStems.ToArray(), p.KnownStems.ToArray()));
        }

        using var reopened = Reopen();
        Assert.Equal(1, reopened.Replayed);
        DeepState.SameAhead(world, reopened.World, 3);
    }

    [Theory]
    [InlineData(RuleSet.RememberedTimber, true, false)]
    [InlineData(RuleSet.WellLifecycle, true, false)]
    [InlineData(RuleSet.SowingDiscovery, true, false)]
    [InlineData(RuleSet.PortMemories, true, true)]
    [InlineData(RuleSet.GranaryAccess, true, true)]
    [InlineData(RuleSet.PortMemories, false, false)]
    public void OnlyFoundingANewPortResetsTimberMemories(RuleSet rules, bool food, bool forget)
    {
        var world = Sailors(rules, food);
        var before = world.Observe();
        for (int hour = 2; hour < PortHour; hour++) world.Advance();
        Assert.All(world.Observe().People, p =>
        {
            Assert.NotNull(p.Crossing);
            Assert.Equal(before.People[p.Id].KnownStems, p.KnownStems);
        });
        world.Advance();
        var state = world.CaptureKeyframe();
        Assert.All(state.People, p =>
        {
            Assert.Equal(food ? Act.Adopt : Act.TurnedShip, p.Goal.Code);
            if (forget) Assert.True(p.KnownStems.IsDefault);
            else Assert.Equal(before.People[p.Id].KnownStems, p.KnownStems);
        });
        var resumed = new World(state.Seed, rules: rules);
        World.ReplayIndex.Resume(resumed, state, verified: true);
        DeepState.SameAhead(world, resumed, 2);
    }

    [Fact]
    public void EvenVerifiedSightingsNeedTheSailorsOwnChartAndAnEarlierRealTree()
    {
        var world = Sailors(RuleSet.SowingDiscovery);
        for (int hour = 2; hour <= PortHour; hour++) world.Advance();
        var saved = world.CaptureKeyframe();
        var leader = saved.People[0];
        var mate = saved.People[1];
        var tree = Assert.Single(mate.KnownStems);
        var camp = Assert.Single(saved.Camps!, c => c.Site == Landing);
        var chart = camp.Origin!;

        void Reject(Snapshot state, string reason = "Invalid stem sightings")
        {
            var target = new World(state.Seed, rules: state.Level);
            var error = Assert.Throws<InvalidDataException>(() => World.ReplayIndex.Resume(target, state, verified: true));
            Assert.StartsWith(reason, error.Message);
        }

        Snapshot WithMate(Person sailor) => saved with { People = [leader, sailor] };
        Snapshot WithChart(BranchOrigin? origin) => saved with { Camps = [camp with { Origin = origin }] };

        Reject(WithChart(null));
        Reject(WithChart(chart with { PartnerId = chart.LeaderId }));
        Reject(WithChart(chart with { ReturnHeading = null }));
        Reject(WithChart(chart with { ReturnHeading = 0 }));
        Reject(WithChart(chart with { SettledAt = saved.Tick - 1 }));
        Reject(WithMate(mate with { BirthHome = null }));
        Reject(WithMate(mate with { LastTrekAt = chart.DepartedAt }));
        Reject(WithMate(mate with { Trail = [mate.Home, Landing] }));
        Reject(WithMate(mate with { KnownStems = [] }));
        Reject(WithMate(mate with { KnownStems = [null!] }));
        Reject(WithMate(mate with { KnownStems = [tree, tree] }));
        Reject(WithMate(mate with { KnownStems = [tree with { Site = new(0, 0) }] }));
        Reject(WithMate(mate with { KnownStems = [tree with { Tick = 0 }] }));
        Reject(WithMate(mate with { KnownStems = [tree with { Tick = chart.DepartedAt }] }));
        Reject(WithMate(mate with { KnownStems = [tree with { Tick = saved.Tick + 1 }] }));
        Reject(saved with { Rules = RuleSet.PortMemories.Label() });
        Reject(WithMate(mate with
        {
            Base = null,
            Sites = [new(Landing, saved.Tick, true)],
            Rebuild = new(Landing, saved.Tick, saved.Tick) { Stem = tree }
        }), "Invalid rebuilding trip");

        // A plausible chart cannot substitute for the original decisions in a public snapshot.
        var real = DeepState.Control(saved.Seed, saved.Level, saved.Tick).Observe();
        var forged = saved with { Events = real.Events, Ecology = real.Ecology };
        Assert.Equal("Checkpoint disagrees with the replayed ages.",
            Assert.Throws<InvalidDataException>(() => World.Restore(forged)).Message);
    }
}
