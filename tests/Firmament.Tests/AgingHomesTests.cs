using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class AgingHomesTests
{
    private const int Year = Frontier.HoursPerYear;

    // Let the builder spend a real pole so the work pass sets the lifetime.
    private static Snapshot Cover(RuleSet rules = RuleSet.AgingHomes, int years = 3)
    {
        var start = CampAt(rules);
        var camp = start.Camps![0];
        var bed = camp.Shelter!;
        var builder = start.People[0] with
        {
            Goal = new(Act.AtCamp, "At the bed.", start.Tick),
            Lesson = new(2, null),
            LastPotFiredAt = null,
            BornAt = -45 * Year,
            Hunger = 5
        };
        var open = bed with
        {
            Parts = [bed.Parts[0]],
            Dwelling = new(new(0, camp.Site, 500), years >= 2 ? new(0, 510, null) : null,
                years == 3 ? new(0, 520, null) : null)
        };
        var built = Next(start with
        {
            People = [builder],
            Shelters = [bed with { Parts = [] }],
            Camps = [camp with { Shelter = open, Reserve = null, Herd = new(2, 0, 0, 527, 527, null) }],
            Patches = [start.Patches[0] with { Portions = 1 }]
        });
        Assert.Equal(Act.Renewed, built.People[0].Goal.Code);
        return built;
    }

    private static Snapshot Vacant(Snapshot built) => built with
    {
        Tick = built.Tick + 1,
        People = [built.People[0] with { Base = null, Goal = new(Act.Died, "Died.", built.Tick + 1) }]
    };

    private static Snapshot At(Snapshot state, int hour) => Next(state with { Tick = hour - 1 });

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void OnlyTheOldRulesBuryAFinishedHouseAfterOneSeason()
    {
        var old = Cover(RuleSet.DurableHomes);
        var current = Cover();
        var hour = old.Tick + Year / 4;
        var ruin = At(Vacant(old), hour).Camps![0];
        Assert.True(ruin.IsRuin(hour));
        Assert.Equal(3, ruin.Debris!.Pieces);
        var house = At(Vacant(current), hour).Camps![0];
        Assert.False(house.IsRuin(hour));
        Assert.True(house.Shelter!.Covered);
        Assert.NotNull(house.Shelter.Dwelling!.Door);
        Assert.Null(house.Debris);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(3, 5)]
    public void CoveringWallsAndFrameFailSeparatelyWithoutSalvagingTheDoor(int years, int frameYears)
    {
        var built = Cover(years: years);
        var camp = built.Camps![0];
        var roofAt = built.Tick + years * Year;
        var wallAt = roofAt + Year;
        var frameAt = built.Tick + frameYears * Year;
        Assert.Equal(frameYears * Year, camp.DecayHours);
        var world = Resume(Vacant(built));
        var before = At(world, roofAt - 1);
        Assert.True(before.Camps![0].Shelter!.Covered);
        var open = At(world, roofAt);
        Assert.False(open.Camps![0].Shelter!.Covered);
        Assert.Equal(camp.Shelter!.Dwelling, open.Camps[0].Shelter!.Dwelling);
        var exposed = At(world, wallAt - 1);
        Assert.True(exposed.Camps![0].Shelter!.Walled);
        var frame = At(world, wallAt);
        var bed = frame.Camps![0].Shelter!;
        Assert.False(bed.Walled);
        Assert.Null(bed.Dwelling?.Door);
        Assert.Equal(camp.Shelter.Dwelling!.Brace, bed.Dwelling?.Brace);
        Assert.Equal(camp.Shelter.Parts[0], Assert.Single(bed.Parts));
        Assert.Null(frame.Camps[0].Debris);
        var last = At(world, frameAt - 1);
        Assert.False(last.Camps![0].IsRuin(last.Tick));
        var collapsed = At(world, frameAt);
        var ruin = collapsed.Camps![0];
        Assert.True(ruin.IsRuin(frameAt));
        Assert.Empty(ruin.Shelter!.Parts);
        Assert.Null(ruin.Shelter.Dwelling);
        Assert.Equal(new FallenTimber(frameAt, years == 1 ? 1 : 2, bed.Parts[0]), ruin.Debris);
        Assert.Equal(bed.Branches, ruin.Shelter.Branches);
        var later = At(world, frameAt + 1);
        Assert.Equal(ruin.Debris, later.Camps![0].Debris);
        Assert.Equal([(roofAt, Act.RoofDecayed), (wallAt, Act.WallsDecayed), (frameAt, Act.FallenFrame)],
            later.Events.Where(e => e.CampSite == camp.Site && e.Code is Act.RoofDecayed or Act.WallsDecayed or Act.FallenFrame)
                .Select(e => (e.Tick, e.Code)));
        if (years == 3)
        {
            var returned = Next(later with { People = built.People, Camps = [ruin with { Well = new(0, 510) }] });
            Assert.Equal(Act.ClearedRuin, returned.People[0].Goal.Code);
            var cleared = returned.Camps![0];
            Assert.Null(cleared.Debris);
            Assert.Equal(ruin.Debris, cleared.LastClearance!.Ruin);
            Assert.Equal(bed.Branches + 2, cleared.Shelter!.Branches);
            Assert.True(cleared.DecayHours is 48 or 72 or 120);
        }
    }

    [Fact]
    public void AReturningBuilderSpendsOnePoleAndKeepsTheExposedBeamAndBrace()
    {
        var built = Cover();
        var open = At(Vacant(built), built.Tick + 3 * Year);
        var frame = At(open, built.Tick + 4 * Year);
        var bed = frame.Camps![0].Shelter!;
        var pole = Assert.Single(frame.Camps[0].Woodpile!);
        var repaired = Next(frame with { People = built.People });
        var camp = repaired.Camps![0];
        Assert.Equal(Act.Renewed, repaired.People[0].Goal.Code);
        Assert.Equal(repaired.Tick, camp.LastUsed);
        Assert.Null(camp.Woodpile);
        Assert.Null(camp.Debris);
        Assert.Equal(bed.Parts[0], camp.Shelter!.Parts[0]);
        Assert.Equal(bed.Dwelling!.Brace, camp.Shelter.Dwelling!.Brace);
        Assert.Equal(pole, camp.Shelter.Parts[^1].Pole);
        Assert.True(At(Vacant(repaired), built.Tick + 5 * Year).Camps![0].Shelter!.Covered);
    }

    [Fact]
    public void AStoneRingStillExpiresWithoutLeavingTimber()
    {
        var start = Vacant(CampAt(RuleSet.AgingHomes));
        var camp = start.Camps![0];
        var ring = camp with { DecayHours = 48, Shelter = camp.Shelter! with { Parts = [] }, Reserve = null, Woodpile = null };
        var last = At(start with { Camps = [ring] }, ring.LastUsed + 47);
        Assert.False(last.Camps![0].IsRuin(last.Tick));
        var expired = Next(last);
        Assert.True(expired.Camps![0].IsRuin(expired.Tick));
        Assert.Null(expired.Camps[0].Debris);
        Assert.DoesNotContain(expired.Events, e => e.Code == Act.FallenFrame);
    }

    [Fact]
    public void APrivateHouseWaitsForItsLastClaimantAndLeavesTheFooting()
    {
        var built = Cover();
        var start = Vacant(built);
        var house = built.Camps![0].Shelter!;
        var plan = new HomePlan(HomeMethod.Build, 0, 10, Corner.NE, Corner.SE, null, 8, "Build at home.",
            new(Corner.SE, Corner.SW, 0, 11, "Tamped earth", 1),
            new(Corner.SE, Corner.SW, 0, 12, "Rammed earth", 1),
            new(Corner.NE, Corner.SE, 0, 13, "Open passage", 1));
        var bed = house with { Plan = plan, Parts = [house.Parts[0]], Dwelling = house.Dwelling! with { Mud = null } };
        var heir = built.People[0] with
        {
            Id = 1,
            Claim = new(0, 0, 540),
            Base = null,
            Hunger = World.Hungry,
            Home = new(house.Site.X + 1, house.Site.Y)
        };
        var occupied = start with
        {
            Camps = [],
            Shelters = [bed, new(heir.Home, [], 0, false, [])],
            People = [start.People[0], heir]
        };
        Assert.True(At(occupied, start.Tick + 5 * Year).Shelters![0].Walled);
        const int death = 600;
        var vacant = occupied with { Tick = death, People = [start.People[0], heir with { Goal = new(Act.Died, "Died.", death) }] };
        var world = Resume(vacant);
        var before = At(world, death + 4 * Year - 1);
        Assert.True(before.Shelters![0].Walled);
        var frame = At(world, death + 4 * Year);
        Assert.Null(frame.Shelters![0].Plan!.Wall);
        Assert.Null(frame.Shelters[0].Plan!.Opening);
        Assert.Null(frame.Shelters[0].Dwelling!.Door);
        var fallen = At(world, death + 5 * Year);
        var plot = fallen.Shelters![0];
        Assert.Empty(plot.Parts);
        Assert.Equal(plan.Foundation, plot.Plan!.Foundation);
        Assert.Equal(bed.Branches + 2, plot.Branches);
        Assert.Equal(plot.Branches, At(world, fallen.Tick + 1).Shelters![0].Branches);
        Assert.Single(fallen.Events, e => e.Code == Act.FallenFrame && e.CampSite == null);
    }

    [Fact]
    public void SettlingOverseasReleasesAnInheritedPlotOnTheSameHourAcrossReopening()
    {
        const int hour = 1800;
        var start = new World(1422, rules: RuleSet.AgingHomes).Observe();
        var launch = new Cell(3850, -1983);
        var port = new Cell(3881, -1983);
        var ship = new SeaCrossing(hour - 40, 0, 1, launch, 0, launch, new(0, hour - 40), LandedAt: hour - 2);
        Person Sailor(int id) => start.People[id] with
        {
            At = port,
            Home = new(launch.X - id, launch.Y + id - 1),
            Trail = [launch],
            ParentId = null,
            Hunger = 5,
            Memory = [],
            Crossing = ship,
            Goal = new(Act.SurveyedSite, "Surveyed the shore.", hour),
            Claim = id == 0 ? new(2, 2, 160) : null
        };
        var owner = start.People[2] with { Home = launch, At = launch, Goal = new(Act.Died, "Died.", 100) };
        var crew = new[] { Sailor(0), Sailor(1), owner };
        ShelterPlot Bed(Cell site) => new(site, [Corner.NW, Corner.NE], 2, false, []);
        var inherited = Bed(launch) with
        {
            Parts = [new(PartKind.Beam, Corner.NW, Corner.NE, 2, 50)],
            Dwelling = new(Mud: new(2, launch, 70))
        };
        var world = Resume(start with
        {
            Tick = hour,
            People = crew,
            Shelters = [Bed(crew[0].Home), Bed(crew[1].Home), inherited],
            Patches = [new(0, "Pears", port, 6, 6, 12)],
            Camps = [new(port, 0, hour - 1, hour - 1, 0, 72) { Well = new(0, hour - 1), Shelter = Bed(port) }],
            Fire = new(0, 3, 7, 2),
            Events = []
        });
        world.Advance();
        var landed = world.Observe();
        Assert.Null(landed.People[0].Claim);
        Assert.Equal(port, landed.People[0].Base!.Site);
        Assert.Equal(landed.Tick, landed.Shelters![2].ClaimReleasedAt);
        var reopened = Resume(landed);
        DeepState.SameAhead(world, reopened, 1);
        Assert.True(reopened.Observe().Shelters![2].Walled);
        var due = landed.Tick + 2 * Year;
        Assert.True(At(landed, due - 1).Shelters![2].Walled);
        Assert.False(At(landed, due).Shelters![2].Walled);
    }

    [Fact]
    public void ReplayFromBeforeRoofWearKeepsTheOrderedIncidents()
    {
        var world = DeepState.Control(2339, RuleSet.AgingHomes, 686);
        var resumed = World.Restore(world.Observe());
        DeepState.SameAhead(world, resumed, 7);
        var after = world.Observe();
        var first = Assert.Single(after.Events, e => e.Tick == 687 && e.Code == Act.RoofDecayed);
        Assert.Equal(new Cell(-30918, -5704), first.CampSite);
        var builders = after.Events.Where(e => e.Tick == 693 && e.Code == Act.RoofDecayed).Select(e => e.PersonId);
        Assert.Equal([19, 98, 103], builders.Take(3));
        var past = World.Revisit(after, 687, TestContext.Current.CancellationToken);
        Assert.Equal(first, Assert.Single(past.Events, e => e.Code == Act.RoofDecayed));
    }
}
