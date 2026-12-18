using System.Collections.Immutable;
using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RoadTests
{
    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static ShelterPlot Roof(Cell site, int id, int hour) =>
        new(site, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, id, hour), new(PartKind.Roof, Corner.NW, Corner.NE, id, hour)]);

    [Fact]
    public void TeachingAStopTwicePreservesTheOriginalWitnessAndHour()
    {
        var world = new World(1432, rules: RuleSet.TradeStops);
        for (int hour = 1; hour <= 172; hour++) world.Advance();
        var state = world.Observe();
        var road = state.People[107].Road!;
        Assert.Equal(new TradeStop(107, 147), road.Stop);
        var stop = road.Course[road.Stop!.Index];
        Assert.Equal(new Cell(29706, -3309), stop);
        Assert.Equal(107, state.People[17].Road!.TeacherId);
        var pupil = state.People[9];
        Assert.Equal(Act.LearnedRoad, pupil.Goal.Code);
        Assert.Equal(17, pupil.Road!.TeacherId);
        Assert.Equal(107, pupil.Road.MapperId);
        Assert.Equal(road.Stop, pupil.Road.Stop);
        Assert.Contains("hour 147", pupil.Goal.Reason);
        Assert.DoesNotContain(stop, pupil.Trail ?? []);
    }

    [Fact]
    public void ARecentReportCanLeadToAnEmptyHandedReturnWithoutAnOriginRecord()
    {
        var world = new World(1432, rules: RuleSet.TradeStops);
        for (int hour = 1; hour <= 871; hour++) world.Advance();
        var before = world.Observe();
        var bela = before.People[56];
        var road = bela.Road!;
        Assert.Null(before.Camps!.Single(c => c.Site == bela.At).Origin);
        Assert.Equal(new TradeStop(99, 407), road.Stop);

        // Change only the sighting date. A map alone no longer prompts a visit.
        var old = World.Restore(before);
        Field<Person[]>(old, "people")[56] = bela with
        {
            Road = road with { Stop = road.Stop! with { SeenAt = 872 - Frontier.HoursPerYear } }
        };
        old.Advance();
        Assert.Null(old.Observe().People[56].Trek?.Caravan?.Trade);

        world.Advance();
        var packed = world.Observe().People[56];
        Assert.Equal(Act.PackedCaravan, packed.Goal.Code);
        Assert.Contains("hour 407", packed.Goal.Reason);
        Assert.Equal(101, packed.Trek!.Caravan!.Trade!.Index);
        for (int hour = 873; hour <= 886; hour++) world.Advance();
        var visit = world.Observe().People[56];
        Assert.Equal(road.Course[99], visit.At);
        Assert.Equal(Act.MissedTrade, visit.Goal.Code);
        Assert.True(visit.Trek!.Caravan!.Trade!.Returning);
        for (int hour = 887; hour <= 891; hour++) world.Advance();
        var back = world.Observe().People[56];
        Assert.Equal(bela.At, back.At);
        Assert.Equal(Act.ReturnedFromTrade, back.Goal.Code);
        Assert.Null(back.TimberFrom);
    }

    [Fact]
    public void ASettlerPacksSurplusFruitAndWalksTheMappedRoadBothWaysForAPole()
    {
        var world = new World(1421, rules: RuleSet.TradeRoutes);
        const int settled = 48;
        const int meal = settled + 7 * 24;
        for (int i = 0; i < meal - 1; i++) world.Advance();
        var people = Field<Person[]>(world, "people");
        var camps = Field<List<Camp>>(world, "camps");
        ImmutableList<Cell> path = [.. Enumerable.Range(-52, 27).Select(x => new Cell(x, 20))];
        var market = path[0];
        var home = path[^1];
        var kept = new CampPole(1, new(-53, 21), meal - 2);
        var spare = new CampPole(1, new(-52, 21), meal - 1);
        camps.Add(new(market, 1, 1, meal - 1, 2, 168)
        {
            Shelter = Roof(market, 1, 40),
            Well = new(1, 1),
            Woodpile = [kept, spare]
        });
        camps.Add(new(home, 0, settled, meal - 1, 2, 168)
        {
            Shelter = Roof(home, 0, settled + 4),
            Well = new(0, settled),
            Origin = new(market, 8, settled, 0, null)
        });

        // Let both residents discover and eat the wild fruit beside their own roofs.
        for (int id = 0; id < 2; id++)
            people[id] = people[id] with
            {
                At = id == 0 ? home : market,
                Trail = [.. path],
                Hunger = World.Hungry,
                Thirst = 0,
                Fatigue = 0
            };
        world.Advance();
        var before = world.Observe();
        for (int id = 0; id < 2; id++)
        {
            var p = people[id];
            Assert.Equal(Act.Ate, p.Goal.Code);
            people[id] = p with { Base = new(p.At, p.Goal.PatchId!.Value, id == 0 ? settled : 1) };
        }
        people[0] = people[0] with { Road = new(0, settled, path) };

        world.Advance();
        var packed = world.Observe();
        var buyer = packed.People[0];
        Assert.Equal(Act.PackedCaravan, buyer.Goal.Code);
        Assert.Equal(home, buyer.At);
        Assert.Equal(new TradeJourney(path.Count - 1), buyer.Trek!.Caravan!.Trade);
        var fruit = before.Patches[buyer.Base!.PatchId];
        Assert.True(fruit.Portions > 1);
        Assert.Equal(fruit.Portions - 1, packed.Patches[fruit.Id].Portions);
        var portion = new Provision(fruit.Id, packed.Tick);
        Assert.Equal(portion, buyer.Trek.Food);
        world.Advance();
        var dried = portion with { DriedAt = packed.Tick + 1 };
        Assert.Equal(dried, Assert.Single(world.Observe().People[0].Trek!.Caravan!.Stores));

        Snapshot Walk(ImmutableList<Cell> route, Act finish)
        {
            var state = world.Observe();
            var steps = new List<Cell> { state.People[0].At };
            for (int i = 0; i < 48; i++)
            {
                world.Advance();
                state = world.Observe();
                var next = state.People[0];
                if (next.At != steps[^1]) steps.Add(next.At);
                if (next.Goal.Code == finish || next.Trek == null ||
                    next.Goal.Code is Act.MissedTrade or Act.NoDeal) break;
            }
            Assert.Equal(finish, state.People[0].Goal.Code);
            Assert.Equal(route, steps);
            return state;
        }

        var sale = Walk(path.Reverse(), Act.Bought);
        Assert.Equal(Act.Sold, sale.People[1].Goal.Code);
        Assert.Equal(spare.Tree, sale.People[0].TimberFrom);
        Assert.DoesNotContain(dried, sale.People[0].Trek!.Caravan!.Stores);
        var shop = sale.Camps!.Single(c => c.Site == market);
        Assert.Contains(new CampPortion(buyer.Id, dried) { TradedAt = sale.Tick }, shop.Reserve!);
        Assert.Equal(kept, Assert.Single(shop.Woodpile!));

        var returned = Walk(path, Act.ReturnedFromTrade).People[0];
        Assert.Equal(home, returned.Base!.Site);
        Assert.Equal(spare.Tree, returned.TimberFrom);
        Assert.Null(returned.Trek);
    }

    // Two staffed camps beyond the valley, with the buyer at the market
    // after walking the route from home. Keep the original harvest date.
    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void AVisitingTraderCanBuyOnlyASparePole(int available, bool sale)
    {
        var world = new World(1421, rules: RuleSet.TradeRoutes);
        world.Advance();
        var people = Field<Person[]>(world, "people");
        var camps = Field<List<Camp>>(world, "camps");
        var land = new Frontier(1421, true, true);
        ImmutableList<Cell> path = [.. Enumerable.Range(0, 13).Select(x => new Cell(-50 + x, 20))];
        Assert.All(path, c => Assert.False(Frontier.Water(land.Terrain(c))));
        var market = path[0];
        var home = path[^1];
        var poles = Enumerable.Range(0, available).Select(i => new CampPole(1, new(-50, 21 + i), 1)).ToArray();
        var fresh = new Provision(2, 0) { DriedAt = 1 };

        void AddCamp(Cell site, int id)
        {
            camps.Add(new(site, id, 1, 1, 1, 168) { Shelter = Roof(site, id, 1), Woodpile = id == 1 ? poles : null });
            people[id] = people[id] with
            {
                At = market,
                Trail = [.. path],
                Hunger = 1,
                Thirst = 1,
                Fatigue = 1,
                Goal = new(Act.Rested, "Under the roof.", 1),
                Base = new(site, 2, 1),
                Lesson = new(1, null)
            };
        }
        AddCamp(market, 1);
        AddCamp(home, 0);
        var trip = new Caravan("Taking a dried portion to market.", [home], [fresh], 2)
        {
            Trade = new(0)
        };
        people[0] = people[0] with
        {
            Road = new(0, 1, path),
            Trek = new(1, home, 0, null, null, 2) { Caravan = trip }
        };

        world.Advance();
        var state = world.Observe();
        var buyer = state.People[0];
        var shop = state.Camps!.Single(c => c.Site == market);
        Assert.True(buyer.Trek!.Caravan!.Trade!.Returning);
        Assert.Equal(sale ? Act.Bought : Act.NoDeal, buyer.Goal.Code);
        Assert.Equal(sale ? poles[^1].Tree : (Cell?)null, buyer.TimberFrom);
        Assert.Equal(poles[0], Assert.Single(shop.Woodpile!));
        if (sale)
        {
            Assert.Empty(buyer.Trek.Caravan.Stores);
            Assert.Equal(fresh, Assert.Single(shop.Reserve!).Food);
            Assert.Contains(state.Events, e => e.Code == Act.ExchangedGoods && e.PersonId == buyer.Id);
        }
        else
        {
            Assert.Equal(fresh, Assert.Single(buyer.Trek.Caravan.Stores));
            Assert.Null(shop.Reserve);
        }
        // Drying fruit and filling skins cost time. Check every actual step.
        var returned = buyer;
        int walked = 0;
        for (int i = 0; i < 48 && returned.Trek != null; i++)
        {
            world.Advance();
            var next = world.Observe().People[0];
            if (next.At != returned.At) Assert.Equal(path[++walked], next.At);
            returned = next;
        }
        Assert.Equal(path.Count - 1, walked);
        Assert.Equal(home, returned.At);
        Assert.Equal(Act.ReturnedFromTrade, returned.Goal.Code);
        Assert.Null(returned.Trek);
    }
}
