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
        var newChild = Lookup<Func<Person, int, Cell?, (Person, int?)?>>(world, "NewChild");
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
                else Assert.Null(newChild(p, hour, camp < 0 ? null : p.At));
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
}
