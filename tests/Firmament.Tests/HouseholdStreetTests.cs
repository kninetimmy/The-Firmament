using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HouseholdStreetTests
{
    private static readonly Cell Roof = new(700, 100);
    private static readonly Cell East = new(701, 100);
    private static readonly Cell South = new(700, 101);
    private static readonly Cell CornerPlot = new(701, 101);
    private static readonly Cell Beyond = new(700, 102);
    private static readonly Cell West = new(699, 100);

    private static Snapshot Household(RuleSet rules = RuleSet.SettlementStreets)
    {
        var start = new World(2326, rules: rules).Observe();
        var land = new Frontier(start.Seed, true, true);
        int hour = (7 + land.Sample(Roof.X, Roof.Y, 33) % 21) * 24;
        var parent = start.People[0] with
        {
            At = Roof,
            Home = Roof,
            Base = new(Roof, 0, 5),
            BornAt = -25 * Frontier.HoursPerYear,
            Goal = new(Act.UnderRoof, "Home for family day.", hour),
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Pursuit = new(Ambition.Provide, 0),
            LastTrekAt = hour - 5,
            Memory = [new(0, 4, hour)],
            Trail = [Roof, South]
        };
        var camp = new Camp(Roof, 0, 5, hour, 10, 168)
        {
            Commons = new(0, 10),
            Shelter = new(Roof, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 13)])
        };
        return start with
        {
            Tick = hour,
            People = [parent],
            Fire = new(0, 1, 5, 0),
            Patches = [new(0, "Hill pears", Roof, 4, 4, 0)],
            Shelters = [land.Bed(Roof)],
            Camps = [camp],
            Events = []
        };
    }

    private static Snapshot Next(Snapshot before)
    {
        var world = new World(before.Seed, rules: before.Level);
        World.ReplayIndex.Resume(world, before);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AParentKeepsTheThroughPathClearAndTeachesOnlyTheWalkToThePlotBesideIt()
    {
        var earlier = Household(RuleSet.StreetAccess);
        earlier.People[0] = earlier.People[0] with { Trail = [Roof, South, CornerPlot] };
        Assert.Equal(East, Next(earlier).People[1].Home);
        var before = Household();
        before = before with
        {
            Footpaths = [new(Roof, East, 4, before.Tick, 0, 12), new(East, new(702, 100), 3, before.Tick, 0, 12)]
        };
        // Seeing a path is not a map of the land beyond it.
        Assert.Equal(South, Next(before).People[1].Home);
        before.People[0] = before.People[0] with { Trail = [Roof, South, CornerPlot] };
        var after = Next(before);
        var child = after.People[1];
        Assert.Equal(CornerPlot, child.Home);
        Assert.Equal(Roof, child.At);
        Assert.Equal([Roof, South, CornerPlot], child.Trail!);
        Assert.True(child.Streets.IsDefault);
        Assert.Empty(child.Memory);
        foreach (var code in new[] { Act.Born, Act.Welcome })
        {
            var entry = Assert.Single(after.Events, e => e.Code == code);
            Assert.Contains("(701, 101) via (700, 101)", entry.Detail);
            Assert.Contains("worn path at (701, 100)", entry.Detail);
        }
    }

    [Theory]
    [InlineData("road")]
    [InlineData("another home")]
    [InlineData("drinking water")]
    [InlineData("fruit")]
    [InlineData("granary")]
    [InlineData("called for help")]
    public void AnUnseenOpportunityDoesNotChangeTheAddress(string opportunity)
    {
        var before = Household();
        int hour = before.Tick;
        before = before with
        {
            Camps = [.. before.Camps!, new Camp(Beyond, 0, 5, hour, 5, 168)
            {
                Shelter = before.Camps[0].Shelter! with { Site = Beyond },
                Well = new(0, 10)
            }],
            Patches = [before.Patches[0] with { Site = West }, new(1, "Wild pears", Beyond, 3, 4, 0)]
        };
        Assert.Equal(East, Next(before).People[1].Home);
        var parent = before.People[0];
        before.People[0] = opportunity switch
        {
            "road" => parent with { Streets = [new(Beyond, Footing.Open, 0, 1, 0)] },
            "another home" => parent with { Streets = [new(Beyond, Footing.Roof, 0, 0, 0, 1)] },
            "drinking water" => parent with { KnownWells = [Beyond] },
            "fruit" => parent with { Memory = [.. parent.Memory, new(1, 3, hour - 1)] },
            "granary" => parent with
            {
                Sites = [new(Beyond, hour - 1, false) { Roofed = true, FoodTally = new(0, hour - 2, 3, hour + 20) }]
            },
            _ => parent with { Sites = [new(Beyond, hour - 1, false) { Roofed = true, Work = TownTrade.Drying }] }
        };
        var after = Next(before);
        Assert.Equal(South, after.People[1].Home);
        Assert.Contains(opportunity, after.People[0].Goal.Reason);
    }

    [Fact]
    public void AThroughPlotStaysAvailableUntilThereIsAWalkToADifferentSite()
    {
        var before = Household();
        var further = new Cell(700, 103);
        before.People[0] = before.People[0] with { Trail = [Roof, South, further] };
        before = before with
        {
            Footpaths = [new(Roof, East, 4, before.Tick, 0, 12), new(East, new(702, 100), 3, before.Tick, 0, 12)],
            Patches = [.. before.Patches, new(1, "South pears", South, 2, 4, 0),
                new(2, "West pears", West, 2, 4, 0), new(3, "Wild pears", Beyond, 2, 4, 0)],
            Camps = [.. before.Camps!, new Camp(new(700, 99), 0, 5, before.Tick, 1, 168)
            {
                Shelter = new(new(700, 99), [], 2, false, [])
            }]
        };
        var after = Next(before);
        Assert.Equal(East, after.People[1].Home);
        Assert.Contains("through route", after.People[1].Goal.Reason);
        before.People[0] = before.People[0] with { Trail = [Roof, South, Beyond, further] };
        var child = Next(before).People[1];
        Assert.Equal(further, child.Home);
        Assert.Equal([Roof, South, Beyond, further], child.Trail!);
        Assert.Contains("3 steps from the meeting place", child.Goal.Reason);
    }

    [Fact]
    public void TheDoorTurnsTowardTheWornPathButNotAwayFromAPavedLane()
    {
        Snapshot Plan(RuleSet level, bool paved = false)
        {
            var state = Household(level);
            var builder = state.People[0] with
            {
                Base = null,
                Lesson = new(2, null),
                Trail = [Roof, East],
                Goal = new(Act.Rested, "Ready to build.", 35)
            };
            var lane = new Camp(West, 0, 4, 35, 8, 168)
            {
                Shelter = new(West, [], 2, false, []),
                Freight = new(3, 12, 14),
                Roadworks = new(18),
                Street = new(Roof, 3, 17, 21)
            };
            return Next(state with
            {
                Tick = 35,
                People = [builder],
                Camps = paved ? [lane] : [],
                Footpaths = level.HasSettlementStreets ? [new(South, Beyond, 3, 31, 0, 31)] : null
            });
        }
        Assert.Equal(Corner.NE, Plan(RuleSet.StreetAccess).Shelters![0].Plan!.DoorEdge);
        var after = Plan(RuleSet.SettlementStreets);
        Assert.Equal(Corner.SE, after.Shelters![0].Plan!.DoorEdge);
        Assert.Contains(after.Events, e => e.Code == Act.PlannedHome && e.Detail.Contains("worn path at (700, 101)"));
        var paved = Plan(RuleSet.SettlementStreets, paved: true);
        Assert.Equal(Corner.SW, paved.Shelters![0].Plan!.DoorEdge);
        Assert.Contains("paved at hour 21", paved.People[0].Goal.Reason);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void APrivateBirthDoesNotTriggerANewHeadcountAtTheMeetingPlace(bool countedEarlier, int expected)
    {
        var state = Household();
        var camp = state.Camps![0];
        var parent = state.People[0];
        var other = new Cell(800, 100);
        // With only one portion at the other camp, this parent counts everyone and defers.
        var first = parent with
        {
            Home = other,
            At = other,
            BirthHome = Roof,
            Base = new(other, 1, 5),
            Trail = [other],
            Memory = [new(1, 1, state.Tick)]
        };
        var privateParent = parent with { Id = countedEarlier ? 1 : 0, Base = null };
        var last = parent with { Id = privateParent.Id + 1, BirthHome = Roof, Home = new(700, 110) };
        var earlier = camp with { Site = other, Shelter = camp.Shelter! with { Site = other } };
        var next = Next(state with
        {
            People = countedEarlier ? [first, privateParent, last] : [privateParent, last],
            Shelters = countedEarlier ? [earlier.Shelter!, camp.Shelter!, state.Shelters![0]] :
                [camp.Shelter!, state.Shelters![0]],
            Camps = [camp, earlier],
            Patches = [state.Patches[0] with { Portions = 3 }, new(1, "Other pears", other, 1, 1, 0)]
        });
        Assert.Equal(expected, next.Events.Count(e => e.Code == Act.Born));
        Assert.Contains(next.Events, e => e.PersonId == privateParent.Id && e.Code == Act.Welcome);
        Assert.Contains(next.Events, e => e.PersonId == last.Id && e.Code == (countedEarlier ? Act.Welcome : Act.DeferredFamily));
    }
}
