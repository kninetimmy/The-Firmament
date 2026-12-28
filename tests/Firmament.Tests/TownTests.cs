using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TownTests
{
    // A roof at an actual fresh bank. Only the first resident needs a drink
    // this hour. The others can observe the waste and later clear it.
    private static readonly Cell Bank = new(15064, -7680);

    private static World Market(int count, bool cleaned = false, bool visitor = false, RuleSet rules = RuleSet.Towns)
    {
        var world = new World(2326, rules: rules);
        var initial = world.Observe();
        var land = new Frontier(2326, true, true);
        var locals = initial.People.Take(count).Select(p => p with
        {
            At = Bank,
            Home = Bank,
            Base = p.Id == 0 && visitor ? null : new CampBase(Bank, 0, 5),
            Thirst = p.Id == 0 && !visitor ? 49 : 0,
            Hunger = 0,
            Fatigue = 0,
            Trail = [Bank],
            Memory = [new(0, 4, 23)],
            Goal = visitor && p.Id == 0 && rules.HasModularHomes
                ? new(Act.VisitedCommons, "Checking the meeting place.", 23)
                : new(Act.Rested, "Ready for the day.", 23),
            Lesson = new(2, null),
            Pursuit = new(Ambition.Provide, 1)
        }).ToArray();
        var roof = new ShelterPlot(Bank, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 1, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 1, 6)]);
        var market = new Camp(Bank, 1, 4, 23, 12, 168)
        {
            Shelter = roof,
            Commons = new(1, 18, CleanedAt: cleaned ? 22 : null),
            Reserve = visitor ? [new(1, new(0, 21, 21)), new(2, new(0, 22, 22))] : null
        };
        World.ReplayIndex.Resume(world, initial with
        {
            Tick = 23,
            People = locals,
            Camps = [market],
            Shelters = locals.Select(p => land.Bed(p.Home)).ToArray(),
            Patches = [new(0, "Riverbank pears", Bank, 4, 4, 12)]
        });
        return world;
    }

    [Theory]
    [InlineData(5, false, true)]
    [InlineData(4, false, false)]
    [InlineData(5, true, false)]
    public void CrowdingAndCareAtTheDrinkingPlaceChangeTheOutcome(int residents, bool cleaned, bool ill)
    {
        var world = Market(residents, cleaned);
        world.Advance();
        var first = world.Observe();
        Assert.Equal(Act.Drank, first.People[0].Goal.Code);
        Assert.Equal(ill, first.People[0].Illness != null);
        Assert.Equal(ill, first.Events.Any(e => e.Code == Act.CrowdedCommons));
        Assert.Equal(ill, first.Events.Any(e => e.Code == Act.FellIll));
        if (!ill) return;

        for (int i = 0; i < 24; i++) world.Advance();
        var end = world.Observe();
        Assert.Null(end.People[0].Illness);
        Assert.Contains(end.Events, e => e.Code == Act.CleanedCommons && e.PersonId != 0 && e.CampSite == Bank);
        Assert.Contains(end.Events, e => e.Code == Act.RecoveredFromIllness && e.PersonId == 0);
    }

    [Fact]
    public void ABuilderLooksNextDoorAndChecksTheRuinBeforeTakingIt()
    {
        var world = new World(2326, rules: RuleSet.Towns);
        var initial = world.Observe();
        var door = Bank with { X = Bank.X - 1 };
        var builder = initial.People[0] with
        {
            At = door,
            Home = door,
            Hunger = 0,
            Fatigue = 0,
            Thirst = 0,
            Memory = [],
            Goal = new(Act.Rested, "Ready to build.", 200),
            Lesson = new(10, null),
            LastTrekAt = 180,
            Trail = [door],
            Sites = [new(Bank, 200, true)]
        };
        var debris = new FallenTimber(80, 3, new(PartKind.Beam, Corner.NW, Corner.NE, 0, 15));
        var site = new Camp(Bank, 0, 12, 32, 3, 48)
        {
            Shelter = new(Bank, [Corner.NW, Corner.NE], 0, false, []),
            Debris = debris
        };
        World.ReplayIndex.Resume(world, initial with
        {
            Tick = 200,
            People = [builder],
            Fire = new Hearth(0, 1, 5, 0),
            Camps = [site],
            Shelters = [new(door, [], 0, false, [])],
            Patches = [new(0, "Riverbank pears", Bank, 4, 4, 12)]
        });
        world.Advance();
        var inspected = world.Observe();
        Assert.Equal(Act.VisitedRuin, inspected.People[0].Goal.Code);
        Assert.Equal(Bank, inspected.People[0].At);
        Assert.Equal(debris, inspected.Camps![0].Debris);
        world.Advance();
        var reclaimed = world.Observe();
        Assert.Equal(Act.ClearedRuin, reclaimed.People[0].Goal.Code);
        Assert.Equal(Bank, reclaimed.People[0].Base!.Site);
        Assert.Null(reclaimed.Camps![0].Debris);
        Assert.Equal(3, reclaimed.Camps[0].Shelter!.Branches);
    }

    [Fact]
    public void AVisitorCountsEveryoneAtTheMeetingPlaceBeforeMovingIn()
    {
        var earlier = Market(7, visitor: true, rules: RuleSet.TownWork);
        earlier.Advance();
        Assert.Equal(Act.Adopt, earlier.Observe().People[0].Goal.Code);
        var crowded = Market(7, visitor: true, rules: RuleSet.FoodTallies);
        crowded.Advance();
        var visitor = crowded.Observe().People[0];
        Assert.Equal(Act.PassedTown, visitor.Goal.Code);
        Assert.Null(visitor.Base);
        var room = Market(6, visitor: true, rules: RuleSet.FoodTallies);
        room.Advance();
        Assert.Equal(Bank, room.Observe().People[0].Base!.Site);
    }

    [Fact]
    public void AVisitorCanSettleAtAStockedMeetingPlace()
    {
        var world = Market(3, visitor: true);
        world.Advance();
        var visitor = world.Observe().People[0];
        Assert.Equal(Act.Adopt, visitor.Goal.Code);
        Assert.Equal(Bank, visitor.Base!.Site);
        Assert.Contains("meeting place", visitor.Goal.Reason);
    }
}
