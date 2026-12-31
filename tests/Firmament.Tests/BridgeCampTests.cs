using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class BridgeCampTests
{
    // The bend beside Eira's reserved plot in the hour-55992 save.
    private const int Seed = 94638972;
    private static readonly Cell Bank = new(10118, -1731);
    private static readonly Cell Deck = new(10117, -1731);
    private static readonly Cell Landing = new(10117, -1730);
    private static readonly Cell Side = new(10117, -1732);
    private static readonly BridgePath Span = new(Bank, Deck, Landing);
    private static readonly Frontier Land = new(Seed, true, true);

    private static Snapshot Crossing(RuleSet rules)
    {
        var state = new World(Seed, rules: rules).Observe();
        var walker = state.People[0] with
        {
            Home = Landing,
            At = Deck,
            Trail = [Landing, Deck, Bank],
            KnownBridges = [Span],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 40,
            Memory = [new(0, 3, 33)],
            Goal = new(Act.Ate, "Ate pears from the bank.", 33, 0)
        };
        var bridge = new Camp(Bank, 0, 1, 33, 5, 168)
        {
            Roadworks = new(2, new(Deck, Landing, 3)),
            Shelter = Land.Bed(Bank)
        };
        return state with
        {
            Tick = 33,
            People = [walker],
            Camps = [bridge],
            Shelters = [Land.Bed(Landing)],
            Patches = [new(0, "Wild pears", Bank, 3, 4, 0)],
            Events = [],
            Fire = new(0, 1, 5, 0)
        };
    }

    private static World Resume(Snapshot before, bool verified = false)
    {
        var world = new World(before.Seed, rules: before.Level);
        World.ReplayIndex.Resume(world, before, verified);
        return world;
    }

    private static Snapshot Next(Snapshot before)
    {
        var world = Resume(before);
        world.Advance();
        return world.Observe();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoppingOnTheDeckDoesNotClearABed(bool timber)
    {
        Snapshot Stop(RuleSet rules)
        {
            var state = Crossing(rules);
            if (timber)
                state.People[0] = state.People[0] with
                {
                    Expedition = new(32, Landing),
                    Goal = new(Act.SeekWood, "Looking for timber.", 32)
                };
            return Next(state);
        }

        Assert.Contains(Stop(RuleSet.LimitedPopulation).Camps!, c => c.Site == Deck);
        var after = Stop(RuleSet.DryLandCamps);
        Assert.DoesNotContain(after.Camps!, c => c.Site == Deck);
        Assert.Null(after.People[0].Base);
        Assert.True(after.People[0].Fatigue < 40);
        Assert.DoesNotContain(after.Events, e => e.Code is Act.Adopt or Act.Camped);
    }

    [Fact]
    public void ARiverStopOnTheDeckLeavesNoStoneRing()
    {
        var state = Crossing(RuleSet.DryLandCamps);
        state.People[0] = state.People[0] with { Trip = new(32, new(0, 32), [Landing, Deck]) };
        var after = Next(state);
        Assert.DoesNotContain(after.Camps!, c => c.Site == Deck);
        var stop = Assert.Single(after.Events, e => e.Code == Act.Waycamp);
        Assert.DoesNotContain("stone ring", stop.Detail);
    }

    private static Snapshot Stranded(RuleSet rules = RuleSet.ShoreCaulking)
    {
        var state = Crossing(rules);
        state.People[0] = state.People[0] with
        {
            Name = "Eira Cove",
            Home = Side,
            At = Landing,
            Trail = [Deck, Side, Bank, Landing],
            Goal = new(Act.Drank, "Drank at the well.", 33)
        };
        state.Shelters![0] = Land.Bed(Side);
        return state;
    }

    [Theory]
    [InlineData(RuleSet.ShoreCaulking)]
    [InlineData(RuleSet.DryLandCamps)]
    public void AnUnreachablePlotCostsARestWithoutInventingAnExit(RuleSet rules)
    {
        var state = Stranded(rules);
        var after = Next(state);
        var eira = after.People[0];
        Assert.Equal(Act.RestedOnTrail, eira.Goal.Code);
        Assert.Equal(Landing, eira.At);
        Assert.Equal(Side, eira.Home);
        Assert.True(eira.Fatigue < 40);
        Assert.Equal(state.People[0].Trail, eira.Trail);
        Assert.Contains(after.Events, e => e.Code == Act.RestedOnTrail && e.Detail.Contains("home"));
        Assert.Null(Valley.Route(after.Terrain, eira, Side, 0, true));

        // Once the walker knows the corner, the normal walk wins again.
        after.People[0] = eira with { Trail = [.. eira.Trail!, new(Bank.X, Side.Y)] };
        var returning = Next(after).People[0];
        Assert.Equal(Act.ReturningToCover, returning.Goal.Code);
        Assert.Equal(Deck, returning.At);
    }

    [Fact]
    public void AWalkerCanRestWhenTheSharedBedIsCutOff()
    {
        var state = Stranded();
        state.People[0] = state.People[0] with { Home = Landing, Base = new(Side, 0, 10) };
        state.Shelters![0] = Land.Bed(Landing);
        state = state with { Camps = [.. state.Camps!, new(Side, 0, 5, 30, 3, 168) { Shelter = Land.Bed(Side) }] };
        var p = Next(state).People[0];
        Assert.Equal(Act.RestedOnTrail, p.Goal.Code);
        Assert.Equal(Landing, p.At);
        Assert.True(p.Fatigue < 40);
    }

    [Fact]
    public void NearbyFoodAndWaterCanSupportANewBedWhenHomeIsCutOff()
    {
        var state = Stranded();
        state.Patches[0] = state.Patches[0] with { Site = new(Landing.X, Landing.Y + 1) };
        state.People[0] = state.People[0] with { Goal = new(Act.Ate, "Ate pears.", 33, 0) };
        var p = Next(state).People[0];
        Assert.Equal(Act.Adopt, p.Goal.Code);
        Assert.Equal(Landing, p.Base!.Site);
        Assert.Equal(Side, p.Home);
    }

    [Theory]
    [InlineData(Act.Carrying, Act.LostEmber)]
    [InlineData(Act.HaulingTimber, Act.EndedSearch)]
    [InlineData(Act.CarryingFood, Act.AteRation)]
    public void AnUnreachableDestinationEndsTheDelivery(Act job, Act result)
    {
        var state = Stranded();
        var p = state.People[0];
        state.People[0] = job switch
        {
            Act.Carrying => p with { Ember = new(0, Side, 33) },
            Act.HaulingTimber => p with { TimberFrom = Bank, Lesson = new(2, null) },
            _ => p with { Provision = new(0, 33) }
        };
        var after = Next(state).People[0];
        Assert.Equal(result, after.Goal.Code);
        Assert.Equal(Landing, after.At);
        Assert.Null(after.TimberFrom);
        Assert.Null(after.Ember);
        Assert.Null(after.Provision);
    }

    [Fact]
    public void AMealAtAnUnreachableBedStaysThereWhileTheWalkerEatsLocalFruit()
    {
        var state = Stranded();
        state.Shelters![0] = TownHallTests.MeetingPlace().Camps![0].Shelter! with { Site = Side };
        state.Patches[0] = state.Patches[0] with { Site = new(Landing.X, Landing.Y + 1) };
        state.People[0] = state.People[0] with { Hunger = World.Hungry, Provision = new(0, 30, 31) };
        var after = Next(state).People[0];
        Assert.Equal(Act.Ate, after.Goal.Code);
        Assert.Equal(state.People[0].Provision, after.Provision);
        Assert.Equal(Landing, after.At);
    }

    private static Snapshot BridgeRoof(RuleSet rules)
    {
        var state = Crossing(rules);
        var meeting = TownHallTests.MeetingPlace(rules: rules);
        var camp = meeting.Camps![0] with
        {
            Site = Deck,
            Shelter = meeting.Camps[0].Shelter! with { Site = Deck },
            LastUsed = 33,
            MainRoad = null,
            Woodpile = null
        };
        return state with
        {
            Camps = [camp, state.Camps![0]],
            People = meeting.People.Select(p => p with
            {
                At = Deck,
                Home = Bank,
                Base = new(Deck, 0, 5),
                Trail = [Bank, Deck],
                KnownBridges = [Span]
            }).ToArray(),
            Shelters = [Land.Bed(Bank), Land.Bed(Bank)]
        };
    }

    [Fact]
    public void FamilyDayCannotPromiseAPlotOffTheSideOfTheBridge()
    {
        Snapshot FamilyDay(RuleSet rules, bool blockLanding = true)
        {
            var roof = BridgeRoof(rules);
            int hour = (7 + Land.Sample(Bank.X, Bank.Y, 33) % 21) * 24;
            var parent = roof.People[0] with
            {
                BornAt = -25 * Frontier.HoursPerYear,
                Goal = new(Act.UnderRoof, "Home for family day.", hour),
                LastTrekAt = hour - 5,
                Memory = [new(0, 4, hour)]
            };
            var camp = roof.Camps![0] with { LastUsed = hour, Commons = null, Mandate = null, Reserve = null };
            return Next(roof with
            {
                Tick = hour,
                People = [parent],
                Camps = [camp, roof.Camps[1]],
                Shelters = [Land.Bed(Bank)],
                Patches = [new(0, "Pears", blockLanding ? Landing : Bank, 4, 4, 0)]
            });
        }

        var earlier = FamilyDay(RuleSet.LimitedPopulation);
        Assert.False(earlier.People[0].AllowsBridgeStep(Deck, earlier.People[1].Home));
        var after = FamilyDay(RuleSet.DryLandCamps);
        Assert.Single(after.People);
        Assert.Contains(after.Events, e => e.Code == Act.NoFamilyPlot);
        var child = FamilyDay(RuleSet.DryLandCamps, blockLanding: false).People[1];
        Assert.Equal(Landing, child.Home);
        Assert.Equal([Deck, Landing], child.Trail!);
    }

    [Fact]
    public void TheFirstTerritorialMarkMustBeOnLandToo()
    {
        var after = Next(BridgeRoof(RuleSet.DryLandCamps));
        Assert.Null(after.Camps![0].Territory);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.NamedTerritory);
        Resume(after);
    }

    [Fact]
    public void OnlyVerifiedEarlierHistoryCanKeepTheOriginalBridgeSeat()
    {
        var earlier = Next(BridgeRoof(RuleSet.ShoreCaulking));
        var seat = earlier.Camps![0];
        var territory = Assert.IsType<Territory>(seat.Territory);
        Assert.Equal(Deck, Assert.Single(territory.Claims).Site);
        Assert.Throws<InvalidDataException>(() => Resume(earlier));
        Resume(earlier, verified: true);
        Assert.Throws<InvalidDataException>(() => World.Restore(earlier));
        Assert.Throws<InvalidDataException>(() => Resume(earlier with { Camps = [seat] }, verified: true));
        var current = earlier with { Rules = RuleSet.DryLandCamps.Label(), PopulationLimit = World.MaxPopulation };
        Assert.Throws<InvalidDataException>(() => Resume(current, verified: true));
    }
}
