using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class CartCraftTests
{
    // The river bends here. A single deck reaches dry ground around the corner.
    private static readonly Cell Bank = new(12, 5);
    private static readonly Cell Deck = new(12, 4);
    private static readonly Cell Landing = new(11, 4);
    private static readonly Cell Approach = new(11, 5);

    private static Snapshot Yard(RuleSet level)
    {
        var state = CampAt(level);
        var camp = state.Camps![0];
        var bed = camp.Shelter! with { Site = Bank };
        var resident = state.People[0] with
        {
            At = Bank,
            Home = Bank,
            Base = new(Bank, 0, 4),
            Trail = [Bank],
            Hunger = 0,
            LastPotFiredAt = null,
            Goal = new(Act.AtCamp, "By the cart.", state.Tick)
        };
        camp = camp with
        {
            Site = Bank,
            Shelter = bed,
            Woodpile = [new(0, Bank, 504), new(0, Bank, 525)],
            Freight = new(3, 480, 481),
            Roadworks = new(490)
        };
        return state with
        {
            People = [resident],
            Shelters = [bed],
            Camps = [camp],
            Patches = [state.Patches[0] with { Site = Approach }]
        };
    }

    [Fact]
    public void TurningTheAxleCostsMilkAndKeepsTheThirdLoadFromSplittingIt()
    {
        var state = Yard(RuleSet.AxleCare);
        var driver = state.People[0] with { Goal = new(Act.HauledFreight, "Pulled the second load.", 530, 0) };
        var camp = state.Camps![0] with { Freight = new(3, 480, 481, 2), Herd = new(2, 0, 0, 525, 525, null) };
        var before = state with
        {
            People = [driver],
            Camps = [camp],
            Patches = [state.Patches[0] with { Portions = 7, Capacity = 7 }]
        };
        var noCue = Next(state with { Camps = [camp] });
        Assert.Null(noCue.Camps![0].Herd!.MilkedAt);
        Assert.Null(noCue.Camps[0].Freight!.TendedAt);
        var milked = camp with { Herd = camp.Herd! with { MilkedAt = 529 } };
        Assert.Null(Next(before with { Camps = [milked] }).Camps![0].Freight!.TendedAt);

        var serviced = Next(before);
        Assert.Equal(Act.TendedAxle, serviced.People[0].Goal.Code);
        var yard = serviced.Camps![0];
        Assert.Equal(531, yard.Herd!.MilkedAt);
        Assert.Equal(camp.Freight! with { TendedAt = 531, Loads = 0 }, yard.Freight);
        Assert.Equal(camp.Reserve, yard.Reserve);

        // Empty the shelf between trips, not the tree.
        static Snapshot Haul(Snapshot s) => Next(s with { Camps = [s.Camps![0] with { Reserve = null }] });
        var old = Haul(Next(before with { Rules = RuleSet.Nursing.Label() }));
        var third = Haul(serviced);
        Assert.Equal(Act.HauledFreight, third.People[0].Goal.Code);
        Assert.Equal(old.Camps![0].Reserve, third.Camps![0].Reserve);
        Assert.Contains(old.Events, e => e.Code == Act.WornCart);
        Assert.DoesNotContain(third.Events, e => e.Code == Act.WornCart);
        Assert.Equal(1, third.Camps[0].Freight!.Loads);
        var fifth = Haul(Haul(third));
        Assert.Equal(fifth.Tick, Assert.Single(fifth.Events, e => e.Code == Act.WornCart).Tick);
        Assert.Equal(1, fifth.Patches[0].Portions);
    }

    [Fact]
    public void ARememberedDeckAndASparePoleSaveALadenMerchantARestStop()
    {
        var state = Yard(RuleSet.BridgeBracing);
        var worker = state.People[0] with { KnownBridges = [new(Bank, Deck, Landing)] };
        var camp = state.Camps![0] with { Roadworks = new(490, new(Deck, Landing, 498)) };
        var before = state with { People = [worker], Camps = [camp] };
        Assert.Null(Next(state with { Camps = [camp] }).Camps![0].Roadworks!.Bridge!.BracedAt);
        var onePole = camp with { Woodpile = [camp.Woodpile![0]] };
        var shortfall = Next(before with { Camps = [onePole] });
        Assert.Null(shortfall.Camps![0].Roadworks!.Bridge!.BracedAt);
        Assert.Equal(onePole.Woodpile, shortfall.Camps[0].Woodpile);

        var built = Next(before);
        Assert.Equal(Act.BracedBridge, built.People[0].Goal.Code);
        var braced = built.Camps![0];
        Assert.Equal(camp.Woodpile[0], Assert.Single(braced.Woodpile!));
        Assert.Equal(531, braced.Roadworks!.Bridge!.BracedAt);

        var market = new Cell(10, 4);
        var trip = new Caravan("Carrying fruit to market.", [Bank],
            [new(0, 519) { DriedAt = 520 }, new(0, 521) { DriedAt = 522 }, new(0, 523) { DriedAt = 524 }],
            Drinks: 3)
        { Trade = new(2) };
        var merchant = worker with
        {
            Id = 1,
            Name = "Merchant",
            At = Deck,
            Trail = [Bank, Deck],
            Fatigue = 22,
            Road = new(0, 510, [market, Landing, Deck, Bank]) { Stop = new(0, 505) },
            Trek = new(528, Bank, 1, null, null, 0, Bank) { Caravan = trip },
            Goal = new(Act.SetOutToTrade, "On the deck.", 531)
        };
        var crossing = built with
        {
            People = [built.People[0], merchant],
            Shelters = [built.Shelters![0], built.Shelters[0]]
        };
        var steady = Next(crossing);
        var unsteady = Next(crossing with { Camps = [braced with { Roadworks = camp.Roadworks }] });
        Assert.Equal(Landing, steady.People[1].At);
        Assert.Equal(Landing, unsteady.People[1].At);
        Assert.Equal(unsteady.People[1].Fatigue - 1, steady.People[1].Fatigue);
        Assert.Equal(market, Next(steady).People[1].At);
        Assert.Equal(Act.MadeWaystation, Next(unsteady).People[1].Goal.Code);
    }

    [Fact]
    public void WoodenRailsCarryAThirdPortionOnlyAlongTheClearPavedApproach()
    {
        var state = Yard(RuleSet.Wagonways);
        var lane = new Street(Approach, 3, 529, 510);
        var camp = state.Camps![0] with { Street = lane, Reserve = null };
        var before = state with { Camps = [camp] };
        var noSpare = camp with { Woodpile = [camp.Woodpile![0]] };
        var hand = Next(before with { Camps = [noSpare] });
        Assert.Null(hand.Camps![0].Roadworks!.WagonwayAt);
        Assert.Equal(2, hand.Camps[0].Reserve!.Length);
        var quiet = camp with { Street = lane with { Trips = 2, LastTripAt = 505 } };
        Assert.Null(Next(before with { Camps = [quiet] }).Camps![0].Roadworks!.WagonwayAt);

        var built = Next(before);
        Assert.Equal(Act.LaidWagonway, built.People[0].Goal.Code);
        var track = built.Camps![0];
        Assert.Equal(531, track.Roadworks!.WagonwayAt);
        Assert.Equal(camp.Woodpile[0], Assert.Single(track.Woodpile!));
        Assert.Null(track.Reserve);
        var hauled = Next(built);
        Assert.Equal(Act.HauledFreight, hauled.People[0].Goal.Code);
        Assert.Contains("wagonway", hauled.People[0].Goal.Reason);
        Assert.Equal(3, hauled.Camps![0].Reserve!.Length);
        Assert.Equal(hand.Patches[0].Portions - 1, hauled.Patches[0].Portions);
        Assert.Equal(1, hauled.Camps[0].Freight!.Loads);

        var muddy = track with { Street = lane with { RunoffAt = 528 } };
        Assert.Equal(2, Next(built with { Camps = [muddy] }).Camps![0].Reserve!.Length);
        var elsewhere = built with { Patches = [built.Patches[0] with { Site = new(12, 6) }] };
        Assert.Equal(2, Next(elsewhere).Camps![0].Reserve!.Length);
    }

    [Fact]
    public void RailsNeedEnoughFruitToHaulThreeAndLeaveOneOnTheTree()
    {
        var state = Yard(RuleSet.FreightDemand);
        var camp = state.Camps![0] with { Street = new(Approach, 3, 529, 510) };
        var tree = state.Patches[0] with { Portions = 3 };
        var before = state with { Camps = [camp], Patches = [tree] };
        var old = Next(before with { Rules = RuleSet.Territories.Label() });
        Assert.Equal(Act.LaidWagonway, old.People[0].Goal.Code);
        var shortfall = Next(before);
        Assert.Null(shortfall.Camps![0].Roadworks!.WagonwayAt);
        Assert.Equal(camp.Woodpile, shortfall.Camps[0].Woodpile);

        var built = Next(before with { Patches = [tree with { Portions = 4 }] });
        Assert.Equal(Act.LaidWagonway, built.People[0].Goal.Code);
        Assert.Contains(tree.Name, built.People[0].Goal.Reason);
        Assert.Contains("4 portions", built.People[0].Goal.Reason);
        var track = built.Camps![0];
        Assert.Equal(camp.Woodpile![0], Assert.Single(track.Woodpile!));
        Assert.Equal(camp.Reserve, track.Reserve);

        // The shelf need only be clear when the cart goes out.
        var hauled = Next(built with { Camps = [track with { Reserve = null }] });
        Assert.Equal(Act.HauledFreight, hauled.People[0].Goal.Code);
        Assert.Contains("wagonway", hauled.People[0].Goal.Reason);
        Assert.Equal(3, hauled.Camps![0].Reserve!.Length);
        Assert.Equal(1, hauled.Patches[0].Portions);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void RailsWaitWhenTheCartChoosesAnotherTree(int portions)
    {
        var state = Yard(RuleSet.FreightDemand);
        var camp = state.Camps![0] with { Street = new(Approach, 3, 529, 510), Reserve = null };
        var other = new Patch(0, "Wild plums", new(12, 6), portions, 6, 12);
        var lane = state.Patches[0] with { Id = 1, Portions = 4 };
        var hauled = Next(state with { Camps = [camp], Patches = [other, lane] });
        Assert.Null(hauled.Camps![0].Roadworks!.WagonwayAt);
        Assert.Equal(camp.Woodpile, hauled.Camps[0].Woodpile);
        Assert.Equal(Act.HauledFreight, hauled.People[0].Goal.Code);
        Assert.Equal(other.Id, hauled.People[0].Goal.PatchId);
    }

    [Fact]
    public void ReopeningRejectsWorkThatPredatesItsCartBridgeOrLane()
    {
        var state = Yard(RuleSet.Wagonways);
        var camp = state.Camps![0];
        var axle = camp with { Freight = camp.Freight! with { TendedAt = 479 } };
        var bridge = camp with { Roadworks = new(490, new(Deck, Landing, 500) { BracedAt = 499 }) };
        var rails = camp with { Roadworks = new(490) { WagonwayAt = 509 }, Street = new(Approach, 3, 529, 510) };
        foreach (var bad in new[] { axle, bridge, rails })
            Assert.Throws<InvalidDataException>(() => Next(state with { Camps = [bad] }));
    }
}
