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
    public void RemovingSeveralHolesKeepsTheEarlierAndLaterWellsInReach()
    {
        var dry = new Well(0, 1) { Stage = Well.Hole };
        var fresh = new Well(0, 100) { Stage = Well.Hole };
        var state = Start(120, CampAt(Inland, fresh), CampAt(new(501, -2960), dry),
            CampAt(new(502, -2960), fresh), CampAt(new(503, -2960), dry), CampAt(Beach, fresh));
        state.People[0] = state.People[0] with { Thirst = 48 };
        var world = Resume(state);
        world.Advance();

        var after = world.Observe();
        Assert.Equal([Inland, new(502, -2960), Beach], after.Camps!.Select(c => c.Site));
        Assert.Equal([new Cell(501, -2960), new Cell(503, -2960)],
            after.Events.Where(e => e.Code == Act.CollapsedWell).Select(e => e.CampSite!.Value));
        Assert.Equal(Act.Drank, after.People[0].Goal.Code);
        Assert.Contains(Inland, after.People[0].KnownWells);
        Assert.Contains(Beach, after.People[0].KnownWells);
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
        var serialMap = new MapFeed();
        var workerMap = new MapFeed();
        serialMap.Read(stones, "before", null, 0);
        workerMap.Read(parallel.Observe(), "before", null, 0);

        DeepState.SameAhead(world, parallel, 1);
        var lined = world.Observe();
        Assert.Equal(JsonSerializer.Serialize(serialMap.Read(lined, "after", "before", 0), MapFeed.Options),
            JsonSerializer.Serialize(workerMap.Read(parallel.Observe(), "after", "before", 0), MapFeed.Options));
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

        var ready = silted.People[0] with { At = Beach, Base = host.Base, Thirst = 75, KnownWells = [Beach], DryDigs = [Beach] };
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShortReturnDoesNotMakeADiggerForgetDryGround(bool caravan)
    {
        var site = new Cell(41, -20);
        var home = new Cell(42, -20);
        var start = Start(1);
        var walker = start.People[0] with
        {
            At = site,
            Home = home,
            Trail = [home, site],
            Thirst = 76,
            Trek = caravan ? new(0, home, 0, null, null, 0) { Caravan = new("Crossing dry ground.", [home, site], []) } : null
        };
        var first = Resume(start with { People = [walker], Shelters = [new(home, [], 0, false, [])] });
        first.Advance();
        var dry = first.Observe();
        Assert.Contains(dry.Events, e => e.Code == Act.DryWell && e.CampSite == site);

        // Keep everything the digger learned. Resume at the same site after
        // a short detour, with a travel goal rather than yesterday's dig.
        var traveler = dry.People[0] with
        {
            Goal = new(Act.SeekWater, "Back from checking the next cell.", dry.Tick + 2)
        };
        var returned = dry with { Tick = dry.Tick + 2, People = [traveler], Shelters = [dry.Shelters![0]] };
        var retry = Resume(returned);
        retry.Advance();
        var after = retry.Observe();
        Assert.Single(after.Events, e => e.Code == Act.DryWell && e.CampSite == site);
        if (!caravan) Assert.NotEqual(site, after.People[0].At);
        Assert.True(after.People[0].Thirst >= traveler.Thirst);
    }

    [Fact]
    public void AReportedWellDoesNotRevealItsDistantLossAndMustBeCheckedOnArrival()
    {
        var trail = Enumerable.Range(0, 45).Reverse().Select(i => Beach with { X = Beach.X + i }).ToArray();
        var origin = trail[0];
        var pole = new CampPole(0, origin, 11);
        var granary = new Camp(origin, 0, 10, 203, 12, 168)
        {
            Shelter = new(origin, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 11), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 12)]),
            Granary = new(0, 13, pole, [])
        };
        var source = CampAt(Beach, new(0, 120) { Stage = Well.Maintained, ChangedAt = 180 }, uses: 1);
        var start = Start(203, granary, source);
        var scout = start.People[0] with
        {
            At = origin,
            Home = origin,
            Trail = trail,
            KnownWells = [Beach],
            Memory = [new(0, 4, 203), new(1, 4, 190)]
        };
        start = start with
        {
            People = [scout],
            Shelters = [new(origin, [], 0, false, [])],
            Patches = [new(0, "At the granary", origin, 4, 4, 12), new(1, "On the shore", Beach, 4, 4, 12)]
        };
        var watered = Resume(start);
        var gone = Resume(start with { Camps = [granary, source with { Well = null }] });
        watered.Advance();
        gone.Advance();
        var report = Assert.IsType<LandReport>(watered.Observe().Camps![0].Proposal);
        Assert.Equal(Beach, report.Course[^1]);
        var dryReport = Assert.IsType<LandReport>(gone.Observe().Camps![0].Proposal);
        Assert.Equal(report with { Course = dryReport.Course }, dryReport);
        Assert.Equal(report.Course, dryReport.Course.AsEnumerable());
        Assert.Equal(
            watered.ReadJournal().Events.Single(e => e.Code == Act.ReportedLand),
            gone.ReadJournal().Events.Single(e => e.Code == Act.ReportedLand));

        var expired = Resume(start with
        {
            Camps = [granary],
            People = [scout with { WaterHoles = [new(Beach, 204)] }]
        });
        expired.Advance();
        Assert.DoesNotContain(expired.ReadJournal().Events, e => e.Code == Act.ReportedLand);

        var road = gone.Observe();
        var arriving = Enumerable.Range(0, 3).Select(id => scout with
        {
            Id = id,
            Name = $"Founder {id}",
            At = Beach,
            Thirst = 18,
            KnownWells = id == 0 ? scout.KnownWells : default,
            Trek = new(204, origin, 0, null, null, 2)
            {
                FromCamp = true,
                March = new(report.Course.Count, 0, id == 0 ? report : null, id == 0 ? [0, 1, 2] : null)
            }
        }).ToArray();
        var checking = Resume(road with
        {
            Tick = 205,
            People = arriving,
            Shelters = [start.Shelters![0], start.Shelters[0], start.Shelters[0]]
        });
        checking.Advance();
        var arrived = checking.Observe();
        Assert.DoesNotContain(arrived.Events, e => e.Tick == arrived.Tick && e.Code is Act.Drank or Act.FoundedTown);
        Assert.All(arrived.People.Take(3), p => Assert.Null(p.Base));
        Assert.Contains(arrived.Events, e => e.Tick == arrived.Tick && e.Code == Act.LostWater && e.CampSite == Beach);
    }

    [Fact]
    public void LiningWithAStandingStemFirstRequiresDiscoveringAWedge()
    {
        var land = new Frontier(1422, true, true);
        var site = Enumerable.Range(31, 60).Select(x => new Cell(x, -20)).First(c =>
            land.HasTimber(c) && land.Sample(c.X, c.Y, 32) < 128 &&
            (land.Shore(c) is not { } water || !Frontier.Fresh(water.Code)) &&
            land.Neighbors(c).Prepend(c).All(s => land.Terrain(s) != 'b'));
        var start = Start(8, CampAt(site, new(0, 2) { Stage = Well.Hole, StoneAt = 7 }, uses: 1));
        var builder = start.People[0] with
        {
            At = site,
            Home = site,
            Trail = [site],
            Base = new(site, 0, 3),
            Lesson = new(3, null),
            WedgeAt = null
        };
        var world = Resume(start with { People = [builder], Shelters = [land.Bed(site)] });
        world.Advance();
        var learning = world.Observe();
        Assert.Contains(learning.Events, e => e.Code == Act.Discover && e.PersonId == builder.Id && e.Tick == learning.Tick);
        Assert.Equal(learning.Tick, learning.People[0].WedgeAt);
        Assert.Equal(Well.Hole, Assert.Single(learning.Camps!).Well!.Stage);
        Assert.Empty(learning.Fellings!);
        world.Advance();
        var built = world.Observe();
        Assert.Equal(Well.Lined, Assert.Single(built.Camps!).Well!.Stage);
        var cut = Assert.Single(built.Fellings!);
        Assert.Equal(built.Tick, cut.Tick);
        Assert.Contains(built.Events, e => e.Code == Act.LinedWell && e.Tree == cut.Site && e.PersonId == cut.PersonId);
    }

    [Fact]
    public void LosingAFarmMakesItsGroundAvailableToDigAgain()
    {
        var farm = new Camp(Inland, 0, 2, 8, 3, 72)
        {
            Shelter = new(Inland, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 3), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 4)]),
            Commons = new(0, 5),
            Farmland = [new(Beach, 0, 0, 6, 30)]
        };
        var start = Start(8, farm);
        var digger = start.People[0] with { Thirst = 78 };
        var planted = Resume(start with { People = [digger] });
        planted.Advance();
        var passed = planted.Observe();
        Assert.DoesNotContain(passed.Events, e => e.Code is Act.DugWell or Act.DryWell);
        var later = Resume(passed with
        {
            People = [passed.People[0] with { At = Beach }],
            Shelters = [passed.Shelters![0]],
            Camps = [farm with { Farmland = null }]
        });
        later.Advance();
        Assert.Contains(later.ReadJournal().Events, e => e.Code == Act.DugWell && e.CampSite == Beach);
    }

    [Theory]
    [InlineData(RuleSet.CaravanReturns)]
    [InlineData(RuleSet.WaterSearch)]
    public void WaterSearchKeepsWalkingUntilItSeesAndReachesAWell(RuleSet rules)
    {
        var source = Beach with { X = Beach.X + 4 };
        var start = Start(8, CampAt(source, new(0, 2) { Stage = Well.Hole }));
        var walker = start.People[0] with { Home = Beach, Trail = [Beach], Thirst = 48 };
        var world = Resume(start with
        {
            Rules = rules.Label(),
            People = [walker],
            Shelters = [new(Beach, [], 0, false, [])]
        });
        world.Advance();
        Assert.Equal(Inland, world.Observe().People[0].At);
        var parallel = Resume(world.Observe(), 4);

        DeepState.SameAhead(world, parallel, 4);
        var after = world.Observe();
        if (rules == RuleSet.CaravanReturns)
        {
            Assert.Equal(Inland, after.People[0].At);
            Assert.DoesNotContain(after.Events, e => e.Code is Act.FoundWater or Act.Drank);
        }
        else
        {
            Assert.Equal(source, after.People[0].At);
            Assert.Equal(0, after.People[0].Thirst);
            var discovery = Assert.Single(after.Events, e => e.Code == Act.FoundWater);
            Assert.Equal(source, discovery.CampSite);
            Assert.True(discovery.Tick < Assert.Single(after.Events, e => e.Code == Act.Drank).Tick);
        }
    }

    [Fact]
    public void ABoxedInWaterSearchDoesNotPretendTheWalkerIsTooHungryToMove()
    {
        var land = new Frontier(1422, true, true);
        var site = new Cell(Beach.X - 100, Beach.Y);
        Assert.All(land.Neighbors(site), next => Assert.True(land.Terrain(next) is 'o' or 'O'));
        var start = Start(8);
        var walker = start.People[0] with { At = site, Home = site, Trail = [site], Thirst = 72 };
        var world = Resume(start with
        {
            Rules = RuleSet.WaterSearch.Label(),
            People = [walker],
            Shelters = [new(site, [], 0, false, [])]
        });
        for (int i = 0; i < 6; i++) world.Advance();
        var after = world.Observe();
        Assert.Equal(site, after.People[0].At);
        Assert.Equal(Act.SeekWater, after.People[0].Goal.Code);
        Assert.DoesNotContain(after.Events, e => e.Code is Act.OutOfLeads or Act.Drank);
    }

    [Theory]
    [InlineData(RuleSet.CaravanReturns, 0, false)]
    [InlineData(RuleSet.WaterSearch, -1, false)]
    [InlineData(RuleSet.WaterSearch, 0, true)]
    public void EmergencyDiggingStartsOnTheHourAChildTurnsTwelve(RuleSet rules, int relativeAge, bool digs)
    {
        var start = Start(World.IndependentAge + relativeAge);
        var parent = start.People[0] with { Goal = new(Act.Died, "Before this fixture.", 1) };
        var young = start.People[0] with { Id = 1, BornAt = 1, ParentId = 0, Thirst = 75 };
        var world = Resume(start with
        {
            Rules = rules.Label(),
            People = [parent, young],
            Shelters = [start.Shelters![0], start.Shelters[0]]
        });
        world.Advance();
        var after = world.Observe();
        if (digs)
        {
            Assert.Equal(Act.DugWell, after.People[1].Goal.Code);
            Assert.Equal(1, Assert.Single(after.Camps!).Well!.DiggerId);
            world.Advance();
            Assert.Equal(Act.Drank, world.Observe().People[1].Goal.Code);
        }
        else
        {
            Assert.Empty(after.Camps!);
            Assert.Equal(relativeAge < 0 ? Act.WithoutCare : Act.SeekWater, after.People[1].Goal.Code);
        }
    }

    [Fact]
    public void WellsContinueToAgeAfterTheLastResidentDies()
    {
        const int before = 337;
        var empty = Start(before,
            CampAt(Beach, new(0, 218) { Stage = Well.Hole }),
            CampAt(Inland, new(0, 1) { Stage = Well.Maintained, ChangedAt = 2 }, uses: 1));
        var world = Resume(empty with { People = [empty.People[0] with { Goal = new(Act.Died, "Last resident.", before) }] });
        world.Advance();
        var silted = world.Observe();
        Assert.Equal(before, silted.ExtinctAt);
        Assert.Equal(Well.Silted, Assert.Single(silted.Camps!).Well!.Stage);
        Assert.Contains(silted.Events, e => e.Code == Act.CollapsedWell && e.CampSite == Beach);
        for (int i = 0; i < 7 * 24; i++) world.Advance();
        var after = world.Observe();
        Assert.Equal(Inland, Assert.Single(after.Camps!).Site);
        Assert.Null(after.Camps![0].Well);
        Assert.Contains(after.Events, e => e.Code == Act.CollapsedWell && e.CampSite == Inland);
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
