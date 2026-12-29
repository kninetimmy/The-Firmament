using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class FootpathTests
{
    [Fact]
    public void ThreeTripsNeedAnotherWalkerInEitherDirection()
    {
        var a = new Cell(32767, 0);
        var b = new Cell(-32768, 0);
        Assert.Equal(Footpath.Key(a, b), Footpath.Key(b, a));
        var first = new Footpath(b, a, 1, 1, 7);
        var alone = first.Walk(7, 3).Walk(7, 5);
        Assert.Null(alone.SharedAt);
        Assert.Equal(6, alone.Walk(8, 6).SharedAt);
        var two = first.Walk(8, 2);
        Assert.Null(two.SharedAt);
        Assert.Equal(3, two.Walk(7, 3).Walk(8, 4).SharedAt);
    }

    [Fact]
    public void ATrackBreaksATieWithoutTeachingAWalkOrSavingAnHour()
    {
        var a = new Cell(32767, 0);
        var east = new Cell(-32768, 0);
        var south = new Cell(32767, 1);
        var goal = new Cell(-32768, 1);
        var walker = new World().Observe().People[0] with { At = a, Home = goal, Trail = [a, east, south, goal] };
        Assert.Equal((east, 2), Valley.Route([], walker, goal, 0, true));
        var track = new StreetSight(south, Footing.Open, 0, 0, 0, Paths: StreetSight.Side(south, goal));
        var informed = walker with { Streets = [track] };
        Assert.Equal((south, 2), Valley.Route([], informed, goal, 0, true));
        Assert.Equal((east, 2), Valley.Route([], informed with { Trail = [a, east, goal] }, goal, 0, true));
        var wall = track with { Closed = track.Paths };
        Assert.Equal((east, 2), Valley.Route([], informed with { Streets = [wall] }, goal, 0, true));
    }

    [Fact]
    public void TheObserverSeesSharedWearAndLosesItAfterThreeQuietDays()
    {
        var world = new World(65795824, rules: RuleSet.SettlementStreets);
        var state = world.Observe();
        var shared = new Footpath(new(2, 2), new(3, 2), 3, 3, 0, 3);
        var faint = new Footpath(new(3, 2), new(4, 2), 1, 3, 1);
        World.ReplayIndex.Resume(world, state with { Tick = 3 + Footpath.FadeHours - 1, Footpaths = [shared, faint] });
        var feed = new MapFeed();
        var before = feed.Read(world.Observe(), "a", null, 0);
        Assert.Equal(shared, Assert.Single(before.World.Footpaths!));
        world.Advance();
        var after = feed.Read(world.Observe(), "b", "a", 0);
        Assert.DoesNotContain(after.World.Footpaths!, p => p.From == shared.From);
        Assert.DoesNotContain(world.Observe().Footpaths!, p => p.From == faint.From);
        Assert.Equal(shared, Assert.Single(before.World.Footpaths!));
    }

    [Fact]
    public void ARealWalkLeavesEvidenceOnlyUnderTheNewRules()
    {
        var earlier = DeepState.Control(65795824, RuleSet.StreetAccess, 8).Observe();
        Assert.Null(earlier.Footpaths);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.WoreFootpath);
        var current = DeepState.Control(65795824, RuleSet.SettlementStreets, 8).Observe();
        var step = current.Events.First(e => e.Code == Act.WoreFootpath);
        Assert.Contains(current.Footpaths!, p => p.SharedAt == step.Tick &&
            (p.From == step.CampSite || p.To == step.CampSite));
        Assert.Contains(current.People, p => !p.Streets.IsDefault && p.Streets.Any(s => s.Paths != 0));
        Assert.Equal(current.Footpaths, World.Restore(current).Observe().Footpaths);
        var first = current.Footpaths![0];
        Assert.Throws<InvalidDataException>(() => World.Restore(current with { Footpaths = [first, first] }));
        Assert.Throws<InvalidDataException>(() => World.Restore(current with { Footpaths = [first with { To = first.From }] }));
        Assert.Throws<InvalidDataException>(() => World.Restore(earlier with { Footpaths = [first] }));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnOpenRoadReplacesOnlyUnpavedWearEvenAfterReopening(bool flooded, bool paved)
    {
        var world = new World(2326, rules: RuleSet.SettlementStreets);
        Cell lane = new(4, 4), square = new(5, 4), via = new(6, 4), start = new(7, 4);
        var camp = new Camp(square, 0, 2, 80, 10, 168)
        {
            Shelter = new(square, [], 0, false, []),
            Commons = new(0, 6),
            Hall = new(0, 8, 1, new(0, start, 7), 0, 66, 1, 67),
            MainRoad = new([start, via, square], 3, 65, 80, 0),
            Freight = new(3, 12, 14),
            Roadworks = new(18),
            Street = new(lane, 3, 22, 21, RunoffAt: flooded ? 24 : null, DetourAt: 22, GateAt: 23)
        };
        var faint = new Footpath(via, start, 1, 79, 0);
        var shared = new Footpath(square, via, 3, 80, 0, 80);
        var approach = new Footpath(lane, square, 3, 10, 0, 10);
        if (paved) approach = approach with { PavedAt = 11, BuilderId = 0, HelperId = 1 };
        World.ReplayIndex.Resume(world, world.Observe() with
        {
            Tick = 80,
            Camps = [camp],
            Footpaths = [faint, shared, approach]
        });
        var saved = world.Observe();
        var reopened = new World(saved.Seed, rules: saved.Level);
        World.ReplayIndex.Resume(reopened, saved);
        DeepState.SameAhead(world, reopened, 1);
        var after = reopened.Observe();
        static Footpath? Track(Snapshot view, Cell from, Cell to) =>
            view.Footpaths!.SingleOrDefault(p => p.From == from && p.To == to);
        Assert.Null(Track(after, via, start));
        Assert.Null(Track(after, square, via));
        // A gate alone is not a road. Quiet wear behind it fades from the last walk, not the survey.
        Assert.Equal(flooded || paved ? approach : null, Track(after, lane, square));
        reopened.Advance();
        Assert.Equal(paved ? approach : null, Track(reopened.Observe(), lane, square));
        Assert.Equal([approach, shared, faint], saved.Footpaths!);
    }
}
