using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class SowingTests
{
    private const RuleSet Rules = RuleSet.SowingDiscovery;
    private static readonly CampPortion Expiring = new(0, new(0, 17, 17));
    private static readonly CampPortion[] Surplus = [new(0, new(0, 61, 61)), new(0, new(0, 62, 62))];

    private static Snapshot Shelf(int adults = 1)
    {
        var state = CampAt(Rules);
        var camp = state.Camps![0] with { LastUsed = 64, Reserve = null, Woodpile = null };
        var resident = state.People[0] with
        {
            LastPotFiredAt = null,
            Hunger = 0,
            Memory = [new(0, 1, 64)],
            Goal = new(Act.AtCamp, "At the shelf.", 64),
            Pursuit = new(Ambition.Build, 0)
        };
        return state with
        {
            Tick = 64,
            Camps = [camp],
            People = [.. Enumerable.Range(0, adults).Select(id => resident with { Id = id, Name = $"Resident {id}" })],
            Shelters = [.. Enumerable.Repeat(camp.Shelter!, adults)],
            Patches = [state.Patches[0] with { Capacity = 1, Portions = 1 }]
        };
    }

    private static void Weather(Snapshot state, WeatherKind weather)
    {
        var grid = state.Ecology!;
        int index = grid.Index(state.Camps![0].Site);
        grid.Regions[index] = grid.Regions[index] with { Weather = weather };
    }

    private static SowingSkill Find(Cell site) => new(site, 16, new(0, 10, 12));

    [Fact]
    public void TheLastRainStartsTheClockAndOneResidentSpendsTheCampHour()
    {
        var start = Shelf(2);
        var camp = start.Camps![0];
        start.Camps[0] = camp with { Reserve = [Expiring, Expiring] };
        Weather(start, WeatherKind.Storm);
        var rot = Next(start);
        Assert.Equal(2, rot.Events.Count(e => e.Code == Act.CampLoss));
        Assert.Null(rot.Camps![0].Reserve);
        Assert.Equal(new SeedHeap(0, 65, 65), rot.Camps[0].SeedHeap);
        var lastRain = Next(rot);
        Assert.Equal(new SeedHeap(0, 65, 66), lastRain.Camps![0].SeedHeap);
        Weather(lastRain, WeatherKind.Clear);
        var early = Next(Next(Next(lastRain)));
        Assert.All(early.People, p => Assert.Null(p.Sowing));
        var before = early.Camps![0];
        // Another loss cannot replace the wet seed or cancel the discovery.
        early.Camps[0] = before with { Reserve = [new(0, new(0, 22, 22)), .. Surplus] };
        var vote = Next(early);
        Assert.All(vote.People, p => Assert.Equal(Act.Voted, p.Goal.Code));
        Assert.Equal(lastRain.Camps[0].SeedHeap, vote.Camps![0].SeedHeap);
        var found = Next(vote);
        var entry = Assert.Single(ValleyClock.CampEvents(found, camp.Site, 71), e => e.Code == Act.FoundSeedling);
        Assert.Equal((0, 71), (entry.PersonId, entry.Tick));
        Assert.Contains("65", entry.Detail);
        Assert.Contains("66", entry.Detail);
        Assert.Equal(new SowingSkill(camp.Site, 71, new(0, 65, 66)), found.People[0].Sowing);
        Assert.Null(found.People[1].Sowing);
        Assert.Null(found.People[0].Farming);
        Assert.Null(found.Camps![0].SeedHeap);
        Assert.Equal(vote.Camps[0].Uses + 1, found.Camps[0].Uses);
        Assert.Equal(Surplus, found.Camps[0].Reserve);
        Assert.Equal(vote.People[0].Fatigue + 2, found.People[0].Fatigue);
        var tally = Next(found);
        Assert.Equal(Act.MarkedTally, tally.People[0].Goal.Code);
        var planted = Next(tally);
        Assert.Equal(Act.Sowed, planted.People[0].Goal.Code);
        Assert.Contains("sprout I found at hour 71", planted.People[0].Goal.Reason);
    }

    [Fact]
    public void OnlyViableShelfFruitCanStartAHeap()
    {
        var state = Shelf();
        var camp = state.Camps![0];
        var pole = new CampPole(0, camp.Site, 6);
        var stored = state with { Camps = [camp with { Reserve = [Expiring] }] };
        var dry = Next(stored);
        Assert.Equal(new SeedHeap(0, 65), dry.Camps![0].SeedHeap);
        Assert.Null(dry.People[0].Sowing);
        Assert.Null(Next(stored with { Rules = RuleSet.RememberedTimber.Label() }).Camps![0].SeedHeap);
        Assert.Null(Next(state with { Camps = [camp with { Granary = new(0, 9, pole, [Expiring]) }] }).Camps![0].SeedHeap);
        Assert.Null(Next(stored with { Patches = [state.Patches[0] with { RegrowHours = 0 }] }).Camps![0].SeedHeap);
        var open = camp.Shelter! with { Parts = camp.Shelter!.Parts[..^1] };
        Assert.Null(Next(stored with { Camps = [stored.Camps![0] with { Shelter = open }] }).Camps![0].SeedHeap);

        const int hour = 400;
        var portion = new CampPortion(0, new(0, 65, 65) { DriedAt = 66, MillerId = 0 });
        var pot = new ClayPot(0, camp.Site, 9, 12, pole, 68, new(0, new(0, 65, 65)));
        var aged = camp with { LastUsed = hour, Reserve = [portion], Pot = pot };
        var lost = Next(state with { Tick = hour, Camps = [aged] });
        Assert.Contains(lost.Events, e => e.Code == Act.CampLoss);
        Assert.Contains(lost.Events, e => e.Code == Act.BrokePot);
        Assert.Null(lost.Camps![0].SeedHeap);
    }

    [Fact]
    public void AStormCannotStartAHeapOnUnplantableGround()
    {
        var state = Shelf();
        var site = new Cell(8, 5);
        var bed = state.Camps![0].Shelter! with { Site = site };
        var camp = state.Camps[0] with { Site = site, Shelter = bed, Reserve = [Expiring] };
        var resident = state.People[0] with { Home = site, At = site, Trail = [site], Base = new(site, 0, 4) };
        var vale = state with
        {
            Camps = [camp],
            People = [resident],
            Shelters = [bed],
            Patches = [state.Patches[0] with { Site = site }]
        };
        Weather(vale, WeatherKind.Storm);
        var after = Next(vale);
        Assert.Contains(after.Events, e => e.Code == Act.CampLoss);
        Assert.Null(after.Camps![0].SeedHeap);
    }

    [Fact]
    public void DryAndWetHeapsHaveDifferentDeadlinesAndWinterEndsBoth()
    {
        var state = Shelf();
        var camp = state.Camps![0];
        Snapshot With(SeedHeap heap) => state with { Camps = [camp with { SeedHeap = heap }] };
        Weather(state, WeatherKind.Storm);
        Assert.Equal(65, Next(With(new(0, 17))).Camps![0].SeedHeap?.WetAt);
        Assert.Null(Next(With(new(0, 16))).Camps![0].SeedHeap);
        Weather(state, WeatherKind.Clear);
        Assert.NotNull(Next(With(new(0, 15, 48))).People[0].Sowing);
        var late = Next(With(new(0, 15, 47)));
        Assert.Null(late.Camps![0].SeedHeap);
        Assert.Null(late.People[0].Sowing);
        var frost = Next(state with { Tick = 503, Camps = [camp with { LastUsed = 503, SeedHeap = new(0, 494, 499) }] });
        Assert.Null(frost.Camps![0].SeedHeap);
        Assert.Null(frost.People[0].Sowing);
        var ruin = Next(state with { Camps = [camp with { DecayHours = 1, SeedHeap = new(0, 50, 60) }] });
        Assert.Null(ruin.Camps![0].SeedHeap);
        Assert.Null(ruin.People[0].Sowing);
    }

    [Fact]
    public void AVisitorOrAnOccupiedResidentCannotDiscoverForTheHousehold()
    {
        var state = Shelf(2);
        var camp = state.Camps![0] with { SeedHeap = new(0, 51, 61) };
        var visitor = state.People[0] with { Base = null };
        var hungry = state.People[1] with { Hunger = World.Hungry };
        var missed = Next(state with { Camps = [camp], People = [visitor, hungry] });
        Assert.All(missed.People, p => Assert.Null(p.Sowing));
        Assert.Equal(camp.SeedHeap, missed.Camps![0].SeedHeap);
    }

    [Fact]
    public void APreviousHarvestAndOnesOwnTendedRowAreNeededForALocalLesson()
    {
        var state = Shelf(3);
        var camp = state.Camps![0];
        var row = new FieldPlot(0, 0, 57, 81, 2) { TendedAt = 61 };
        var teacher = state.People[0] with { Sowing = Find(camp.Site), Farming = new(1, 24, false) };
        Snapshot Try(Person grower, FieldPlot field) => Next(state with
        {
            Camps = [camp with { Field = field }],
            People = [grower, state.People[1], state.People[2]]
        });
        Assert.Null(Try(teacher with { Farming = new(0, null, true) }, row).People[1].Sowing);
        Assert.Null(Try(teacher, row with { TendedAt = null }).People[1].Sowing);
        var neighbor = state.People[2] with { Sowing = Find(camp.Site) };
        var otherRow = Next(state with
        {
            Camps = [camp with { Field = row with { GrowerId = neighbor.Id } }],
            People = [teacher, state.People[1], neighbor]
        });
        Assert.Null(otherRow.People[1].Sowing);

        var lesson = Try(teacher, row);
        Assert.Equal(Act.TaughtSowing, lesson.People[0].Goal.Code);
        Assert.Equal(Act.LearnedSowing, lesson.People[1].Goal.Code);
        Assert.Equal(new SowingLesson(0, 24, 57, 61), lesson.People[1].Sowing?.Lesson);
        Assert.Equal(2, lesson.People[0].Fatigue);
        Assert.Equal(2, lesson.People[1].Fatigue);
        Assert.Null(lesson.People[2].Sowing);
        Assert.Equal(camp.Uses + 1, lesson.Camps![0].Uses);
        Assert.Equal(row, lesson.Camps[0].Field);
        var seed = new SeedLot(0, 0, 24, 53);
        var pupil = Next(lesson with
        {
            Camps = [lesson.Camps[0] with { Field = null, TwinSeed = seed }],
            People = [lesson.People[0] with { Fatigue = 25 }, lesson.People[1], lesson.People[2]]
        });
        Assert.Equal(Act.Replanted, pupil.People[1].Goal.Code);
        Assert.Contains($"{teacher.Name} showed me how at hour 65", pupil.People[1].Goal.Reason);
    }

    [Fact]
    public void ADeathLeavesEvidenceButNoInheritedSkillAndANewSproutCanRestoreIt()
    {
        var state = Shelf(2);
        var camp = state.Camps![0];
        var elder = state.People[0] with { BornAt = -90 * Frontier.HoursPerYear, Sowing = Find(camp.Site) };
        var survivor = state.People[1];
        var lost = Next(state with { People = [elder, survivor] });
        Assert.True(lost.People[0].Dead);
        Assert.Equal(elder.Sowing, lost.People[0].Sowing);
        Assert.Null(lost.People[1].Sowing);
        Assert.Single(lost.Events, e => e.Code == Act.LostSowing && e.CampSite == camp.Site);
        var revived = Next(lost with { Camps = [lost.Camps![0] with { SeedHeap = new(0, 53, 62) }] });
        Assert.Equal(Act.FoundSeedling, revived.People[1].Goal.Code);
        var kept = Next(state with { People = [elder, survivor with { Sowing = Find(camp.Site) }] });
        Assert.DoesNotContain(kept.Events, e => e.Code == Act.LostSowing);
        var away = Next(state with { People = [elder with { Base = null }, survivor] });
        Assert.DoesNotContain(away.Events, e => e.Code == Act.LostSowing);
    }

    [Fact]
    public void FamiliarityWithFarmingIsNotPermissionToPlantButAnyoneCanEat()
    {
        var state = Shelf(2);
        var resident = state.People[0] with { Farming = new(2, 25, false) };
        var camp = state.Camps![0] with { Reserve = Surplus };
        // The resident can reach a previous grower's saved seed without knowing how to plant it.
        var grower = state.People[1] with { Base = null, Goal = new(Act.Died, "Died of old age.", 60) };
        Snapshot Try(Camp site, RuleSet rules) => Next(state with
        {
            Rules = rules.Label(),
            Camps = [site],
            People = [resident, rules.HasSowingDiscovery ? grower with { Sowing = Find(camp.Site) } : grower]
        });
        var seed = new SeedLot(1, 0, 25, 56);
        var cover = camp with { Soil = new(1, new(0, 49), 55), Reserve = [.. Surplus, new(0, new(0, 63, 63))] };
        var town = camp with { Commons = new(0, 30) };
        foreach (var (site, action) in new[] { (camp, Act.Sowed), (camp with { TwinSeed = seed }, Act.Replanted),
            (cover, Act.SowedClover), (town, Act.SowedField) })
        {
            var old = Try(site, RuleSet.RememberedTimber);
            Assert.Equal(action, old.People[0].Goal.Code);
            Assert.DoesNotContain("\"Sowing\":", JsonSerializer.Serialize(old.People[0]));
            var next = Try(site, Rules);
            Assert.DoesNotContain(next.Events, e => e.Code is Act.Sowed or Act.Replanted or Act.SowedClover or Act.SowedField);
        }
        var ripe = new FieldPlot(1, 0, 35, 59, 2) { TendedAt = 40, Portions = 2 };
        var meal = Next(state with
        {
            Camps = [camp with { Reserve = null, Field = ripe }],
            People = [resident with { Hunger = World.Hungry }, resident with { Id = 1, Sowing = Find(camp.Site) }]
        });
        Assert.Equal(Act.Harvested, meal.People[0].Goal.Code);
        Assert.Null(meal.People[0].Sowing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnUntrainedNavigatorCanSettleOnlyWhereTheCrewFindsFood(bool wildFruit)
    {
        var (world, _, fruit) = SeafaringTests.AtCoast(rules: Rules);
        var start = world.Observe();
        var port = new Cell(3881, -1983);
        var pears = new Patch(start.Patches.Length, "Wild pears", port, 3, 3, 24);
        var crew = start.People[..2];
        World.ReplayIndex.Resume(world, start with
        {
            People = crew,
            Shelters = start.Shelters![..2],
            Events = [],
            Fire = new(0, 1, 5, 0),
            Patches = wildFruit ? [.. start.Patches, pears] : start.Patches
        });
        world.Advance();
        var plan = world.Observe();
        Assert.Equal(1, plan.Patches[fruit].Portions);
        Assert.All(plan.People, sailor =>
        {
            Assert.NotNull(sailor.Crossing);
            Assert.DoesNotContain(sailor.Memory, m => m.PatchId == pears.Id);
        });
        for (int i = 0; i < 100 && world.Observe().People[0].Crossing != null; i++) world.Advance();
        var end = world.Observe();
        Assert.Equal(2, end.Events.Count(e => e.Code == Act.MadeLandfall));
        Assert.Equal(2, end.Events.Count(e => e.Code == Act.SeaMeal));
        Assert.DoesNotContain(end.Events, e => e.Code == Act.PlantedOrchard ||
            e.Detail.Contains("seed", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(end.Patches, patch => patch.Orchard != null);
        Assert.Equal(wildFruit ? 1 : 0, end.Events.Count(e => e.Code == Act.FoundedPort));
        foreach (var sailor in end.People)
        {
            Assert.Null(sailor.Crossing);
            Assert.Null(sailor.Sowing);
            if (wildFruit)
            {
                Assert.Equal(new CampBase(port, pears.Id, end.Tick), sailor.Base);
                Assert.Contains(sailor.Memory, m => m.PatchId == pears.Id && m.Tick == end.Tick);
            }
            else
            {
                Assert.Equal(Act.ReturnedShip, sailor.Goal.Code);
                Assert.Equal(crew[sailor.Id].At, sailor.At);
                Assert.Null(sailor.Base);
            }
        }
    }

    [Fact]
    public void ACaravanCanStillDrinkButCannotDigForAnImpossibleCrop()
    {
        var state = new World(1422, rules: Rules).Observe();
        var beach = new Cell(496, -2960);
        var home = new Cell(497, -2960);
        var food = new Provision(0, 10) { DriedAt = 11 };
        var walker = state.People[0] with
        {
            Home = home,
            At = beach,
            Trail = [home, beach],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Lesson = new(1, null),
            Memory = [],
            Trek = new(12, home, 0, null, null, 2) { Caravan = new("Looking for water.", [home, beach], [food]) }
        };
        Snapshot Walk(Person p) => Next(state with
        {
            Tick = 64,
            People = [p],
            Shelters = [state.Shelters![0]],
            Events = [],
            Fire = new(0, 3, 7, 2)
        });
        var passing = Walk(walker);
        Assert.DoesNotContain(passing.Events, e => e.Code is Act.DugWell or Act.PlantedOrchard);
        Assert.Equal(food, Assert.Single(passing.People[0].Trek!.Caravan!.Stores));
        var thirsty = Walk(walker with { Thirst = 20 });
        Assert.Equal(Act.DugWell, thirsty.People[0].Goal.Code);
        Assert.Equal(Act.Drank, Next(thirsty).People[0].Goal.Code);
        var grower = Walk(walker with { Sowing = Find(beach) });
        Assert.Equal(Act.DugWell, grower.People[0].Goal.Code);
        var planted = Next(Next(grower));
        Assert.Equal(Act.PlantedOrchard, planted.People[0].Goal.Code);
        Assert.Contains("sprout I found at hour 16", planted.People[0].Goal.Reason);
        Assert.Empty(planted.People[0].Trek!.Caravan!.Stores);
    }

    [Fact]
    public void EveryStandingCropAndSeedRequiresKnowledgeBeforeItsOwnSowingHour()
    {
        var state = Shelf();
        var camp = state.Camps![0];
        var grower = state.People[0] with { Sowing = Find(camp.Site), Farming = new(1, 24, false) };
        state = state with { People = [grower] };
        var town = Next(state with { Camps = [camp with { Commons = new(0, 30), Reserve = Surplus }] });
        var field = Assert.Single(town.Camps![0].Farmland!);
        var row = new FieldPlot(0, 0, 55, 79, 2) { TendedAt = 60 };
        var seed = new SeedLot(0, 0, 24, 53);
        Snapshot With(Camp home) => state with { Camps = [home] };
        var orchard = state with
        {
            Patches = [.. state.Patches, new(1, "Orchard", new(496, -2960), 0, 4, 12) { Orchard = new(0, 0, 55, 79) }]
        };

        void Check(Snapshot snapshot, int planted)
        {
            void Resume(Snapshot s) => World.ReplayIndex.Resume(new World(s.Seed, rules: s.Level), s);
            Resume(snapshot);
            var late = new SowingSkill(camp.Site, planted, new(0, planted - 6, planted - 4));
            foreach (var skill in new SowingSkill?[] { null, late })
            {
                var invalid = snapshot with { People = [grower with { Sowing = skill }, .. snapshot.People.Skip(1)] };
                var error = Assert.Throws<InvalidDataException>(() => Resume(invalid));
                Assert.Contains($"grower 0 at hour {planted}", error.Message);
            }
            Resume(snapshot with
            {
                Rules = RuleSet.RememberedTimber.Label(),
                People = [.. snapshot.People.Select(p => p with { Sowing = null })]
            });
        }

        Check(With(camp with { Field = row }), row.SownAt);
        Check(town, field.SownAt);
        Check(orchard, 55);
        Check(With(camp with { Soil = new(1, new(0, 48), Clover: new(0, 55)) }), 55);
        Check(With(camp with { TwinSeed = seed }), seed.SownAt);
        var replanted = Shelf(2);
        replanted.People[0] = grower;
        replanted.People[1] = replanted.People[1] with { Sowing = Find(camp.Site) };
        replanted.Camps![0] = camp with { Field = row with { GrowerId = 1, TwinSeed = seed } };
        Check(replanted, seed.SownAt);
    }

    [Fact]
    public void ALessonRequiresAnEarlierTeacherAliveAtTheLessonNotAtReopening()
    {
        var state = Shelf(2);
        var site = state.Camps![0].Site;
        var teacher = state.People[0] with { Sowing = Find(site), Farming = new(1, 24, false) };
        var pupil = state.People[1] with { Sowing = new(site, 62, Lesson: new(0, 24, 55, 59)) };
        void Resume(Person instructor) => World.ReplayIndex.Resume(new World(state.Seed, rules: Rules),
            state with { People = [instructor, pupil] });
        Resume(teacher with { Base = null, Goal = new(Act.Died, "Died after the lesson.", 63) });
        Assert.Throws<InvalidDataException>(() => Resume(teacher with { Id = 1 }));
        Assert.Throws<InvalidDataException>(() => Resume(teacher with { Sowing = null }));
        Assert.Throws<InvalidDataException>(() => Resume(teacher with { Sowing = new(site, 25, new(0, 19, 21)) }));
        Assert.Throws<InvalidDataException>(() => Resume(teacher with { Farming = new(1, 30, false) }));
        Assert.Throws<InvalidDataException>(() =>
            Resume(teacher with { Base = null, Goal = new(Act.Died, "Died before the lesson.", 61) }));
    }

    [Fact]
    public void ACheckpointRejectsImpossibleSourcesAndOldRulesRejectTheNewEvidence()
    {
        var state = Shelf();
        var camp = state.Camps![0];
        var p = state.People[0];
        var skill = Find(camp.Site);
        void Invalid(SowingSkill source) =>
            Assert.Throws<InvalidDataException>(() => Next(state with { People = [p with { Sowing = source }] }));
        Invalid(skill with { Tick = 65 });
        Invalid(skill with { Find = new(0, 15, 14) });
        Invalid(skill with { Find = new(0, 10, 14) });
        Invalid(skill with { Find = null, Lesson = new(0, 1, 8, 12) });
        Invalid(skill with { Site = new(0, 0) });
        Assert.Throws<InvalidDataException>(() => Next(state with { Camps = [camp with { SeedHeap = new(0, 10) }] }));
        Assert.Throws<InvalidDataException>(() => Next(state with
        {
            Rules = RuleSet.RememberedTimber.Label(),
            People = [p with { Sowing = skill }]
        }));
    }
}
