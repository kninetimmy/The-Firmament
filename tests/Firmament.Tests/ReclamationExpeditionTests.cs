using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ReclamationExpeditionTests
{
    // A river bank on seed 2326. The stem to the west takes a wedge.
    private static readonly Cell Site = new(15081, -7597);
    private static readonly Cell Tree = new(15080, -7597);
    private static readonly Cell Home = new(15081, -7598);
    private static readonly Cell Middle = new(15079, -7597);
    private static readonly Cell FarTree = new(15078, -7597);

    private static Snapshot Ruin(RuleSet rules = RuleSet.ReclamationExpeditions)
    {
        var start = new World(2326, rules: rules).Observe();
        var visitor = start.People[0] with
        {
            Home = Home,
            At = Site,
            Trail = [Home, Site],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Lesson = new(1, null),
            Pursuit = new(Ambition.Build, 0),
            Memory = [new(0, 6, 100)],
            Sites = [new(Site, 100, true)],
            Goal = new(Act.VisitedRuin, "I walked over to inspect the ruined bed.", 100)
        };
        var camp = new Camp(Site, 0, 5, 42, 8, 48)
        {
            Shelter = new(Site, [], 0, false, []),
            Debris = new(90, 3, new(PartKind.Beam, Corner.NW, Corner.NE, 0, 42))
        };
        return start with
        {
            Tick = 100,
            People = [visitor],
            Shelters = [new(Home, [], 0, false, [])],
            Camps = [camp],
            Patches = [new(0, "Shore pears", Site, 6, 6, 0)],
            Fire = new(0, 3, 7, 2),
            Events = []
        };
    }

    private static World Resume(Snapshot state, int workers = 1)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot After(World world, int hours = 1)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    private static Snapshot RememberedRuin()
    {
        var start = Ruin(RuleSet.RememberedTimber);
        var builder = start.People[0] with
        {
            Trail = [Home, Site, Tree, Middle, FarTree],
            WedgeAt = 8,
            KnownStems = [new(FarTree, 82)]
        };
        // The two closer stems beside this walk are already stumps.
        return start with { People = [builder], Fellings = [new(Tree, 84, 0), new(new(15080, -7596), 87, 0)] };
    }

    [Fact]
    public void KnowingTheTrailAloneNoLongerStartsABlindSearch()
    {
        var start = RememberedRuin();
        var visitor = start.People[0] with { KnownStems = default };
        var quiet = After(Resume(start with { People = [visitor] }));
        Assert.Null(quiet.People[0].Rebuild);
        Assert.DoesNotContain(quiet.Events, e => e.Code == Act.SoughtRebuildTimber);

        var old = After(Resume(start with { Rules = "frontier-106", People = [visitor] }));
        Assert.Equal(new RebuildTrip(Site, 90, 101), old.People[0].Rebuild);
        Assert.DoesNotContain("KnownStems", JsonSerializer.Serialize(old.People[0]));
        Assert.DoesNotContain("Stem", JsonSerializer.Serialize(old.People[0].Rebuild));
    }

    [Fact]
    public void AStemSeenBesideTheTrailBecomesAWalkedStepOnlyOnArrival()
    {
        var start = Ruin(RuleSet.RememberedTimber);
        var walker = start.People[0] with
        {
            At = Home,
            Trail = [Home],
            Goal = new(Act.Drank, "Drank at the river.", start.Tick)
        };
        var world = Resume(start with { People = [walker] });
        var visit = After(world).People[0];
        Assert.Equal(Site, visit.At);
        Assert.DoesNotContain(Tree, visit.Trail!);
        Assert.Contains(new StemSight(Tree, 101), visit.KnownStems);
        var away = After(world).People[0];
        Assert.Equal(new StemSight(Tree, 101), away.Rebuild?.Stem);
        Assert.Equal(Tree, away.At);
        Assert.Contains(Tree, away.Trail!);
    }

    [Fact]
    public void AStumpIsNotNewsUntilTheBuilderGetsThere()
    {
        var start = RememberedRuin();
        var intact = Resume(start);
        var cut = Resume(start with { Fellings = [.. start.Fellings!, new(FarTree, 99, 1)] });
        foreach (var step in new[] { Tree, Middle, FarTree })
        {
            var a = After(intact);
            var b = After(cut);
            Assert.Equal(step, b.People[0].At);
            Assert.Equal(a.People[0].Rebuild, b.People[0].Rebuild);
            Assert.Equal(new StemSight(FarTree, 82), b.People[0].Rebuild?.Stem);
            Assert.Equal(a.Events, b.Events);
        }
        var missed = After(cut);
        Assert.Single(missed.Events, e => e.Code == Act.MissedTimber && e.Tick == 104);
        Assert.Equal(Act.AbandonedRebuild, missed.People[0].Goal.Code);
        Assert.Null(missed.People[0].Rebuild);
        Assert.Null(missed.People[0].TimberFrom);
        Assert.True(missed.People[0].KnownStems.IsDefaultOrEmpty);
        Assert.Equal(start.Camps![0].Debris, missed.Camps![0].Debris);
        Assert.Equal(new StemSight(FarTree, 103), Assert.Single(intact.Observe().People[0].KnownStems));
        Assert.Equal(FarTree, After(intact).People[0].TimberFrom);
        Assert.Equal(108, After(intact, 4).Camps![0].LastClearance?.Tick);
    }

    [Fact]
    public void AStumpCanSendTheBuilderToAnotherSightingWithoutResettingTheClock()
    {
        var start = RememberedRuin();
        var spare = new Cell(15080, -7596);
        var world = Resume(start with { Fellings = [new(Tree, 84, 0), new(FarTree, 99, 1)] });
        var outbound = After(world);
        Assert.Contains(new StemSight(spare, 101), outbound.People[0].KnownStems);
        Assert.Equal(FarTree, outbound.People[0].Rebuild?.Stem?.Site);
        var changed = After(world, 3);
        Assert.Equal(Act.MissedTimber, changed.People[0].Goal.Code);
        Assert.Equal(101, changed.People[0].Rebuild?.Since);
        Assert.Equal(spare, changed.People[0].Rebuild?.Stem?.Site);
        var resumed = Resume(world.CaptureKeyframe(), 3);
        DeepState.SameAhead(world, resumed, 8);
        var done = resumed.Observe();
        Assert.Equal(spare, done.Fellings![^1].Site);
        Assert.NotNull(done.Camps![0].LastClearance);
        Assert.Single(done.Events, e => e.Code == Act.SoughtRebuildTimber);
    }

    [Fact]
    public void AShortGapOnTheMapCanBeTooFarOnTheKnownTrail()
    {
        var start = RememberedRuin();
        // The two ends of this long U are only three steps apart.
        var path = Enumerable.Range(0, 13).Select(i => Site with { Y = Site.Y - i })
            .Concat([Tree with { Y = Tree.Y - 12 }, Middle with { Y = Middle.Y - 12 }])
            .Concat(Enumerable.Range(0, 13).Select(i => FarTree with { Y = FarTree.Y - 12 + i }));
        var builder = start.People[0] with { Trail = [.. path] };
        var after = After(Resume(start with { People = [builder] }));
        Assert.Null(after.People[0].Rebuild);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.SoughtRebuildTimber);
    }

    [Fact]
    public void ALongDetourCanLeaveTooLittleTimeToBringThePoleBack()
    {
        var start = RememberedRuin();
        var builder = start.People[0] with
        {
            At = FarTree,
            Rebuild = new(Site, 90, 90) { Stem = new(FarTree, 82) },
            Goal = new(Act.SeekWood, "Walking back to the stem.", 181)
        };
        var late = After(Resume(start with { Tick = 181, People = [builder] }));
        Assert.Equal(Act.AbandonedRebuild, late.People[0].Goal.Code);
        Assert.Null(late.People[0].Rebuild);
        Assert.Null(late.People[0].TimberFrom);
        Assert.Equal(start.Fellings, late.Fellings);
    }

    internal static World AtCampMemoryBoundary()
    {
        var start = RememberedRuin();
        var builder = start.People[0] with
        {
            At = Middle,
            Sites = [new(Site, 90, true)],
            Rebuild = new(Site, 90, 90) { Stem = new(FarTree, 82) },
            Goal = new(Act.SeekWood, "Walking back to the stem.", 137)
        };
        var world = Resume(start with { Tick = 137, People = [builder] });
        var away = After(world);
        Assert.Equal(138, away.Tick);
        Assert.Equal(FarTree, away.People[0].At);
        Assert.Equal(new CampSight(Site, 90, true), Assert.Single(away.People[0].Sites!));
        Assert.Throws<InvalidDataException>(() => Resume(away with { People = [away.People[0] with { Sites = null }] }));
        return world;
    }

    [Fact]
    public void AnUnwalkedOrFutureStemCannotBeRestored()
    {
        var start = RememberedRuin();
        var worker = start.People[0];
        Assert.Throws<InvalidDataException>(() => Resume(start with { People = [worker with { Trail = [Home, Site] }] }));
        Assert.Throws<InvalidDataException>(() =>
            Resume(start with { People = [worker with { KnownStems = [new(FarTree, 101)] }] }));
        Assert.Throws<InvalidDataException>(() => Resume(start with { Rules = "frontier-106" }));
    }

    [Fact]
    public void APassingBuilderWalksOverToCheckTheGroundBeforeSettingOut()
    {
        var before = Ruin();
        var walker = before.People[0] with
        {
            At = Home,
            Trail = [Home],
            Goal = new(Act.Drank, "Drank at the river.", before.Tick)
        };
        var world = Resume(before with { People = [walker] });
        var visit = After(world);
        Assert.Equal(Act.VisitedRuin, visit.People[0].Goal.Code);
        Assert.Equal(Site, visit.People[0].At);
        Assert.Null(visit.People[0].Rebuild);
        Assert.Equal(new RebuildTrip(Site, 90, 102), After(world).People[0].Rebuild);

        var unknown = After(Resume(before with { People = [walker with { Sites = null }] }));
        Assert.DoesNotContain(unknown.Events, e => e.Code is Act.VisitedRuin or Act.SoughtRebuildTimber);
    }

    [Fact]
    public void ThePoleMustBeCutCarriedClearedAndDeliveredBeforeTheRoofGoesUp()
    {
        var before = Ruin();
        var camp = before.Camps![0];
        var world = Resume(before);
        var away = After(world);
        Assert.Equal(new RebuildTrip(Site, 90, 101), away.People[0].Rebuild);
        Assert.Equal(Tree, away.People[0].At);
        Assert.Null(away.People[0].Base);
        Assert.Equal(camp.Uses, away.Camps![0].Uses);
        Assert.Empty(away.Fellings!);
        var wedge = After(world);
        Assert.Equal(102, wedge.People[0].WedgeAt);
        Assert.Empty(wedge.Fellings!);
        var cut = After(world);
        Assert.Equal(new Felling(Tree, 103, 0), Assert.Single(cut.Fellings!));
        Assert.Equal(Tree, cut.People[0].TimberFrom);
        Assert.Equal(Tree, cut.People[0].At);

        var back = After(world);
        Assert.Equal(Site, back.People[0].At);
        Assert.Null(back.People[0].Base);
        Assert.Equal(camp.Debris, back.Camps![0].Debris);
        Assert.Null(back.Camps[0].LastClearance);
        var cleared = After(world);
        Assert.Equal(new CampBase(Site, 0, 105), cleared.People[0].Base);
        Assert.Null(cleared.People[0].Rebuild);
        Assert.Equal(back.People[0].Fatigue + 2, cleared.People[0].Fatigue);
        Assert.Equal(Tree, cleared.People[0].TimberFrom);
        Assert.Equal(new Clearance(0, 105, camp.Debris!), cleared.Camps![0].LastClearance);
        Assert.Null(cleared.Camps[0].Debris);
        Assert.Equal(3, cleared.Camps[0].Shelter!.Branches);
        Assert.False(cleared.Camps[0].Shelter!.Gathered);
        var delivered = After(world);
        Assert.True(delivered.Camps![0].Shelter!.Gathered);
        Assert.Null(delivered.People[0].TimberFrom);
        Assert.Equal(Tree, Assert.Single(delivered.Events, e => e.Code == Act.Supply).Tree);

        // Catching a goat at hour 107 leaves the supplied pole in place.
        var done = After(world, 8);
        var built = Assert.Single(done.Camps!);
        Assert.Equal((camp.BuilderId, camp.Founded), (built.BuilderId, built.Founded));
        Assert.True(built.Shelter!.Covered);
        Assert.Equal(0, built.Shelter.Branches);
        Assert.Equal([108, 110, 112, 114], built.Shelter.Parts.Select(part => part.Tick));
        Assert.Equal([Act.SoughtRebuildTimber, Act.Discover, Act.Fell, Act.ReturnedToRuin, Act.ClearedRuin, Act.Supply],
            done.Events.Where(e => e.Code is Act.SoughtRebuildTimber or Act.Discover or Act.Fell or
                Act.ReturnedToRuin or Act.ClearedRuin or Act.Supply).Select(e => e.Code));
    }

    private static Snapshot RuinAtTree()
    {
        var start = Ruin();
        var camp = start.Camps![0] with { Site = Tree, Shelter = start.Camps[0].Shelter! with { Site = Tree } };
        var builder = start.People[0] with { At = Tree, Trail = [Home, Site, Tree], Sites = [new(Tree, 100, true)] };
        return start with { Camps = [camp], People = [builder] };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLastStemGoesToOneBuilderInResidentOrderEvenAfterAReopen(bool onSite)
    {
        var before = onSite ? RuinAtTree() : Ruin();
        var first = before.People[0] with { WedgeAt = 9 };
        var other = first with { Id = 1, Name = "Bram Reed" };
        var world = Resume(before with { People = [first, other], Shelters = [before.Shelters![0], before.Shelters[0]] });
        var walking = After(world);
        Assert.All(walking.People, p => Assert.Equal(before.Camps![0].Site, p.Rebuild?.Site));
        Assert.All(walking.People, p => Assert.Equal(Tree, p.At));
        Assert.Empty(walking.Fellings!);
        var saved = world.CaptureKeyframe();
        var people = JsonSerializer.Deserialize<Person[]>(JsonSerializer.SerializeToUtf8Bytes(saved.People))!;
        var parallel = Resume(saved with { People = people }, 3);
        DeepState.SameAhead(world, parallel, 1);
        var cut = parallel.Observe();
        Assert.Equal(new Felling(Tree, 102, 0), Assert.Single(cut.Fellings!));
        Assert.Equal(Tree, cut.People[0].TimberFrom);
        Assert.Null(cut.People[1].TimberFrom);
        Assert.Null(cut.People[1].Rebuild);
        Assert.Contains(cut.Events, e => e.PersonId == 1 && e.Code == Act.MissedTimber);
        Assert.Contains(cut.Events, e => e.PersonId == 1 && e.Code == Act.AbandonedRebuild &&
            e.CampSite == before.Camps![0].Site);
        DeepState.SameAhead(world, Resume(world.CaptureKeyframe(), 3), 3);
    }

    [Fact]
    public void StoppingForAMealDelaysTheReturnAndDoesNotCreateAnotherPole()
    {
        var cut = After(Resume(Ruin()), 3);
        var world = Resume(cut with { People = [cut.People[0] with { Hunger = World.Hungry - 1 }] });
        var meal = After(world);
        Assert.Equal(Act.Ate, meal.People[0].Goal.Code);
        Assert.Equal(Tree, meal.People[0].At);
        Assert.Equal(Tree, meal.People[0].TimberFrom);
        Assert.Equal(5, meal.Patches[0].Portions);
        var delivered = After(world, 3);
        Assert.Equal(106, delivered.Camps![0].LastClearance!.Tick);
        Assert.Equal(Act.Supply, delivered.People[0].Goal.Code);
        Assert.Single(delivered.Fellings!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturningEmptyHandedCanRevealAStemOnTheRuinButNotOnSomeoneElsesPlot(bool claimed)
    {
        var start = RuinAtTree();
        var builder = start.People[0] with
        {
            Rebuild = new(Tree, 90, 98),
            Goal = new(Act.SeekWood, "Looking for a pole.", 99)
        };
        var owner = builder with { Id = 1, Home = Tree, Rebuild = null, Hunger = World.Hungry };
        var world = Resume(start with
        {
            People = claimed ? [builder, owner] : [builder],
            Shelters = claimed ? [start.Shelters![0], start.Camps![0].Shelter!] : start.Shelters
        });
        var first = After(world);
        Assert.Empty(first.Fellings!);
        Assert.Null(first.Camps![0].LastClearance);
        if (claimed)
        {
            Assert.Equal(Act.AbandonedRebuild, first.People[0].Goal.Code);
            Assert.Null(first.People[0].WedgeAt);
            return;
        }
        Assert.Equal(Act.Discover, first.People[0].Goal.Code);
        var cut = After(world);
        Assert.Equal(new Felling(Tree, 102, 0), Assert.Single(cut.Fellings!));
        Assert.Equal(Tree, cut.People[0].TimberFrom);
        Assert.Null(cut.Camps![0].LastClearance);
        Assert.Equal(Act.ClearedRuin, After(world).People[0].Goal.Code);
        Assert.Equal(Act.Supply, After(world).People[0].Goal.Code);
    }

    [Theory]
    [InlineData(Act.SeekWood, 0, Act.AbandonedRebuild)]
    [InlineData(Act.Discover, 0, Act.AbandonedRebuild)]
    [InlineData(Act.SeekWood, 39, Act.Ate)]
    public void AnExpiredSearchDoesNotCutTheStemOrKeepWalking(Act search, int hunger, Act expected)
    {
        var start = Ruin();
        var builder = start.People[0] with
        {
            At = Tree,
            Hunger = hunger,
            Trail = [Home, Site, Tree],
            Rebuild = new(Site, 90, 90),
            WedgeAt = search == Act.Discover ? 137 : null,
            Goal = new(search, "Looking for one pole.", 137)
        };
        var after = After(Resume(start with { Tick = 137, People = [builder] }));
        Assert.Null(after.People[0].Rebuild);
        Assert.Equal(expected, after.People[0].Goal.Code);
        Assert.Equal(Tree, after.People[0].At);
        Assert.Empty(after.Fellings!);
        Assert.Single(after.Events, e => e.Code == Act.AbandonedRebuild);
    }

    [Theory]
    [InlineData(38, 0, 0)]
    [InlineData(0, 44, 0)]
    [InlineData(0, 0, 22)]
    public void AShortPauseBeforeAClaimDoesNotForfeitThePoleOrTheSite(int hunger, int thirst, int fatigue)
    {
        var back = After(Resume(Ruin()), 4);
        var worker = back.People[0] with { Hunger = hunger, Thirst = thirst, Fatigue = fatigue };
        var world = Resume(back with { People = [worker] });
        var pause = After(world);
        Assert.Equal(worker.Rebuild, pause.People[0].Rebuild);
        Assert.Null(pause.Camps![0].LastClearance);
        Assert.Equal(Tree, pause.People[0].TimberFrom);
        var built = After(world, 4);
        Assert.NotNull(built.Camps![0].LastClearance);
        Assert.Single(built.Events, e => e.Code == Act.Supply);
        Assert.DoesNotContain(built.Events, e => e.Code == Act.AbandonedRebuild);
    }

    [Theory]
    [InlineData(RuleSet.ReclamationExpeditions, 149)]
    [InlineData(RuleSet.RememberedTimber, 197)]
    public void AMealAtTheDeadlineStillEndsTheTripAndKeepsThePole(RuleSet rules, int deadline)
    {
        var start = Ruin(rules);
        if (rules.HasRememberedTimber)
            start = start with { People = [start.People[0] with { Trail = [Home, Site, Tree], KnownStems = [new(Tree, 96)] }] };
        var back = After(Resume(start), 4);
        var world = Resume(back with
        {
            Tick = deadline - 2,
            Footpaths = rules.HasRememberedTimber ? [] : back.Footpaths,
            People = [back.People[0] with { Hunger = 38 }]
        });
        var last = After(world);
        Assert.NotNull(last.People[0].Rebuild);
        Assert.Throws<InvalidDataException>(() => Resume(last with { Tick = deadline }));
        var after = After(world);
        Assert.Equal(Act.Ate, after.People[0].Goal.Code);
        Assert.Null(after.People[0].Rebuild);
        Assert.Equal(Tree, after.People[0].TimberFrom);
        Assert.Null(after.Camps![0].LastClearance);
        Assert.Single(after.Events, e => e.Tick == deadline && e.Code == Act.AbandonedRebuild);
    }

    [Theory]
    [InlineData("claim")]
    [InlineData("cleared")]
    [InlineData("new collapse")]
    [InlineData("fruit gone")]
    public void TheTripReservesNeitherTheGroundNorTheSalvage(string obstacle)
    {
        var back = After(Resume(Ruin()), 4);
        var camp = back.Camps![0];
        if (obstacle == "claim")
        {
            var owner = back.People[0] with { Id = 1, Home = Site, TimberFrom = null, Rebuild = null, Hunger = 40 };
            back = back with { People = [back.People[0], owner], Shelters = [back.Shelters![0], camp.Shelter!] };
        }
        if (obstacle == "cleared")
            camp = camp.Use(104) with { LastClearance = new(0, 104, camp.Debris!), Debris = null };
        if (obstacle == "new collapse") camp = camp with { Debris = camp.Debris! with { Tick = 104 } };
        if (obstacle == "fruit gone") back.Patches[0] = back.Patches[0] with { Portions = 0 };
        var after = After(Resume(back with { Camps = [camp] }));
        Assert.Equal(Act.AbandonedRebuild, after.People[0].Goal.Code);
        Assert.Null(after.People[0].Rebuild);
        Assert.Null(after.People[0].Base);
        Assert.Equal(Tree, after.People[0].TimberFrom);
        Assert.Equal(camp.Debris, after.Camps![0].Debris);
        Assert.Equal(camp.LastClearance, after.Camps[0].LastClearance);
        Assert.DoesNotContain(after.Events, e => e.Code is Act.ClearedRuin or Act.Supply);
    }

    [Theory]
    [InlineData(RuleSet.AgingHomes, 3)]
    [InlineData(RuleSet.ReclamationExpeditions, 2)]
    public void ThePreviousRulesAndASecondMissingPoleBothPreventDeparture(RuleSet rules, int pieces)
    {
        var before = Ruin(rules);
        var camp = before.Camps![0];
        camp = camp with { Debris = camp.Debris! with { Pieces = pieces } };
        var after = After(Resume(before with { Camps = [camp] }));
        Assert.Null(after.People[0].Rebuild);
        Assert.Null(after.People[0].Base);
        Assert.Equal(camp.Debris, after.Camps![0].Debris);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.SoughtRebuildTimber);
        Assert.DoesNotContain("\"Rebuild\"", JsonSerializer.Serialize(after.People[0]));
    }
}
