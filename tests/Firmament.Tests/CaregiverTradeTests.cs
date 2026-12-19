using System.Collections.Immutable;
using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CaregiverTradeTests
{
    private const int BuyerId = 0;
    private const int CarerId = 1;
    private const int NeighborId = 2;
    private const int ChildId = 3;
    private static readonly Cell Market = new(-50, 20);
    private static readonly Provision Offer = new(2, 2) { DriedAt = 3 };

    [Theory]
    [InlineData(World.Hungry - 1)]
    [InlineData(World.Hungry)]
    public void AChildNearOrAtTheHungerLimitKeepsTheCaregiverFreeToFeed(int hunger)
    {
        var world = AtMarket(hunger, stockMeal: true);
        var missed = AdvanceWithoutExchange(world);
        if (hunger < World.Hungry)
        {
            Assert.Equal(World.Hungry, missed.People[ChildId].Hunger);
            world.Advance();
        }
        Assert.Equal(Act.CampShare, world.Observe().People[CarerId].Goal.Code);
        world.Advance();
        var fed = world.Observe();
        Assert.Equal(Act.Feed, fed.People[CarerId].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[ChildId].Goal.Code);
        Assert.True(fed.People[ChildId].Hunger < World.Hungry);
    }

    [Fact]
    public void APromisedShareIsFedInsteadOfTakingTheOffer()
    {
        var world = AtMarket();
        var people = Field<Person[]>(world, "people");
        people[CarerId] = people[CarerId] with { Goal = new(Act.StoredShare, "Saved a share.", 3, Offer.PatchId) };

        var fed = AdvanceWithoutExchange(world);
        Assert.Equal(Act.Feed, fed.People[CarerId].Goal.Code);
        Assert.Equal(Act.Fed, fed.People[ChildId].Goal.Code);
        Assert.True(fed.People[ChildId].Hunger < 22);
    }

    [Theory]
    [InlineData(2, Act.Bought, Act.Sold)]
    [InlineData(1, Act.NoDeal, Act.NoDeal)]
    public void AFreeCaregiverCanBargainButKeepsTheLastPole(int poles, Act buyerAction, Act sellerAction)
    {
        // Barter and the passing hour together bring fatigue to 23, just below tired.
        var world = AtMarket(poles: poles, carerFatigue: 21);
        var wood = Shop(world.Observe()).Woodpile!;
        world.Advance();
        var state = world.Observe();
        var buyer = state.People[BuyerId];
        var stores = buyer.Trek!.Caravan!.Stores;
        Assert.Equal(buyerAction, buyer.Goal.Code);
        Assert.Equal(sellerAction, state.People[CarerId].Goal.Code);
        Assert.Equal(wood[0], Assert.Single(Shop(state).Woodpile!));
        if (buyerAction == Act.Bought)
        {
            Assert.Equal(wood[1].Tree, buyer.TimberFrom);
            Assert.Empty(stores);
            Assert.Equal(Offer, Assert.Single(Shop(state).Reserve!).Food);
        }
        else
        {
            Assert.Null(buyer.TimberFrom);
            Assert.Equal(Offer, Assert.Single(stores));
            Assert.Null(Shop(state).Reserve);
        }
    }

    [Fact]
    public void ATradeThatWouldMakeTheCaregiverTiredDoesNotStart() =>
        AdvanceWithoutExchange(AtMarket(carerFatigue: 22));

    [Fact]
    public void AnEligibleNonCaregiverSellsEvenWhenTheCaregiverIsFirst()
    {
        var world = AtMarket(neighbor: true);
        world.Advance();
        var state = world.Observe();
        Assert.Equal(Act.Bought, state.People[BuyerId].Goal.Code);
        Assert.Equal(Act.Sold, state.People[NeighborId].Goal.Code);
        Assert.NotEqual(Act.Sold, state.People[CarerId].Goal.Code);
    }

    private static Snapshot AdvanceWithoutExchange(World world)
    {
        var wood = Shop(world.Observe()).Woodpile!;
        world.Advance();
        var state = world.Observe();
        var buyer = state.People[BuyerId];
        Assert.Equal(Act.MissedTrade, buyer.Goal.Code);
        Assert.Null(buyer.TimberFrom);
        Assert.Equal(Offer, Assert.Single(buyer.Trek!.Caravan!.Stores));
        Assert.Equal(wood, Shop(state).Woodpile);
        Assert.DoesNotContain(Shop(state).Reserve ?? [], portion => portion.GathererId == BuyerId);
        return state;
    }

    private static Camp Shop(Snapshot state) => state.Camps!.Single(c => c.Site == Market);

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static World AtMarket(int childHunger = 22, int poles = 2, int carerFatigue = 1,
        bool stockMeal = false, bool neighbor = false)
    {
        var world = new World(1421, rules: RuleSet.CaregiverTrade);
        // Born at hour 1, the child's hunger next rises at hour 4.
        for (int hour = 1; hour <= 3; hour++) world.Advance();
        var people = Field<Person[]>(world, "people");
        var camps = Field<List<Camp>>(world, "camps");
        ImmutableList<Cell> road = [.. Enumerable.Range(0, 13).Select(x => new Cell(Market.X + x, Market.Y))];
        var home = road[^1];
        var patch = world.Observe().Patches[Offer.PatchId];

        ShelterPlot Roof(Cell site, int id) => new(site, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, id, 1), new(PartKind.Roof, Corner.NW, Corner.NE, id, 1)]);

        camps.Add(new(Market, CarerId, 1, 3, 2, 168)
        {
            Shelter = Roof(Market, CarerId),
            Woodpile = [.. Enumerable.Range(0, poles).Select(i => new CampPole(CarerId, new(Market.X, Market.Y + 1 + i), 3))],
            Reserve = stockMeal ? [new(CarerId, new(Offer.PatchId, 3, 3))] : null
        });
        camps.Add(new(home, BuyerId, 1, 3, 1, 168) { Shelter = Roof(home, BuyerId) });

        Person AtCamp(int id) => people[id] with
        {
            At = Market,
            Trail = [.. road],
            Hunger = 1,
            Thirst = 1,
            Fatigue = 1,
            Memory = [new(patch.Id, patch.Portions, 3)],
            Goal = new(Act.Rested, "Under the roof.", 3)
        };
        people[BuyerId] = AtCamp(BuyerId) with
        {
            Base = new(home, patch.Id, 1),
            Road = new(BuyerId, 2, road) { Stop = new(0, 1) },
            Trek = new(2, home, BuyerId, null, null, 1)
            {
                Caravan = new("Taking a dried portion to market.", [home], [Offer], 1) { Trade = new(0) }
            }
        };
        people[CarerId] = AtCamp(CarerId) with { Base = new(Market, patch.Id, 1), Fatigue = carerFatigue };
        if (neighbor) people[NeighborId] = AtCamp(NeighborId) with { Base = new(Market, patch.Id, 1) };
        people[ChildId] = AtCamp(ChildId) with
        {
            BornAt = 1,
            ParentId = CarerId,
            Hunger = childHunger,
            Goal = new(Act.InCare, "With my parent.", 3)
        };
        return world;
    }
}
