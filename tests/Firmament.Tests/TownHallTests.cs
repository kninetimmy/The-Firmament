using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TownHallTests
{
    private static readonly Cell Bank = new(15064, -7680);

    internal static Snapshot MeetingPlace(int trips = 3, int count = 2, RuleSet rules = RuleSet.TownCenters)
    {
        var initial = new World(2326, rules: rules).Observe();
        var land = new Frontier(initial.Seed, true, true);
        var residents = initial.People.Take(count).Select(p => p with
        {
            At = Bank,
            Home = Bank,
            Base = new(Bank, 0, 5),
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Trail = [Bank],
            Memory = [new(0, 4, 19)],
            Goal = new(Act.AtCamp, "At the shared roof.", 19),
            Lesson = new(2, null),
            Pursuit = new(Ambition.Provide, 1)
        }).ToArray();
        var roof = new ShelterPlot(Bank, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        var approach = (from via in land.Neighbors(Bank)
                        where !Frontier.Water(land.Terrain(via))
                        from start in land.Neighbors(via)
                        where start != Bank && !Frontier.Water(land.Terrain(start))
                        select new MainRoad([start, via, Bank], trips, 19)).First();
        var camp = new Camp(Bank, 0, 4, 19, 12, 168)
        {
            Shelter = roof,
            Commons = new(0, 12),
            Mandate = new(0, 10, 2, 0),
            Woodpile = [new(0, Bank, 14), new(1, approach.Course[1], 15)],
            Reserve = [new(0, new(0, 16, 16)), new(1, new(0, 17, 17))],
            MainRoad = rules.HasTownCenters ? approach : null
        };
        return initial with
        {
            Tick = 19,
            People = residents,
            Camps = [camp],
            Shelters = residents.Select(p => land.Bed(p.Home)).ToArray(),
            Patches = [new(0, "Riverbank pears", Bank, 4, 4, 12)],
            Fire = new(0, 1, 5, 0),
            Events = []
        };
    }

    private static World Resume(Snapshot state, int workers = 1)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot Next(World world)
    {
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TwoResidentsRaiseOnePostAndMarkTheRoadOnSeparateHours()
    {
        var before = MeetingPlace();
        var poles = before.Camps![0].Woodpile!;
        var world = Resume(before);
        var built = Next(world);
        var hall = new TownHall(0, 20, 1, poles[1]);
        Assert.Equal(hall, built.Camps![0].Hall);
        Assert.Equal(poles[0], Assert.Single(built.Camps[0].Woodpile!));
        Assert.All(built.People, p => Assert.Equal((Act.BuiltTownHall, 2), (p.Goal.Code, p.Fatigue)));
        Assert.Contains(built.Events, e => e.Code == Act.BuiltTownHall && e.Tree == poles[1].Tree && e.CampSite == Bank);

        var pending = Next(world);
        var proposal = hall with { RoadBackerId = 0, RoadBackedAt = 21 };
        Assert.Equal(proposal, pending.Camps![0].Hall);
        Assert.Equal((Act.BackedMainRoad, 3), (pending.People[0].Goal.Code, pending.People[0].Fatigue));
        Assert.Contains("3 trips", pending.People[0].Goal.Reason);
        var approved = Next(world);
        Assert.Equal(proposal with { RoadApproverId = 1, RoadApprovedAt = 22 }, approved.Camps![0].Hall);
        Assert.Null(approved.Camps[0].MainRoad!.OpenedAt);
        Assert.Equal(Act.ApprovedMainRoad, approved.People[1].Goal.Code);
        Assert.Contains("hour 21", approved.People[1].Goal.Reason);
        var reopened = Next(Resume(pending, workers: 2));
        Assert.Equal(approved.Camps[0].Hall, reopened.Camps![0].Hall);
        Assert.Equal(approved.Events, reopened.Events);
    }

    [Fact]
    public void AResidentNextDoorCanHelpButPaysForTheVisit()
    {
        var state = MeetingPlace();
        var camp = state.Camps![0];
        var door = camp.MainRoad!.Course[1];
        var next = new Camp(door, 1, 4, 19, 8, 168) { Shelter = camp.Shelter! with { Site = door } };
        state.People[1] = state.People[1] with { At = door, Base = new(door, 0, 5), Trail = [Bank, door] };
        var built = Next(Resume(state with { Camps = [camp, next] }));
        Assert.Equal(1, built.Camps![0].Hall!.HelperId);
        var helper = built.People[1];
        Assert.Equal((Act.BuiltTownHall, 3, door), (helper.Goal.Code, helper.Fatigue, helper.At));
    }

    [Theory]
    [InlineData("no timber")]
    [InlineData("no cover")]
    [InlineData("too tired")]
    [InlineData("child")]
    public void AMeetingPlaceAloneCannotSupplyTheWork(string reason)
    {
        var state = MeetingPlace();
        var camp = state.Camps![0];
        var roof = camp.Shelter!;
        var helper = state.People[1];
        switch (reason)
        {
            case "no timber": state.Camps[0] = camp with { Woodpile = null }; break;
            case "no cover": state.Camps[0] = camp with { Shelter = roof with { Parts = roof.Parts[..^1] } }; break;
            case "too tired": state.People[1] = helper with { Fatigue = 22 }; break;
            case "child": state.People[1] = helper with { BornAt = 18, ParentId = 0, Lesson = null }; break;
            default: throw new ArgumentOutOfRangeException(nameof(reason));
        }
        var after = Next(Resume(state));
        Assert.Null(after.Camps![0].Hall);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.BuiltTownHall);
    }

    [Fact]
    public void EvenWithTwoFreeWorkersAMealComesFirst()
    {
        var state = MeetingPlace(count: 3);
        state.People[2] = state.People[2] with { Hunger = World.Hungry - 1 };
        var after = Next(Resume(state));
        Assert.Null(after.Camps![0].Hall);
        Assert.Equal(0, after.People[2].Hunger);
    }

    [Fact]
    public void NeitherTwoTripsNorOneSignerCanAuthorizeTheRoad()
    {
        var quiet = Resume(MeetingPlace(trips: 2));
        var built = Next(quiet);
        Assert.NotNull(built.Camps![0].Hall);
        Assert.Equal(built.Camps[0].Hall, Next(quiet).Camps![0].Hall);

        var busy = Resume(MeetingPlace());
        busy.Advance();
        var pending = Next(busy);
        pending.People[1] = pending.People[1] with { Thirst = 48 };
        var delayed = Next(Resume(pending));
        Assert.Equal(Act.Drank, delayed.People[1].Goal.Code);
        Assert.Equal(pending.Camps![0].Hall, delayed.Camps![0].Hall);
        Assert.Single(delayed.Events, e => e.Code == Act.BackedMainRoad);
        Assert.DoesNotContain(delayed.Events, e => e.Code == Act.ApprovedMainRoad);
    }

    [Fact]
    public void RuinTakesTheHallAndItsUnfinishedProposal()
    {
        var world = Resume(MeetingPlace());
        world.Advance();
        var pending = Next(world);
        var camp = pending.Camps![0];
        pending.Camps[0] = camp with { DecayHours = 1 };
        var lost = Next(Resume(pending));
        Assert.Null(lost.Camps![0].Hall);
        var entry = Assert.Single(lost.Events, e => e.Code == Act.LostTownHall);
        Assert.Equal(camp.Hall!.BuilderId, entry.PersonId);
        Assert.Equal(Bank, entry.CampSite);
    }

    [Fact]
    public void ACheckpointCannotTurnOneMarkIntoTwo()
    {
        var world = Resume(MeetingPlace());
        world.Advance();
        world.Advance();
        var saved = Next(world);
        var camp = saved.Camps![0];
        var hall = camp.Hall!;
        saved.Camps[0] = camp with { Hall = hall with { RoadApproverId = hall.RoadBackerId } };
        Assert.Contains("town hall", Assert.Throws<InvalidDataException>(() => Resume(saved)).Message);
        Assert.Contains("town hall", Assert.Throws<InvalidDataException>(() => World.Restore(saved)).Message);
    }

    [Fact]
    public void TheEarlierRulesLeaveTheMeetingPlaceAlone()
    {
        var earlier = Next(Resume(MeetingPlace(rules: RuleSet.FoodTallies)));
        Assert.Null(earlier.Camps![0].Hall);
        Assert.DoesNotContain("\"Hall\"", JsonSerializer.Serialize(earlier.Camps[0]));
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.BuiltTownHall);
    }
}
