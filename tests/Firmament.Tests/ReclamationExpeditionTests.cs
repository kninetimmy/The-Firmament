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

    [Fact]
    public void AMealAtTheDeadlineStillEndsTheTripAndKeepsThePole()
    {
        var back = After(Resume(Ruin()), 4);
        var world = Resume(back with { Tick = 147, People = [back.People[0] with { Hunger = 38 }] });
        Assert.NotNull(After(world).People[0].Rebuild);
        var after = After(world);
        Assert.Equal(Act.Ate, after.People[0].Goal.Code);
        Assert.Null(after.People[0].Rebuild);
        Assert.Equal(Tree, after.People[0].TimberFrom);
        Assert.Null(after.Camps![0].LastClearance);
        Assert.Single(after.Events, e => e.Tick == 149 && e.Code == Act.AbandonedRebuild);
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
