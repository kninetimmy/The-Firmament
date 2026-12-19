using System.Collections.Immutable;
using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RepeatTradeTests
{
    private const int SecondDeparture = 762;
    private static readonly Cell Market = new(-50, 20);
    private static readonly Cell Home = new(-47, 20);

    [Fact]
    public void AfterRoofRepairsTheBuyerCanReturnOnAnOldMapAndBringBackANewPole()
    {
        var world = TwoCamps();
        var before = AdvanceTo(world, SecondDeparture - 1);
        var first = Assert.Single(before.Events, e => e.Code == Act.Bought);
        Assert.Equal(first.Tick, before.People[0].Road!.BoughtAt);
        Assert.Equal(new TradeStop(0, 1), before.People[0].Road!.Stop);
        Assert.True(SecondDeparture - before.People[0].Road!.Stop!.SeenAt >= Frontier.HoursPerYear);
        Assert.Contains(before.Events, e => e.Code == Act.Renewed && e.CampSite == Home);
        Assert.Equal(first.Exchange!.Pole!.Tree, Assert.Single(before.Camps![0].Woodpile!).Tree);
        var replacement = before.Camps[1].Woodpile![1];
        Assert.True(replacement.StoredAt > first.Tick);

        var departure = AdvanceTo(world, SecondDeparture).People[0];
        Assert.NotNull(departure.Trek?.Caravan?.Trade);
        Assert.Contains($"I bought a pole there at hour {first.Tick}", departure.Goal.Reason);
        var after = AdvanceTo(world, 790);
        var second = Assert.Single(after.Events, e => e.Code == Act.Bought && e.Tick > first.Tick);
        Assert.Equal(Home, second.Exchange!.From);
        Assert.Equal(Market, second.Exchange.To);
        Assert.Equal(replacement, second.Exchange.Pole);
        Assert.Equal(second.Tick, after.People[0].Road!.BoughtAt);
        Assert.Equal(2, after.Events.Count(e => e.Code == Act.ReturnedFromTrade && e.CampSite == Home));
        Assert.Equal(replacement.Tree, after.Camps![0].Woodpile![1].Tree);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ATravellerCanTakeDriedFruitAfterTheFirstDayAndLeavesTheOtherPortion(bool farmerAsleep, bool traded)
    {
        var world = TwoCamps(RuleSet.TravelRations);
        var people = Field<Person[]>(world, "people");
        people[0] = people[0] with { Road = null };
        people[1] = people[1] with { At = Home, Base = new(Home, 0, 20), Memory = people[0].Memory };
        if (farmerAsleep)
            people[1] = people[1] with { Fatigue = 20, Goal = new(Act.SleepUnderRoof, "Asleep at camp.", 400) };
        var patches = Field<Patch[]>(world, "patches");
        patches[0] = patches[0] with { Portions = 1 };
        var camps = Field<List<Camp>>(world, "camps");
        var fresh = new CampPortion(0, new(0, 398, 398));
        var dried = new CampPortion(1, new(0, 350, traded ? null : 350) { DriedAt = 352 })
        {
            TradedAt = traded ? 370 : null
        };
        camps[0] = camps[0] with { Reserve = [fresh, dried], Mandate = new(0, 300, 2, 0) };
        world.Advance();
        var state = world.Observe();
        Assert.Equal(fresh, Assert.Single(state.Camps![0].Reserve!));
        if (!farmerAsleep)
        {
            Assert.Equal(Act.Sowed, state.People[1].Goal.Code);
            Assert.Equal(Act.NoSurplus, state.People[0].Goal.Code);
            Assert.Null(state.People[0].Trek);
            return;
        }
        var trip = Assert.IsType<Trek>(state.People[0].Trek);
        Assert.True(trip.FromCamp);
        Assert.Equal(dried.Food with { StoredAt = null }, trip.Food);
        Assert.Equal(686, trip.Food!.SpoilsAt);
    }

    [Fact]
    public void AYearOldPurchaseNoLongerPromptsADeparture()
    {
        var world = TwoCamps();
        AdvanceTo(world, SecondDeparture - 1);
        var people = Field<Person[]>(world, "people");
        people[0] = people[0] with
        {
            Road = people[0].Road! with { BoughtAt = SecondDeparture - Frontier.HoursPerYear }
        };
        Assert.Null(AdvanceTo(world, SecondDeparture).People[0].Trek);
    }

    [Fact]
    public void TheBuyerOnlyDiscoversMissingStockAtTheMarket()
    {
        var world = TwoCamps();
        var before = AdvanceTo(world, SecondDeparture - 1);
        var camps = Field<List<Camp>>(world, "camps");
        camps[1] = camps[1] with { Woodpile = null };
        Assert.NotNull(AdvanceTo(world, SecondDeparture).People[0].Trek?.Caravan?.Trade);
        var arrival = AdvanceTo(world, 772);
        Assert.Equal(Market, arrival.People[0].At);
        Assert.Equal(Market, arrival.People[1].At);
        Assert.Equal(Market, arrival.People[1].Base!.Site);
        Assert.Equal(Act.AtCamp, arrival.People[1].Goal.Code);
        Assert.Null(arrival.People[1].TimberFrom);
        Assert.Null(arrival.Camps![1].Woodpile);
        var after = AdvanceTo(world, 790);
        var missed = Assert.Single(after.Events, e => e.Code == Act.MissedTrade);
        Assert.Equal(arrival.Tick + 1, missed.Tick);
        Assert.Contains("no poles", missed.Detail);
        Assert.Equal(before.People[0].Road!.BoughtAt, after.People[0].Road!.BoughtAt);
        Assert.Single(after.Events, e => e.Code == Act.Bought);
        Assert.Null(after.People[0].TimberFrom);
    }

    [Fact]
    public void AStudentGetsTheMappersSightingOnly()
    {
        var world = TwoCamps();
        AdvanceTo(world, SecondDeparture - 1);
        var people = Field<Person[]>(world, "people");
        people[1] = people[1] with { At = Home, Pursuit = new(Ambition.Explore, 1) };
        var lesson = AdvanceTo(world, SecondDeparture);
        Assert.Equal(Act.LearnedRoad, lesson.People[1].Goal.Code);
        Assert.Equal(lesson.People[0].Road!.Stop, lesson.People[1].Road!.Stop);
        Assert.NotNull(lesson.People[0].Road!.BoughtAt);
        Assert.Null(lesson.People[1].Road!.BoughtAt);
    }

    [Fact]
    public void EarlierRulesKeepTheFirstSightingAsTheOnlyReport()
    {
        var state = AdvanceTo(TwoCamps(RuleSet.NeighborMeals), SecondDeparture);
        Assert.Single(state.Events, e => e.Code == Act.Bought);
        Assert.Null(state.People[0].Road!.BoughtAt);
        Assert.Null(state.People[0].Trek);
    }

    [Theory]
    [InlineData(RuleSet.CaregiverTrade, false)]
    [InlineData(RuleSet.Livelihoods, false)]
    [InlineData(RuleSet.TravelRations, true)]
    [InlineData(RuleSet.TravelRations, false)]
    public void RoadLessonsKeepDependentChildrenWithTheirCarer(RuleSet rules, bool teacherIsCarer)
    {
        // Two steps before independence, a resident offers a map as a visitor walks away.
        const int start = 12 * Frontier.HoursPerYear - 2;
        var world = TwoCamps(rules, start);
        var people = Field<Person[]>(world, "people");
        var road = people[0].Road!.Course;
        people[0] = people[0] with { At = Market };
        people[1] = people[1] with { Road = new(1, 20, [.. road.Reverse()]) };
        var plot = new Cell(Market.X - 1, Market.Y);
        var child = new Person(2, "Fennel", plot, Market, 0, 0, 0, [], new(Act.InCare, "With my parent.", start), 0)
        {
            BornAt = 1,
            ParentId = teacherIsCarer ? 1 : 0,
            Trail = [plot, Market],
            Pursuit = new(Ambition.Explore, 1)
        };
        Field("people").SetValue(world, new[] { people[0], people[1], child });

        world.Advance();
        var first = world.Observe().People[2];
        if (teacherIsCarer || rules == RuleSet.CaregiverTrade)
        {
            Assert.Equal(Act.LearnedRoad, first.Goal.Code);
            Assert.Equal(Market, first.At);
            return;
        }

        world.Advance();
        var second = world.Observe().People[2];
        world.Advance();
        var independent = world.Observe().People[2];
        Assert.Null(first.Road);
        Assert.Equal(road[1], first.At);
        Assert.Equal(road[2], second.At);
        Assert.Equal(Act.ReturningToCover, independent.Goal.Code);
        Assert.Equal(road[1], independent.At);
    }

    private static Snapshot AdvanceTo(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static FieldInfo Field(string name) =>
        typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static T Field<T>(World world, string name) => (T)Field(name).GetValue(world)!;

    // Two independent builders with wells. The buyer's fruit grows faster and the
    // roof is older. The residents must pack, walk, sell, restock and repair it.
    private static World TwoCamps(RuleSet rules = RuleSet.ReturnMarkets, int start = 400)
    {
        var world = new World(1421, rules: rules);
        Field("tick").SetValue(world, start);
        var people = Field<Person[]>(world, "people")[..2];
        Field("people").SetValue(world, people);
        var patches = Field<Patch[]>(world, "patches");
        var camps = Field<List<Camp>>(world, "camps");
        ImmutableList<Cell> road = [Market, new(-49, 20), new(-48, 20), Home];
        patches[0] = new(0, "Pears", Home, 4, 4, 6);
        patches[1] = new(1, "Pears", Market, 1, 4, 18);
        Settle(0, Home, 110, [new(0, new(-47, 21), 220)]);
        Settle(1, Market, 399, [new(1, new(-50, 21), 220), new(1, new(-50, 22), 250)]);
        people[0] = people[0] with { Road = new(0, 20, road) { Stop = new(0, 1) } };
        return world;

        void Settle(int id, Cell site, int built, CampPole[] poles)
        {
            camps.Add(new(site, id, 20, start, 10, 168)
            {
                Shelter = new(site, [Corner.NW, Corner.NE], 0, false,
                    [new(PartKind.Beam, Corner.NW, Corner.NE, id, built - 1),
                     new(PartKind.Roof, Corner.NW, Corner.NE, id, built)]),
                Well = new(id, 20),
                Woodpile = poles
            });
            people[id] = people[id] with
            {
                At = site,
                Trail = [.. road],
                Hunger = 1,
                Fatigue = 1,
                Thirst = 1,
                BornAt = -45 * Frontier.HoursPerYear,
                Base = new(site, id, 20),
                Lesson = new(1, null),
                Pursuit = new(Ambition.Build, 1),
                Goal = new(Act.Rested, "Under the roof.", start),
                Memory = [new(id, patches[id].Portions, start)]
            };
        }
    }
}
