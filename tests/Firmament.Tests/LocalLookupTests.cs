using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

// The searches here read the entire world, as the first rules did. Each local
// lookup must name the same person, camp or patch, including who wins a tie.
public class LocalLookupTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, Private)!.GetValue(world)!;

    private static T Lookup<T>(World world, string name) where T : Delegate =>
        typeof(World).GetMethod(name, Private)!.CreateDelegate<T>(world);

    private static World Through(World world, int hour)
    {
        while (world.ReadJournal().Tick < hour) world.Advance();
        return world;
    }

    private static Cell[] WithinTwoSteps(IEnumerable<Cell> sites, bool wraps) =>
        [.. sites.Distinct().SelectMany(s => Valley.Neighbors(s, wraps).Append(s))
            .Distinct().SelectMany(s => Valley.Neighbors(s, wraps).Append(s)).Distinct()];

    private static void CheckHomesAndCampSites(World world)
    {
        var people = Field<Person[]>(world, "people");
        var camps = Field<List<Camp>>(world, "camps");
        bool wraps = Field<RuleSet>(world, "rules").Wraps;
        var lastHomeAt = Lookup<Func<Cell, int>>(world, "LastHomeAt");
        var newCampSite = Lookup<Func<Person, bool>>(world, "NewCampSite");
        foreach (var site in WithinTwoSteps(people.Select(p => p.Home).Concat(camps.Select(c => c.Site)), wraps))
        {
            Assert.Equal(Array.FindLastIndex(people, p => p.Home == site), lastHomeAt(site));
            Assert.Equal(!camps.Any(c => c.Site.Distance(site, wraps) <= 1) && !people.Any(p => p.Home == site),
                newCampSite(people[0] with { At = site }));
        }
    }

    [Theory]
    [InlineData(1407, RuleSet.Camps, 520)]
    [InlineData(1430, RuleSet.Branches, 760)]
    [InlineData(2573, RuleSet.VacantPlots, 983)]
    [InlineData(2339, RuleSet.GrowerFirst, 700)]
    public void CampSitesMatchAFullSearchAsAWorldGrows(int seed, RuleSet rules, int hours)
    {
        var world = new World(seed, rules: rules);
        CheckHomesAndCampSites(world);
        for (int hour = 97; hour < hours; hour += 97) CheckHomesAndCampSites(Through(world, hour));
        CheckHomesAndCampSites(Through(world, hours));

        var state = world.Observe();
        Assert.Contains(state.Camps!, c => c.IsRuin(state.Tick));
        CheckHomesAndCampSites(World.Restore(state));
        // Look before the first hour after a shortcut, when nothing has read the camps yet.
        var replay = new World(seed, rules: rules);
        World.ReplayIndex.Resume(replay, state);
        CheckHomesAndCampSites(replay);
        replay.Advance();
        CheckHomesAndCampSites(replay);
    }

    [Fact]
    public void ARuinOrADeadResidentsPlotIsNotANewCampSite()
    {
        var world = Through(new World(2573, rules: RuleSet.VacantPlots), 983);
        var state = world.Observe();
        var newCampSite = Lookup<Func<Person, bool>>(world, "NewCampSite");
        var kira = state.People[130];
        // A child now shares the plot with its dead first resident.
        var child = Assert.Single(state.People, p => p.Id != kira.Id && p.Home == kira.Home);
        Assert.Equal(child.Id, Lookup<Func<Cell, int>>(world, "LastHomeAt")(kira.Home));

        var ruin = state.Camps!.First(c => c.IsRuin(state.Tick)).Site;
        var plot = state.People.First(p => p.Dead && state.People.Count(q => q.Home == p.Home) == 1 &&
            state.Camps!.All(c => c.Site.Distance(p.Home, true) > 1)).Home;
        foreach (var site in Valley.Neighbors(ruin, true).Append(ruin).Append(plot))
            Assert.False(newCampSite(kira with { At = site }));
    }

    [Theory]
    [InlineData(RuleSet.Camps)]
    [InlineData(RuleSet.GrowerFirst)]
    public void ACampBesideTheDateLineOrAPoleBlocksOnlyItsNeighbors(RuleSet rules)
    {
        var world = new World(1407, rules: rules);
        int half = (rules.Wraps ? Frontier.Circumference : 2 * Frontier.Radius) / 2;
        Cell west = new(-half, 40), east = new(half - 1, 40);
        Cell north = new(700, -Frontier.Radius), south = new(700, Frontier.Radius - 1);
        foreach (var site in new[] { west, north, south })
            Field<List<Camp>>(world, "camps").Add(new(site, 0, 0, 0, 1, 72));

        var newCampSite = Lookup<Func<Person, bool>>(world, "NewCampSite");
        var ana = world.Observe().People[0];
        Assert.Equal(!rules.Wraps, newCampSite(ana with { At = east }));
        Assert.True(newCampSite(ana with { At = east with { X = east.X - 1 } }));
        Assert.False(newCampSite(ana with { At = north with { Y = north.Y + 1 } }));
        Assert.False(newCampSite(ana with { At = south with { Y = south.Y - 1 } }));
        CheckHomesAndCampSites(world);
    }

    [Fact]
    public void ANewAgeAddsItsHomesToTheOldOnes()
    {
        var world = Through(new World(1427, regrowth: false, rules: RuleSet.Ages), 368);
        CheckHomesAndCampSites(world);
        Assert.Null(world.BeginNewAge(1));
        CheckHomesAndCampSites(world);
        world.Advance();
        CheckHomesAndCampSites(world);
    }

    // Someone else checks for homes before the sailors land or the child moves.
    private static Person SendScoutPastFruit(World world, int id)
    {
        var state = world.Observe();
        var land = new Frontier(state.Seed, state.Wraps, state.Level.HasWaterways);
        var newCampSite = Lookup<Func<Person, bool>>(world, "NewCampSite");
        var scout = state.People[id];
        var site = Enumerable.Range(1, 800).Select(i => new Cell(37 * i, 100)).First(at =>
            land.Terrain(at) is 'f' or 'g' && land.Shore(at) == null && newCampSite(scout with { At = at }));
        typeof(World).GetField("patches", Private)!.SetValue(world,
            (Patch[])[.. state.Patches, new Patch(state.Patches.Length, "Pears", site, 4, 4, 12)]);
        return Field<Person[]>(world, "people")[id] = scout with
        {
            At = site,
            Home = site with { Y = site.Y - 12 },
            Trail = [site],
            BornAt = state.Tick - 25 * Frontier.HoursPerYear,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Memory = [],
            Goal = new(Act.Travelled, "Looking for room.", state.Tick),
            Lesson = new(0, null),
            Trek = new(state.Tick - 5, site with { Y = site.Y - 12 }, id, null, null, 0)
        };
    }

    [Fact]
    public void SailorsCarryTheirNewHomesAshore()
    {
        var (first, crew, _) = SeafaringTests.AtCoast();
        do first.Advance();
        while (crew[0].Crossing != null);
        int landed = first.ReadJournal().Tick;

        var (world, people, _) = SeafaringTests.AtCoast();
        Through(world, landed - 1);
        var before = people[0];
        var scout = SendScoutPastFruit(world, 5);
        world.Advance();
        Assert.True(people[scout.Id].Goal.Code is Act.DugWell or Act.DryWell);
        Assert.NotEqual(before.Home, people[0].Home);
        CheckHomesAndCampSites(world);
    }

    [Fact]
    public void AChildsMovedPlotIsTakenBeforeTheHourEnds()
    {
        var world = Through(new World(1421, rules: RuleSet.Seafaring), 2399);
        var before = world.Observe();
        var dev = before.People.Single(p => p.Name == "Dev");
        var scout = SendScoutPastFruit(world, before.People.Last(p => !p.Dead && p.Id != dev.Id && p.Base == null &&
            p.Trek == null && p.Voyage == null && p.Crossing == null && p.Name is not ("Wren" or "Sol" or "Una") &&
            before.People.All(c => c.ParentId != p.Id)).Id);
        world.Advance();
        var after = world.Observe();
        Assert.True(after.People[scout.Id].Goal.Code is Act.DugWell or Act.DryWell);
        Assert.NotEqual(dev.Home, after.People[dev.Id].Home);
        CheckHomesAndCampSites(world);
    }

    private delegate bool AtRoof(Person p, out int camp);

    private static Person? ChildInCare(Person[] people, int adult, int hour) => people.FirstOrDefault(c =>
        c.BornAt > 0 && hour >= c.BornAt && hour - c.BornAt < World.IndependentAge &&
        (!c.Dead || c.Goal.Since > hour) && (c.Caregiver?.PersonId ?? c.ParentId) == adult);

    [Theory]
    [InlineData(1430, RuleSet.SharedCare, 900)]
    [InlineData(2573, RuleSet.VacantPlots, 983)]
    [InlineData(2339, RuleSet.GrowerFirst, 700)]
    public void BirthsMatchAFullSearchForChildrenAlreadyInCare(int seed, RuleSet rules, int hours)
    {
        var world = new World(seed, rules: rules);
        var childOf = Lookup<Func<int, int, Person?>>(world, "ChildOf");
        var atRoof = Lookup<AtRoof>(world, "AtFamilyRoof");
        var familyDay = Lookup<Func<Person, int, bool>>(world, "FamilyDay");
        var newChild = typeof(World).GetMethod("NewChild", Private)!;
        int births = 0, caring = 0;
        for (int hour = 1; hour <= hours; hour++)
        {
            world.Advance();
            var people = Field<Person[]>(world, "people");
            foreach (var p in people)
            {
                var child = ChildInCare(people, p.Id, hour);
                if (p.BornAt == hour)
                {
                    births++;
                    Assert.Same(p, ChildInCare(people, p.ParentId!.Value, hour));
                }
                // A roof, a meal and the right day lead to a birth unless a child or the lack of a plot prevents it.
                if (p.Hunger >= 30 || p.Thirst >= 36 || !atRoof(p, out int camp) || !familyDay(p, hour)) continue;
                if (child != null) caring++;
                // Between hours all births are already in the roster.
                else Assert.Null(newChild.Invoke(world, [p, hour, camp < 0 ? null : p.At, null]));
            }
            if (hour % 24 == 0 || people[^1].BornAt == hour)
                foreach (var p in people) Assert.Same(ChildInCare(people, p.Id, hour), childOf(p.Id, hour));
        }
        Assert.True(births > 0 && caring > 0);

        // Rebuild the index after a death this hour, a death next hour and a change of caregiver.
        var residents = Field<Person[]>(world, "people");
        foreach (var (i, child) in residents.Where(p => p.BornAt > 0).Index())
            residents[child.Id] = (i % 4) switch
            {
                0 => child with { Goal = new(Act.Starved, "Died of hunger.", hours) },
                1 => child with { Goal = new(Act.Starved, "Died of hunger.", hours + 1) },
                2 => child with { Caregiver = new(0, hours) },
                _ => child
            };
        Lookup<Action>(world, "IndexCareForDecisions")();
        foreach (var p in residents)
        {
            Assert.Same(ChildInCare(residents, p.Id, hours), childOf(p.Id, hours));
            Assert.Same(ChildInCare(residents, p.Id, hours + 1), childOf(p.Id, hours + 1));
        }
    }

    private static void CheckPeopleFruitAndCamps(World world)
    {
        // Between hours everyone has moved. Look at where they stand now.
        typeof(World).GetField("indexedLocations", Private)!.SetValue(world, false);
        var people = Field<Person[]>(world, "people");
        var patches = Field<Patch[]>(world, "patches");
        var camps = Field<List<Camp>>(world, "camps");
        bool wraps = Field<RuleSet>(world, "rules").Wraps;
        var peopleAt = Lookup<Func<Cell, IEnumerable<Person>>>(world, "PeopleAt");
        var withinStep = Lookup<Action<Cell, List<int>>>(world, "FindPeopleWithinStep");
        var fruitAt = Lookup<Func<Cell, bool>>(world, "FruitAt");
        var campIndex = Lookup<Func<Cell, int>>(world, "CampIndex");
        List<int> nearby = [];
        foreach (var site in WithinTwoSteps(people.Select(p => p.At).Concat(patches.Select(p => p.Site))
            .Concat(camps.Select(c => c.Site)), wraps))
        {
            Assert.Equal(people.Where(p => p.At == site), peopleAt(site), ReferenceEqualityComparer.Instance);
            withinStep(site, nearby);
            Assert.Equal(people.Where(p => p.At.Distance(site, wraps) <= 1).Select(p => p.Id), nearby);
            Assert.Equal(patches.Any(p => p.Site == site), fruitAt(site));
            Assert.Equal(camps.FindIndex(c => c.Site == site), campIndex(site));
        }
    }

    [Theory]
    [InlineData(1407, RuleSet.Camps, 520)]
    [InlineData(1430, RuleSet.SharedCare, 600)]
    [InlineData(2573, RuleSet.VacantPlots, 983)]
    [InlineData(2339, RuleSet.GrowerFirst, 700)]
    public void PeopleFruitAndCampsMatchAFullSearch(int seed, RuleSet rules, int hours)
    {
        var world = new World(seed, rules: rules);
        CheckPeopleFruitAndCamps(world);
        for (int hour = 97; hour < hours; hour += 97) CheckPeopleFruitAndCamps(Through(world, hour));
        var state = Through(world, hours).Observe();
        Assert.Contains(state.People.GroupBy(p => p.At), group => group.Count() > 1);
        CheckPeopleFruitAndCamps(world);
        CheckPeopleFruitAndCamps(World.Restore(state));
        var replay = new World(seed, rules: rules);
        World.ReplayIndex.Resume(replay, state);
        CheckPeopleFruitAndCamps(replay);
        replay.Advance();
        CheckPeopleFruitAndCamps(replay);
    }

    [Fact]
    public void ARepeatedSurveyStillNoticesFruitOneStepBeyondItsOldView()
    {
        var world = new World(2339, rules: RuleSet.GrowerFirst);
        var land = Field<Frontier>(world, "frontier");
        var reveal = Lookup<Action<Frontier>>(world, "RevealPatches");
        var people = Field<Person[]>(world, "people");
        var tree = Enumerable.Range(100, 1000).Select(x => new Cell(x, 100))
            .First(c => land.WildFruit(c, 0, true, true, true) != null);
        var start = tree with { X = tree.X - 2 };
        for (int i = 0; i < people.Length; i++) people[i] = people[i] with { At = start };
        reveal(land);
        Assert.DoesNotContain(world.Observe().Patches, p => p.Site == tree);

        // The next cell was visible yesterday. It is a new vantage point today.
        people[1] = people[1] with { At = tree with { X = tree.X - 1 } };
        reveal(land);
        var fruit = Assert.Single(world.Observe().Patches, p => p.Site == tree);
        Assert.Equal(fruit, world.Observe().Patches[fruit.Id]);
        reveal(land);
        Assert.Equal(fruit, Assert.Single(world.Observe().Patches, p => p.Site == tree));
    }

    [Fact]
    public void NeighborsAcrossTheDateLineAreFoundInPersonOrder()
    {
        var world = new World(2339, rules: RuleSet.GrowerFirst);
        int half = Frontier.Circumference / 2;
        var people = Field<Person[]>(world, "people");
        foreach (var (id, x) in new[] { (9, half - 1), (3, -half), (7, half - 1), (5, half - 2), (1, -half + 1) })
            people[id] = people[id] with { At = new(x, 40) };
        List<int> nearby = [];
        Lookup<Action<Cell, List<int>>>(world, "FindPeopleWithinStep")(new(half - 1, 40), nearby);
        Assert.Equal([3, 5, 7, 9], nearby);
        CheckPeopleFruitAndCamps(world);
    }

    [Fact]
    public void ANewAgeAndANewOrchardJoinTheirIndexes()
    {
        var world = Through(new World(1427, regrowth: false, rules: RuleSet.Ages), 368);
        CheckPeopleFruitAndCamps(world);
        Assert.Null(world.BeginNewAge(1));
        CheckPeopleFruitAndCamps(world);

        var (coast, crew, fruit) = SeafaringTests.AtCoast();
        do coast.Advance();
        while (crew[0].Crossing != null);
        Assert.True(coast.Observe().Patches.Length > fruit + 1);
        CheckPeopleFruitAndCamps(coast);
    }

    // Launches ask the first willing adult in person order, even one step away.
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void TheFirstWillingAdultJoinsTheCrewEvenFromTheNextCell(int away, int beside)
    {
        var (world, people, _) = SeafaringTests.AtCoast(adults: 3);
        people[away] = people[away] with { At = people[0].At with { Y = people[0].At.Y - 1 } };
        world.Advance();
        Assert.Equal(people[0].At, people[beside].At);
        if (away < beside)
        {
            Assert.Equal(Act.SharedChart, people[away].Goal.Code);
            Assert.Null(people[beside].Crossing);
        }
        else Assert.Equal(beside, people[0].Crossing!.MateId);
    }

    // The search before plots were indexed by location. It reads every former
    // resident's bed and every other claim on it.
    private static Person? VacantBed(Snapshot state, Person p)
    {
        Person? best = null;
        foreach (var former in state.People.Where(q => q.Dead &&
            state.Shelters![q.PlotId].Parts.Any(part => part.Kind == PartKind.Beam)))
        {
            var bed = state.Shelters![former.PlotId];
            if (p.At.Distance(bed.Site, state.Wraps) > 1 ||
                !bed.Covered && state.Shelters[p.Id].Parts.Any(part => part.Kind == PartKind.Beam) ||
                state.Camps!.Any(c => c.Site == bed.Site) ||
                state.People.Any(other => !other.Dead && other.Home == bed.Site) ||
                state.People.Any(other => other.PlotId == former.PlotId &&
                    (!other.Dead || other.Goal.Since > former.Goal.Since))) continue;
            if (former.Id == p.ParentId || former.Id == p.Caregiver?.PersonId) return former;
            if (best == null || bed.Covered && !state.Shelters[best.PlotId].Covered) best = former;
        }
        return best;
    }

    [Theory]
    [InlineData("open", 3)]
    [InlineData("covered", 9)]
    [InlineData("parent", 7)]
    [InlineData("camp", 5)]
    [InlineData("claimed", 5)]
    [InlineData("resident", 5)]
    [InlineData("own beam", 9)]
    public void AnHeirPicksTheSameEmptyBedAsAFullSearch(string scene, int expected)
    {
        var world = new World(2339, rules: RuleSet.GrowerFirst);
        var people = Field<Person[]>(world, "people");
        var beds = Field<ShelterPlot[]>(world, "shelters");
        // Four empty beds around an heir at the date line, plus one two steps away.
        int half = Frontier.Circumference / 2;
        var at = new Cell(half - 1, 40);
        foreach (var (id, site) in new[] { (9, new Cell(-half, 40)), (3, at with { Y = 41 }), (7, at with { X = half - 2 }),
            (5, at with { Y = 39 }), (1, new Cell(-half + 1, 40)) })
        {
            people[id] = people[id] with { Home = site, At = site, Goal = new(Act.Died, "Died of old age.", 0) };
            bool roof = id == 1 || id == 9 && scene is "covered" or "own beam";
            beds[id] = new(site, [Corner.NW, Corner.NE], 2, false, [new(PartKind.Beam, Corner.NW, Corner.NE, id, 0),
                .. roof ? new[] { new ShelterPart(PartKind.Roof, Corner.NW, Corner.NE, id, 0) } : []]);
        }
        people[20] = people[20] with { At = at, ParentId = scene == "parent" ? 7 : null };
        if (scene == "camp") Field<List<Camp>>(world, "camps").Add(new(beds[3].Site, 0, 0, 0, 1, 72));
        if (scene == "claimed") people[21] = people[21] with { Claim = new(3, 3, 0) };
        if (scene == "resident") people[21] = people[21] with { Home = beds[3].Site };
        if (scene == "own beam") beds[20] = beds[20] with { Parts = beds[3].Parts };

        var empty = people.Where(p => p.Dead).ToLookup(p => beds[p.PlotId].Site);
        var found = Lookup<Func<Person, ILookup<Cell, Person>, Person?>>(world, "VacantBed")(people[20], empty);
        Assert.Equal(expected, found?.Id);
        Assert.Equal(VacantBed(world.Observe(), people[20])?.Id, found?.Id);
    }

    [Fact]
    public void EveryClaimOfAnEmptyBedMatchesAFullSearch()
    {
        var world = new World(2339, rules: RuleSet.Reclamation);
        int claims = 0;
        while (world.ReadJournal().Tick < 1986)
        {
            var before = world.Observe();
            world.Advance();
            foreach (var p in Field<Person[]>(world, "people"))
            {
                if (p.Claim?.Since != before.Tick + 1) continue;
                claims++;
                // Someone who died in the same hour can leave the bed that is claimed.
                var people = Field<Person[]>(world, "people");
                var state = before with { People = [.. before.People.Select(q => people[q.Id].Dead ? people[q.Id] : q)] };
                Assert.Equal(VacantBed(state, before.People[p.Id])?.Id, p.Claim.PreviousId);
            }
        }
        Assert.True(claims > 1);
    }
}
