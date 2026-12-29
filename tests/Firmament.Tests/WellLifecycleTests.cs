using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class WellLifecycleTests
{
    private static readonly Cell Beach = new(496, -2960);
    private static readonly Cell Inland = new(497, -2960);

    private static Camp CampAt(Cell at, Well well, int uses = 0) =>
        new(at, 0, well.DugAt, well.DugAt, uses, 72) { Shelter = new(at, [], 0, false, []), Well = well };

    private static Snapshot Start(int hour, params Camp[] camps)
    {
        var settlers = new World(1422, rules: RuleSet.WellLifecycle).Observe();
        var person = settlers.People[0] with
        {
            At = Beach,
            Home = Inland,
            Trail = [Inland, Beach],
            Lesson = null,
            ParentId = null,
            BornAt = -30 * Frontier.HoursPerYear,
            Memory = [new(0, 2, hour)],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Goal = new(Act.AtCover, "At the watering place.", hour),
            Base = null
        };
        return settlers with
        {
            Tick = hour,
            People = [person],
            Shelters = [new(Inland, [], 0, false, [])],
            Camps = camps,
            Events = []
        };
    }

    private static World Resume(Snapshot snapshot, int workers = 1)
    {
        var world = new World(snapshot.Seed, rules: snapshot.Level) { DecisionWorkers = workers, CampSightingGroups = workers };
        var founders = world.Observe();
        int cast = snapshot.People.Length;
        World.ReplayIndex.Resume(world, snapshot with
        {
            People = [.. snapshot.People, .. founders.People.Skip(cast)
                .Select(p => p with { Goal = new(Act.Died, "Before this fixture.", 0) })],
            Shelters = [.. snapshot.Shelters!, .. founders.Shelters!.Skip(cast)]
        });
        return world;
    }

    [Fact]
    public void AThirstyCaravanCanDigThenDrinkAndProvision()
    {
        var start = Start(1);
        var traveler = start.People[0] with
        {
            Thirst = 44,
            Trek = new(0, Inland, 0, null, null, 0) { Caravan = new("Looking for room.", [Inland, Beach], []) }
        };
        var world = Resume(start with { People = [traveler] });
        world.Advance();
        var dug = world.Observe();
        var camp = Assert.Single(dug.Camps!);
        Assert.Equal(Well.Hole, camp.Well!.Stage);
        Assert.Equal(0, camp.Uses);
        Assert.Equal(Act.DugWell, dug.People[0].Goal.Code);
        Assert.True(dug.People[0].Thirst >= 44);
        Assert.Equal(0, dug.People[0].Trek!.Caravan!.Drinks);

        world.Advance();
        var drank = world.Observe().People[0];
        Assert.Equal(Act.Drank, drank.Goal.Code);
        Assert.Equal(0, drank.Thirst);
        world.Advance();
        var filled = world.Observe().People[0];
        Assert.Equal(Act.FilledSkins, filled.Goal.Code);
        Assert.Equal(3, filled.Trek!.Caravan!.Drinks);
        Assert.Null(filled.Base);
    }

    [Fact]
    public void FilledHoleDropsItsMapRowAndCannotWetAnOldMemory()
    {
        var hole = new Well(0, 1) { Stage = Well.Hole };
        var preserved = CampAt(Inland, new(0, 1) { Stage = Well.Hole }, uses: 3);
        var snapshot = Start((int)hole.Deadline - 1, CampAt(Beach, hole), preserved);
        var witness = snapshot.People[0] with
        {
            Thirst = 48,
            At = Inland,
            KnownWells = [Beach],
            WaterHoles = [new(Beach, hole.Deadline)]
        };
        var world = Resume(snapshot with
        {
            People = [witness],
            Events = [new(1, witness.Id, Act.DugWell, "Fresh water seeped into the hole.") { CampSite = Beach }]
        });
        var feed = new MapFeed();
        var initial = feed.Read(world.Observe(), "before", null, 0);
        Assert.Equal(2, initial.Camps!.Added.Length);
        var options = MapFeed.Options;
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(initial, options));
        var encodedWell = json.RootElement.GetProperty("camps").GetProperty("added")[0].GetProperty("well");
        Assert.Equal("hole", encodedWell.GetProperty("stage").GetString());

        world.Advance();
        var after = world.Observe();
        var camp = Assert.Single(after.Camps!);
        Assert.Equal(Inland, camp.Site);
        Assert.Equal(preserved.Founded, camp.Founded);
        Assert.Null(camp.Well);
        Assert.DoesNotContain(Beach, after.People[0].KnownWells.IsDefault ? [] : after.People[0].KnownWells);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.Drank);
        Assert.Contains(after.Events, e => e.Code == Act.LostWater && e.CampSite == Beach);
        Assert.Equal(Act.DugWell, Assert.Single(ValleyClock.CampHistory(after, Beach, 1)!).Code);
        Assert.Contains(ValleyClock.CampHistory(after, Beach, after.Tick)!, e => e.Code == Act.CollapsedWell);
        Assert.Null(ValleyClock.CampHistory(after, Beach, 0));
        var refreshed = feed.Read(after, "after", "before", 0);
        Assert.Null(refreshed.From);
        Assert.Equal(Inland, Assert.Single(refreshed.Camps!.Added).Site);
    }

    [Fact]
    public void AHouseholdCollectsStoneThenConsumesLocalWoodAndClearsSilt()
    {
        var start = Start(8, CampAt(Beach, new(0, 2) { Stage = Well.Hole }, uses: 1));
        var host = start.People[0] with { Base = new(Beach, 0, 3) };
        var guest = host with { Id = 1, Name = "Second resident" };
        var distant = new Cell(640, -2960);
        var other = host with { Id = 2, Name = "Distant resident", At = distant, Home = distant, Trail = [distant], Base = null };
        var both = start with { People = [host, guest, other], Shelters = [start.Shelters![0], start.Shelters[0], new(distant, [], 0, false, [])] };
        var world = Resume(both);
        var parallel = Resume(both, 4);
        DeepState.SameAhead(world, parallel, 1);
        var stones = world.Observe();
        Assert.Equal(stones.Tick, Assert.Single(stones.Camps!).Well!.StoneAt);
        Assert.Equal(0, Assert.Single(stones.Events, e => e.Code == Act.GatheredWellStone).PersonId);

        DeepState.SameAhead(world, parallel, 1);
        var lined = world.Observe();
        var well = Assert.Single(lined.Camps!).Well!;
        Assert.Equal(Well.Lined, well.Stage);
        Assert.Null(well.StoneAt);
        var fitting = Assert.Single(lined.Events, e => e.Code == Act.LinedWell);
        Assert.Equal(0, fitting.PersonId);
        var supply = fitting.RiverStep ?? fitting.Tree!.Value;
        if (fitting.RiverStep != null)
            Assert.Contains(world.CaptureBoatWithdrawals().Materials, item => item.Key == supply && item.Value == fitting.Tick);
        else Assert.Contains(lined.Fellings!, cut => cut.Site == supply && cut.Tick == fitting.Tick);

        var neglected = Start((int)well.Deadline - 1, lined.Camps!);
        var away = Resume(neglected with { People = [neglected.People[0] with { At = Inland }] });
        away.Advance();
        var silted = away.Observe();
        Assert.Equal(Well.Silted, Assert.Single(silted.Camps!).Well!.Stage);
        Assert.Contains(silted.Events, e => e.Code == Act.SiltedWell);
        Assert.True(silted.People[0].KnownWells.IsDefault);

        var ready = silted.People[0] with { At = Beach, Base = host.Base, Thirst = 75, KnownWells = [Beach] };
        var recovering = Resume(silted with { People = [ready], Shelters = [silted.Shelters![0]] });
        recovering.Advance();
        var cleared = recovering.Observe();
        var maintained = Assert.Single(cleared.Camps!).Well!;
        Assert.Equal(Well.Maintained, maintained.Stage);
        Assert.Equal(Act.TendedWell, cleared.People[0].Goal.Code);
        Assert.True(cleared.People[0].Thirst >= 48);
        recovering.Advance();
        Assert.Equal(0, recovering.Observe().People[0].Thirst);
        Assert.True(maintained.Deadline - cleared.Tick > well.Deadline - lined.Tick);
    }

    [Fact]
    public void AnExpiredSourceCannotFillAShipsSkinsFromALaunch()
    {
        var hole = new Well(0, 1) { Stage = Well.Hole };
        var start = Start((int)hole.Deadline - 1, CampAt(Beach, hole));
        var ship = new SeaCrossing(start.Tick - 5, 0, 1, Beach, 0, Beach, new(0, start.Tick - 5));
        var p = start.People[0] with { Crossing = ship, Thirst = 24 };
        var world = Resume(start with
        {
            People = [p, p with { Id = 1, Name = "Shipmate" }],
            Shelters = [start.Shelters![0], start.Shelters[0]]
        });
        world.Advance();
        var stranded = world.Observe();
        Assert.DoesNotContain(stranded.Events, e => e.Code is Act.BoardedShip or Act.FilledCasks);
        Assert.All(stranded.People.Take(2), mate =>
        {
            Assert.Equal(Act.FailedCrossing, mate.Goal.Code);
            Assert.Null(mate.Crossing);
            Assert.True(mate.Thirst > 24);
        });
    }

    [Theory]
    [InlineData("hole", 5, 130)]
    [InlineData("lined", null, 30)]
    [InlineData("maintained", 3, 2)]
    [InlineData("unknown", null, 5)]
    public void ACheckpointRejectsBadWaterEvidence(string stage, int? changed, int hour)
    {
        var start = Start(hour, CampAt(Beach, new(0, 1) { Stage = stage, ChangedAt = changed }, uses: 1));
        Assert.Contains("Invalid well", Assert.Throws<InvalidDataException>(() => Resume(start)).Message);
    }

    [Fact]
    public void UnderPreviousRulesTheSameStandaloneWellDoesNotFillIn()
    {
        var start = Start(120, CampAt(Beach, new(0, 1))) with { Rules = RuleSet.RememberedTimber.Label() };
        var world = Resume(start);
        world.Advance();
        var after = world.Observe();
        Assert.Equal(new Well(0, 1), Assert.Single(after.Camps!).Well);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.CollapsedWell || e.Code == Act.SiltedWell);
    }

    [Fact]
    public void ANewShoreHoleSuppliesASettlingCrew()
    {
        var (world, _, _) = SeafaringTests.AtCoast(rules: RuleSet.WellLifecycle);
        for (int i = 0; i < 65; i++) world.Advance();
        var settled = world.Observe();
        var port = Assert.Single(settled.Events, e => e.Code == Act.FoundedPort);
        Assert.NotNull(port.CampSite);
        var camp = Assert.Single(settled.Camps!, c => c.Site == port.CampSite);
        Assert.Contains(ValleyClock.CampEvents(settled, camp.Site, port.Tick), e => e.Code == Act.DugWell);
        Assert.True(camp.Uses >= 2);
        Assert.NotNull(camp.Well);
    }

    [Fact]
    public void OldWellJsonKeepsTheOriginalShape()
    {
        var camp = CampAt(Beach, new(0, 1));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(camp, MapFeed.Options));
        var well = json.RootElement.GetProperty("well");
        Assert.Equal(["diggerId", "dugAt"], well.EnumerateObject().Select(p => p.Name));
    }
}
