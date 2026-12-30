using System.Collections.Immutable;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoundingPartyTests
{
    // A walkable stretch between two actual riverbanks. Only the guide has
    // walked it. Others learn one step at a time, including the dependent.
    private static readonly Cell Source = new(15064, -7680);
    private static readonly Cell Destination = new(15022, -7680);
    private static readonly ImmutableList<int> Adults = [2, 0, 1];

    private static World AtGranary(RuleSet rules, bool longCourse = false)
    {
        var world = new World(2326, rules: rules);
        var start = world.Observe();
        var land = new Frontier(start.Seed, true, true);
        var course = Enumerable.Range(1, 42).Select(n => Source with { X = Source.X - n }).ToImmutableList();
        if (longCourse)
            course = Enumerable.Range(1, 58).Select(n => n % 2 == 0 ? Source : course[0]).Concat(course).ToImmutableList();
        var volunteers = start.People.Take(31).Select(p => p with
        {
            Home = Source,
            At = Source,
            Base = new(Source, 0, 10),
            Hunger = longCourse ? 38 : 0,
            Fatigue = 0,
            Thirst = 0,
            Memory = [new(0, 4, 200)],
            Goal = new(Act.AtCamp, "Looking for a family plot.", 200),
            NoPlotAt = 199,
            Lesson = new(10, null),
            Pursuit = new(Ambition.Build, 0),
            Trail = [Source]
        }).ToArray();
        var pole = new CampPole(0, Source, 140);
        Camp Store(Cell site, int first) => new(site, first, 10, 200, 100, 168)
        {
            Shelter = new(site, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, first, 12), new(PartKind.Roof, Corner.NW, Corner.NE, first, 13)]),
            Granary = new(first, 150, pole, Enumerable.Range(0, 12)
                .Select(n => new CampPortion(first, new(0, 160 + n, 160 + n) { DriedAt = 180 })).ToImmutableList())
        };
        var source = Store(Source, 0) with
        {
            Origin = new(new(15120, -7680), 1, 10, 0, null) { Founders = [0, 1, 2] },
            Proposal = new(0, 195, 1, 120, course),
            Freight = new(3, 110, 120),
            Woodpile = [pole, new(1, Source, 145)]
        };
        World.ReplayIndex.Resume(world, start with
        {
            Tick = 200,
            People = volunteers,
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = volunteers.Select(p => land.Bed(p.Home)).ToArray(),
            Camps = [source, Store(Source with { X = Source.X + 1 }, 10), Store(Source with { X = Source.X - 1 }, 20)],
            Patches = [new(0, "Southern pears", Source, 4, 4, 12), new(1, "Western pears", Destination, 6, 6, 12)]
        });
        return world;
    }

    [Theory]
    [InlineData(RuleSet.Towns)]
    [InlineData(RuleSet.FoundingReserves)]
    public void AnEstablishedBranchCanPoolThreeGranariesForThirtyNewFounders(RuleSet rules)
    {
        var world = AtGranary(rules);
        world.Advance();
        var leaving = world.Observe();
        Assert.Equal(30, leaving.People.Count(p => p.Trek?.March != null));
        Assert.Null(leaving.People[0].Trek);
        Assert.Equal(6, leaving.Camps!.Sum(c => c.Granary!.Stock.Count));
        Assert.All(leaving.Camps!, c => Assert.NotEmpty(c.Granary!.Stock));
        Assert.Null(leaving.Camps![0].Freight!.BuiltAt);
        Assert.Single(leaving.Camps[0].Woodpile!);
        for (int i = 0; i < 90 && world.Observe().People[1].Trek != null; i++) world.Advance();
        var end = world.Observe();
        var town = Assert.Single(end.Camps!, c => c.Site == Destination);
        Assert.Equal(Source, town.Origin!.From);
        Assert.Equal(30, town.Origin.Founders!.Count);
        Assert.Equal(30, end.People.Count(p => p.Base?.Site == Destination));
        Assert.Equal(120, town.Freight!.BuiltAt);
        Assert.Equal(1, town.Freight.Loads);
        Assert.Equal(145, Assert.Single(town.Woodpile!).StoredAt);
    }

    [Fact]
    public void AnUnaffordableCourseDoesNotSpendAnyStoresOrCart()
    {
        var world = AtGranary(RuleSet.FoundingReserves, longCourse: true);
        var before = world.Observe();
        world.Advance();
        var after = world.Observe();
        Assert.DoesNotContain(after.People, p => p.Trek?.March != null);
        Assert.Equal(before.Camps![0].Proposal, after.Camps![0].Proposal);
        Assert.Equal(before.Camps[0].Freight, after.Camps[0].Freight);
        Assert.Equal(before.Camps[0].Woodpile, after.Camps[0].Woodpile);
        Assert.Equal(before.Camps.SelectMany(c => c.Granary!.Stock), after.Camps.SelectMany(c => c.Granary!.Stock));

        var earlier = AtGranary(RuleSet.WaterSearch, longCourse: true);
        earlier.Advance();
        Assert.Equal(30, earlier.Observe().People.Count(p => p.Trek?.March != null));
    }

    [Fact]
    public void AScoutsReportNeedsRealProvisionsBeforeFamiliesCanFoundAnotherSettlement()
    {
        var world = DeepState.Control(2339, RuleSet.Towns, 917);
        var before = world.Observe();
        var source = new Cell(-30925, -5694);
        var camp = Assert.Single(before.Camps!, c => c.Site == source);
        var report = Assert.IsType<LandReport>(camp.Proposal);
        Assert.Equal((220, 522, 142), (report.ScoutId, report.ReportedAt, report.SeenAt));
        Assert.Equal(4, camp.Granary!.Stock.Count);

        var empty = new World(2339, rules: RuleSet.Towns);
        World.ReplayIndex.Resume(empty, before with
        {
            Camps = [.. before.Camps!.Select(c => c.Site == source
                ? c with { Granary = c.Granary! with { Stock = [] } } : c)]
        });
        empty.Advance();
        Assert.DoesNotContain(empty.ReadJournal().Events, e => e.Tick == 918 && e.Code == Act.LedParty && e.CampSite == source);

        world.Advance();
        var packed = world.Observe();
        var guide = packed.People[85].Trek!;
        Assert.Equal(source, guide.From);
        Assert.Equal(new[] { 85, 90, 173 }, guide.March!.Adults);
        var remaining = Assert.Single(packed.Camps!, c => c.Site == source).Granary!.Stock;
        Assert.Single(remaining);
        foreach (int id in guide.March.Adults!)
        {
            var portion = packed.People[id].Trek!.Food!;
            Assert.NotNull(portion.DriedAt);
            Assert.Contains(camp.Granary.Stock, s => (s.Food with { StoredAt = null }) == portion);
        }

        for (int hour = 919; hour <= 1295; hour++) world.Advance();
        var settled = world.Observe();
        var town = Assert.Single(settled.Camps!, c => c.Origin?.LeaderId == 85 && c.Origin.DepartedAt == 918);
        Assert.Equal(source, town.Origin!.From);
        Assert.Equal(51, source.Distance(town.Site, true));
        Assert.Equal(986, town.Founded);
        Assert.True(town.Shelter!.Covered);
        Assert.Equal(996, town.Commons!.OpenedAt);
        Assert.Contains(settled.Events, e => e.Tick == 937 && e.PersonId == 85 && e.Code == Act.UsedWaystation);
        Assert.Contains(settled.Events, e => e.Tick == 983 && e.CampSite == town.Site && e.Code == Act.DugWell);
        Assert.Contains(settled.Events, e => e.Tick == 1295 && e.CampSite == town.Site && e.Code == Act.Born);
    }

    private static World OnRoad(bool occupied = false, bool missingGuide = false, Camp? ruin = null,
        RuleSet rules = RuleSet.FoundingParties)
    {
        var world = new World(2326, rules: rules);
        var start = world.Observe();
        var land = new Frontier(2326, true, true);
        var course = Enumerable.Range(1, 42).Select(n => Source with { X = Source.X - n }).ToImmutableList();
        var report = new LandReport(2, 199, 1, 150, course);
        var people = start.People.Take(4).Select(p => p with
        {
            At = Source,
            Home = Source,
            Memory = [],
            Hunger = 0,
            Fatigue = 0,
            Thirst = 0,
            Trail = p.Id == 2 ? [Source, .. course] : [Source],
            Goal = new(Act.JoinedFounders, "Follow the guide.", 200),
            ParentId = p.Id == 3 ? 0 : null,
            BornAt = p.Id == 3 ? 190 : p.BornAt,
            Lesson = new(150, null),
            Trek = p.Id >= 3 || missingGuide && p.Id == 2 ? null :
                new Trek(200, Source, 2, null, new Provision(0, 195) { DriedAt = 197 }, 0)
                {
                    FromCamp = true,
                    March = new(0, 0, p.Id == 2 ? report : null, p.Id == 2 ? Adults : null)
                }
        }).ToArray();
        if (occupied) people[2] = people[2] with { Home = Destination };
        World.ReplayIndex.Resume(world, start with
        {
            Tick = 200,
            People = people,
            Shelters = people.Select(p => land.Bed(p.Home)).ToArray(),
            Fire = new Hearth(0, 1, 5, 0),
            Camps = ruin == null ? [] : [ruin],
            Patches = [new(0, "Southern pears", Source, 4, 4, 12), new(1, "Western pears", Destination, 6, 6, 12)]
        });
        return world;
    }

    private static World Resume(Snapshot state, int workers = 1)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    [Theory]
    [InlineData(RuleSet.WaterSearch, 6, false)]
    [InlineData(RuleSet.FoundingReserves, 6, true)]
    [InlineData(RuleSet.FoundingReserves, 2, false)]
    [InlineData(RuleSet.FoundingReserves, 0, false)]
    public void OnlyAReachableLandingWithEnoughFoodJustifiesTheLastWalkingHour(RuleSet rules, int portions, bool settles)
    {
        var before = OnRoad(rules: rules).Observe();
        var here = Destination with { X = Destination.X + 1 };
        var people = before.People.Select(p => p with
        {
            At = here,
            Hunger = p.Trek == null ? 12 : 97,
            Trek = p.Trek is { } trek ? trek with { Food = null, March = trek.March! with { Step = 41, Drinks = 3 } } : null
        }).ToArray();
        var world = Resume(before with
        {
            People = people,
            Patches = [before.Patches[0], before.Patches[1] with { Portions = portions, RegrowHours = 0 }]
        });
        for (int i = 0; i < 4; i++) world.Advance();
        var after = world.Observe();
        if (settles)
        {
            Assert.All(Adults, id => Assert.Equal(Destination, after.People[id].Base!.Site));
            Assert.Single(after.Events, e => e.Code == Act.FoundedTown);
        }
        else
        {
            Assert.DoesNotContain(after.Events, e => e.Code == Act.FoundedTown);
            Assert.Equal(3, after.Events.Count(e => e.Code == Act.Disbanded));
        }
    }

    [Fact]
    public void LeaderLastSpendsRealRationsThenThePartyLeavesTimeToWalkForFood()
    {
        var before = OnRoad(rules: RuleSet.FoundingReserves).Observe();
        const int step = 12;
        var course = before.People[2].Trek!.March!.Guide!.Course;
        var here = course[step - 1];
        var food = before.Patches[0] with { Site = course[step - 7], Portions = 3, RegrowHours = 0 };
        var people = before.People.Select(p => p with
        {
            At = here,
            Trail = [Source, .. course.Take(p.Id == 2 ? course.Count : step)],
            Hunger = p.Trek == null ? 12 : 39,
            Trek = p.Trek is { } trek ? trek with { March = trek.March! with { Step = step, Drinks = 3 } } : null
        }).ToArray();
        var meal = Resume(before with { People = people, Patches = [food, before.Patches[1]] });
        meal.Advance();
        var spent = meal.Observe();
        Assert.All(Adults, id => Assert.Null(spent.People[id].Trek!.Food));
        Assert.Equal(3, spent.Events.Count(e => e.Code == Act.AteRation));
        Assert.All(spent.People, p => Assert.Equal(here, p.At));

        // Pick up later with the empty packs and a five-step walk back to food.
        var atRisk = spent with
        {
            Tick = 287,
            People = [.. spent.People.Select(p => p.Trek == null ? p : p with
            {
                Hunger = p.Id == 2 ? 86 : 50,
                Detour = 0,
                Memory = [new(0, 3, 280)]
            })]
        };
        var world = Resume(atRisk);
        var replay = Resume(atRisk, workers: 4);
        DeepState.SameAhead(world, replay, 8);
        var end = world.Observe();
        var ended = end.Events.Where(e => e.Code == Act.Disbanded).ToArray();
        Assert.Equal(new[] { 0, 1, 2 }, ended.Select(e => e.PersonId));
        Assert.All(ended, e => Assert.Equal(288, e.Tick));
        Assert.All(Adults, id =>
        {
            var actions = end.Events.Where(e => e.Tick > 288 && e.PersonId == id).ToArray();
            Assert.Contains(actions, e => e.Code == Act.SeekFood && e.PatchId == food.Id);
            Assert.Contains(actions, e => e.Code is Act.Ate or Act.SavedShare);
        });
        Assert.Equal(3, end.Events.Count(e => e.Code == Act.AteRation));
    }

    [Fact]
    public void ADependentDueForFoodStopsTheWholePartyThroughTheFeedingHour()
    {
        var before = OnRoad(rules: RuleSet.FoundingReserves).Observe();
        var people = before.People.Select(p => p.Id == 3
            ? p with { Hunger = 39, BornAt = 198 }
            : p with { Trek = p.Trek! with { March = p.Trek.March! with { Drinks = 3 } } }).ToArray();
        var world = Resume(before with { People = people });
        world.Advance();
        var meal = world.Observe();
        Assert.Equal(Act.SavedShare, meal.People[0].Goal.Code);
        Assert.Null(meal.People[0].Trek!.Food);
        Assert.NotNull(meal.People[2].Trek!.Food);
        Assert.All(meal.People, p => Assert.Equal(Source, p.At));

        world.Advance();
        var fed = world.Observe();
        Assert.Equal(Act.Feed, fed.People[0].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[3].Goal.Code);
        Assert.Equal(20, fed.People[3].Hunger);
        Assert.All(fed.People, p => Assert.Equal(Source, p.At));

        world.Advance();
        var walking = world.Observe();
        Assert.All(walking.People, p => Assert.Equal(Source with { X = Source.X - 1 }, p.At));
    }

    [Fact]
    public void OnlyTheFirstPartyToClaimTheBankRecordsTheFounding()
    {
        var before = OnRoad().Observe();
        var world = new World(before.Seed, rules: before.Level) { DecisionWorkers = 4 };
        var people = Enumerable.Range(0, 6).Select(id =>
        {
            var member = before.People[id % 3];
            var trek = member.Trek!;
            int leader = id < 3 ? 2 : 5;
            var march = trek.March! with
            {
                Step = 42,
                Drinks = 3,
                Adults = id != leader ? null : id == 2 ? Adults : [5, 3, 4]
            };
            return member with
            {
                Id = id,
                At = Destination,
                Trail = [Source, .. before.People[2].Trek!.March!.Guide!.Course],
                Trek = trek with { LeaderId = leader, March = march }
            };
        }).ToArray();
        World.ReplayIndex.Resume(world, before with
        {
            People = people,
            Shelters = [.. before.Shelters!.Take(3), .. before.Shelters!.Take(3)]
        });
        world.Advance();
        var after = world.Observe();
        var founding = Assert.Single(after.Events, e => e.Code == Act.FoundedTown);
        Assert.Equal(2, founding.PersonId);
        Assert.Equal(3, after.People.Count(p => p.Base?.Site == Destination));
        Assert.Equal(Adults.ToArray(), Assert.Single(after.Camps!).Origin!.Founders!.ToArray());
    }

    [Fact]
    public void SettlersRecoverTheFrameOnceAndKeepTheEarlierFounding()
    {
        var first = new BranchOrigin(new(15090, -7712), 1, 24, 1, null);
        var ruin = new Camp(Destination, 1, 24, 29, 2, 48)
        {
            Origin = first,
            Shelter = new(Destination, [Corner.NW, Corner.NE], 0, false, []),
            Debris = new(77, 3, new(PartKind.Beam, Corner.NW, Corner.NE, 1, 27))
        };
        var world = OnRoad(ruin: ruin);
        for (int i = 0; i < 90 && world.Observe().People[0].Trek != null; i++) world.Advance();
        var end = world.Observe();
        var site = Assert.Single(end.Camps!, c => c.Site == Destination);
        Assert.Null(site.Debris);
        Assert.Equal(3, site.Shelter!.Branches);
        Assert.Equal((24, 1, first), (site.Founded, site.BuilderId, site.Origin));
        Assert.Equal(ruin.Debris, site.LastClearance!.Ruin);
        Assert.Equal(Source, site.LastClearance.Party!.From);
        Assert.Single(end.Events, e => e.Code == Act.ClearedRuin);
        Assert.Single(end.Events, e => e.Code == Act.FoundedTown);
    }

    [Fact]
    public void TravellersWalkTogetherAndLeaveAPermanentFoundingRecord()
    {
        var world = OnRoad();
        var prior = Source;
        for (int i = 0; i < 90; i++)
        {
            world.Advance();
            var now = world.Observe();
            var site = now.People[0].At;
            Assert.True(site.Distance(prior) <= 1);
            Assert.All(now.People, p => Assert.Equal(site, p.At));
            if (site != Destination) Assert.DoesNotContain(Destination, now.People[0].Trail!);
            prior = site;
            if (now.People[0].Trek == null) break;
        }

        var settled = world.Observe();
        var origin = Assert.Single(settled.Camps!, c => c.Site == Destination).Origin!;
        Assert.Equal(Source, origin.From);
        Assert.Equal(Adults.ToArray(), origin.Founders!.ToArray());
        Assert.All(Adults, id => Assert.Equal(Destination, settled.People[id].Base!.Site));
        Assert.Equal(1, settled.People[3].Home.Distance(Destination));
        Assert.Single(settled.Events, e => e.Code == Act.FoundedTown);
        Assert.Equal(3, settled.Events.Count(e => e.Code is Act.AteRation or Act.SavedShare));
    }

    [Fact]
    public void TheScoutsOldReportDoesNotGrantLandThatIsAlreadyTaken()
    {
        var world = OnRoad(occupied: true);
        for (int i = 0; i < 90 && world.Observe().People[0].Trek != null; i++) world.Advance();
        var end = world.Observe();
        Assert.Equal(3, end.Events.Count(e => e.Code == Act.Disbanded));
        Assert.DoesNotContain(end.Events, e => e.Code == Act.FoundedTown);
        Assert.All(Adults, id => Assert.Null(end.People[id].Base));
    }

    [Fact]
    public void APartyWithoutItsGuideCannotFollowAnUnknownRoute()
    {
        var world = OnRoad(missingGuide: true);
        world.Advance();
        var state = world.Observe();
        Assert.Equal(Act.Disbanded, state.People[0].Goal.Code);
        Assert.Null(state.People[0].Trek);
        Assert.Equal(Source, state.People[0].At);
    }
}
