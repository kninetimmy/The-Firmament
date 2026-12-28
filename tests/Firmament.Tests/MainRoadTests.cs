using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class MainRoadTests
{
    private static readonly Cell Bank = new(12, 7);
    private static readonly Cell Approach = new(11, 7);
    private static readonly Cell Square = new(10, 7);

    // Tired residents walk back from the river, sleep under the shared roof,
    // then need water again. Neither walk is supplied as a plan or a road.
    private static Snapshot Homeward(int count = 3, bool hall = true, RuleSet rules = RuleSet.TownCenters)
    {
        var state = new World(2326, rules: rules).Observe();
        var area = state.Ecology!.Index(Square);
        state.Ecology.Regions[area] = state.Ecology.Regions[area] with { Horses = 0, Goats = 0 };
        var locals = state.People.Take(count).Select(p => new Person(p.Id, p.Name, new(7 + p.Id, 5), Bank,
            0, 30, 23, [new(0, 1, 9)], new(Act.ReturnToCamp, "Heading back from the riverbank.", 9, 0), 0)
        {
            BornAt = -18 * Frontier.HoursPerYear,
            Base = new(Square, 0, 3),
            Pursuit = new(Ambition.Provide, 1),
            LastTrekAt = 9
        }).ToArray();
        var roof = new ShelterPlot(Square, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 4), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 5)]);
        var camp = new Camp(Square, 0, 2, 9, 8, 168)
        {
            Shelter = roof,
            Commons = new(0, 6),
            Hall = hall ? new(0, 8, 1, new(0, Bank, 7)) : null
        };
        return state with
        {
            Tick = 9,
            People = locals,
            Patches = [new(0, "Last pear", Square, 1, 1, 12), new(1, "Orchard", new(10, 8), 6, 6, 12)],
            Shelters = locals.Select(p => new ShelterPlot(p.Home, [], 2, false, [])).ToArray(),
            Camps = [camp],
            Fire = new(0, 2, 6, 2),
            Events = []
        };
    }

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TwoWalkedStepsSurviveReopeningAndThreeVisitsNeedAVoteAndAWorkingHour()
    {
        var world = Resume(Homeward());
        var midway = Reach(world, 10);
        Assert.All(midway.People, p => Assert.Equal(Approach, p.At));
        Assert.Null(midway.Camps![0].MainRoad);
        var reopened = Resume(midway);
        var arrived = Reach(world, 11);
        Assert.All(arrived.People, p => Assert.Equal(Square, p.At));
        var path = arrived.Camps![0].MainRoad!;
        Assert.Equal([Bank, Approach, Square], path.Course);
        Assert.Equal(3, path.Trips);
        Assert.Equal([0, 1, 2], arrived.Events.Where(e => e.Code == Act.WorePath).Select(e => e.PersonId));

        var voted = Reach(world, 16);
        Assert.Null(voted.Camps![0].MainRoad!.OpenedAt);
        Assert.Equal(16, voted.Camps[0].Hall!.RoadApprovedAt);
        var built = Reach(world, 17);
        var road = built.Camps![0].MainRoad!;
        Assert.Equal(17, road.OpenedAt);
        var builder = built.People[road.BuilderId!.Value];
        Assert.Equal(Act.BuiltMainRoad, builder.Goal.Code);
        Assert.Equal(voted.People[builder.Id].Fatigue + 3, builder.Fatigue);
        Assert.Contains("hour 16", builder.Goal.Reason);
        Assert.Equal(JsonSerializer.Serialize(built), JsonSerializer.Serialize(Reach(reopened, 17)));

        var first = Reach(world, 18);
        var second = Reach(world, 19);
        Assert.Equal(Approach, first.People[builder.Id].At);
        Assert.Equal(Bank, second.People[builder.Id].At);
        Assert.Equal(Act.SeekWater, second.People[builder.Id].Goal.Code);
        Assert.Equal(builder.Fatigue, second.People[builder.Id].Fatigue);
        Assert.Equal([18, 19], second.Events.Where(e => e.PersonId == builder.Id && e.Code == Act.UsedMainRoad &&
            e.CampSite == Square && e.Detail.Contains("hour 17")).Select(e => e.Tick));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void NeitherTwoVisitsNorAnUnapprovedPathCanSaveEffort(int count, bool hall)
    {
        var world = Resume(Homeward(count, hall));
        var waiting = Reach(world, 17);
        Assert.Equal(count, waiting.Camps![0].MainRoad!.Trips);
        Assert.Null(waiting.Camps[0].MainRoad!.OpenedAt);
        var thirsty = Reach(world, 19);
        Assert.Equal(Bank, thirsty.People[0].At);
        Assert.Equal(waiting.People[0].Fatigue + 2, thirsty.People[0].Fatigue);
        Assert.DoesNotContain(thirsty.Events, e => e.Code is Act.BuiltMainRoad or Act.UsedMainRoad);
    }

    [Fact]
    public void StoppingToPickFruitInterruptsTheApproach()
    {
        var state = Homeward(count: 1, hall: false);
        state.People[0] = state.People[0] with { Hunger = World.Hungry - 2 };
        var world = Resume(state);
        Assert.Equal(Bank, Reach(world, 10).People[0].MainRoadFrom);
        var meal = Reach(world, 11);
        Assert.Equal(Act.Ate, meal.People[0].Goal.Code);
        Assert.Null(meal.People[0].MainRoadFrom);
        var arrival = Reach(world, 12);
        Assert.Equal(Square, arrival.People[0].At);
        Assert.Null(arrival.Camps![0].MainRoad);
    }

    [Fact]
    public void AShorterVisitDoesNotSupplyTheMissingFirstStep()
    {
        var state = Homeward();
        state.People[0] = state.People[0] with { At = Approach };
        var arrived = Reach(Resume(state), 11);
        Assert.All(arrived.People, p => Assert.Equal(Square, p.At));
        Assert.Equal(2, arrived.Camps![0].MainRoad!.Trips);
        Assert.DoesNotContain(arrived.Events, e => e.PersonId == 0 && e.Code == Act.WorePath);
    }

    [Fact]
    public void RuinTakesTheRoadBeforeTheNextStep()
    {
        var built = Reach(Resume(Homeward()), 17);
        built.Camps![0] = built.Camps[0] with { DecayHours = 1 };
        var ruined = Reach(Resume(built), 18);
        Assert.Null(ruined.Camps![0].MainRoad);
        Assert.Contains(ruined.Events, e => e.Code == Act.LostMainRoad && e.Tick == 18 && e.CampSite == Square);
        Assert.DoesNotContain(ruined.Events, e => e.Code == Act.UsedMainRoad);
    }

    [Fact]
    public void EarlierRulesDoNotRememberStepsAndCheckpointsCannotInventThem()
    {
        var earlier = Reach(Resume(Homeward(hall: false, rules: RuleSet.FoodTallies)), 11);
        Assert.Null(earlier.Camps![0].MainRoad);
        Assert.DoesNotContain("MainRoad", JsonSerializer.Serialize(earlier));

        var state = Homeward();
        state.People[0] = state.People[0] with { MainRoadFrom = new(13, 7) };
        Assert.Throws<InvalidDataException>(() => Resume(state));
        var arrived = Reach(Resume(Homeward()), 11);
        var path = arrived.Camps![0].MainRoad!;
        foreach (var invalid in new[]
        {
            path with { Course = [Bank, Square] },
            path with { Course = [Square, Approach, Square] },
            path with { Course = [Bank, new(9, 7), Square] },
            path with { OpenedAt = 11, BuilderId = 0 }
        })
        {
            arrived.Camps[0] = arrived.Camps[0] with { MainRoad = invalid };
            Assert.Throws<InvalidDataException>(() => Resume(arrived));
        }
    }
}
