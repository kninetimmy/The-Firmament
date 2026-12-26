using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TradeWaitTests
{
    private static readonly Cell Market = new(-50, 20);
    private const int Visit = 14 * 24 + 2;

    [Fact]
    public void AVisitorStillWaitsForASleepingSellerImmediatelyAfterAReplayShortcut()
    {
        var live = AtMarket();
        var shortcut = live.Observe();
        var replay = new World(shortcut.Seed, rules: shortcut.Level);
        World.ReplayIndex.Resume(replay, shortcut);

        live.Advance();
        replay.Advance();
        var expected = live.Observe();
        var actual = replay.Observe();
        Assert.Equal(Act.WaitedForTrade, expected.People[0].Goal.Code);
        Assert.Equal(Act.WaitedForTrade, actual.People[0].Goal.Code);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
    }

    [Theory]
    [InlineData(24, Act.SleepUnderRoof, Act.MissedTrade)]
    [InlineData(12, Act.Rested, Act.NoDeal)]
    public void AVisitorWaitsOnlyOnceAndHonorsARefusal(int fatigue, Act residentAction, Act outcome)
    {
        var world = AtMarket(fatigue: fatigue);
        world.Advance();
        var waiting = world.Observe();
        var buyer = waiting.People[0];
        Assert.Equal(Act.WaitedForTrade, buyer.Goal.Code);
        Assert.Equal(Market, buyer.At);
        Assert.Equal(new TradeJourney(0) { WaitedAt = Visit }, buyer.Trek!.Caravan!.Trade);
        Assert.Equal(residentAction, waiting.People[1].Goal.Code);

        world.Advance();
        var after = world.Observe();
        var wait = Assert.Single(after.Events, e => e.PersonId == 0 && e.Code == Act.WaitedForTrade);
        Assert.Equal(Visit, wait.Tick);
        Assert.Equal(Market, wait.CampSite);
        var visitor = after.People[0];
        Assert.Equal(buyer.Trek.Caravan.Stores, visitor.Trek!.Caravan!.Stores);
        if (outcome == Act.MissedTrade)
            CheckMiss(after, "free to trade", waitedAt: Visit);
        else
        {
            Assert.Equal(Act.NoDeal, visitor.Goal.Code);
            Assert.Equal(Act.NoDeal, after.People[1].Goal.Code);
            Assert.Contains("last pole", visitor.Goal.Reason);
            Assert.Equal(new TradeJourney(0, true) { WaitedAt = Visit }, visitor.Trek.Caravan.Trade);
            Assert.DoesNotContain(after.Events, e => e.PersonId == 0 && e.Code == Act.MissedTrade);
        }
    }

    [Theory]
    [InlineData(37, 42, 3, Act.WaitedForTrade)]
    [InlineData(38, 42, 3, Act.MissedTrade)]
    [InlineData(37, 43, 3, Act.MissedTrade)]
    [InlineData(37, 42, 2, Act.MissedTrade)]
    public void WaitingMustLeaveTimeToOfferTheFruitBeforeHungerThirstOrSpoilage(
        int hunger, int thirstAfterHour, int keepsFor, Act outcome)
    {
        var world = AtMarket(hunger, thirstAfterHour, keepsFor);
        world.Advance();
        var state = world.Observe();
        var buyer = state.People[0];
        Assert.Equal(outcome, buyer.Goal.Code);
        Assert.Equal(thirstAfterHour, buyer.Thirst);
        Assert.Equal(state.Tick + keepsFor, Assert.Single(buyer.Trek!.Caravan!.Stores).SpoilsAt);
        if (outcome == Act.MissedTrade) CheckMiss(state, "free to trade");
    }

    [Theory]
    [InlineData(false, true, "no adult resident")]
    [InlineData(true, false, "no usable roof")]
    public void AReportAloneCannotJustifyWaiting(bool resident, bool covered, string reason)
    {
        var world = AtMarket(resident: resident, covered: covered);
        world.Advance();
        CheckMiss(world.Observe(), reason);
    }

    private static void CheckMiss(Snapshot state, string reason, int? waitedAt = null)
    {
        var buyer = state.People[0];
        Assert.Equal(Act.MissedTrade, buyer.Goal.Code);
        var expected = new TradeJourney(0, true) { WaitedAt = waitedAt, MissedAt = state.Tick };
        Assert.Equal(expected, buyer.Trek!.Caravan!.Trade);
        var miss = Assert.Single(state.Events, e => e.PersonId == 0 && e.Code == Act.MissedTrade);
        Assert.Equal(Market, miss.CampSite);
        Assert.Contains(reason, miss.Detail);
        Assert.DoesNotContain(state.People[1].Name, miss.Detail);
    }

    private static World AtMarket(int hunger = 1, int thirstAfterHour = 10, int keepsFor = 24,
        int fatigue = 24, bool resident = true, bool covered = true)
    {
        var world = new World(1421, rules: RuleSet.CaregiverTrade);
        FieldInfo Field(string name) => typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
        var people = (Person[])Field("people").GetValue(world)!;
        var buyer = people[0];
        var sleeper = people[1];
        var camps = (List<Camp>)Field("camps").GetValue(world)!;
        var land = (Frontier)Field("frontier").GetValue(world)!;
        var roof = new ShelterPlot(Market, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 1, 1), new(PartKind.Roof, Corner.NW, Corner.NE, 1, 1)]);
        camps.Add(new(Market, 1, 1, Visit - 2, 2, 168)
        {
            Shelter = covered ? roof : roof with { Parts = roof.Parts[..1] },
            Woodpile = [new(1, new(-50, 21), Visit - 2)]
        });
        // Start late enough for a dried portion to be near expiry. Let the world index the camp.
        Field("tick").SetValue(world, Visit - 2);
        world.Advance();
        var home = new Cell(-49, 20);
        int packed = Visit + keepsFor - 14 * 24;
        var offer = new Provision(buyer.Memory[0].PatchId, packed) { DriedAt = packed + 1 };
        people[0] = buyer with
        {
            At = Market,
            Hunger = hunger,
            Thirst = thirstAfterHour - Frontier.ThirstCost(land.Terrain(Market)),
            Fatigue = 1,
            Road = new(0, 1, [Market, home]) { Stop = new(0, 1) },
            Trek = new(packed, home, 0, null, null, 2)
            {
                Caravan = new("Taking dried fruit to market.", [home], [offer]) { Trade = new(0) }
            }
        };
        if (resident)
            people[1] = sleeper with
            {
                At = Market,
                Base = new(Market, sleeper.Memory[0].PatchId, 1),
                Hunger = 1,
                Thirst = 1,
                Fatigue = fatigue,
                Goal = new(covered ? Act.SleepUnderRoof : Act.Sleep, "Sleeping at camp.", Visit - 1)
            };
        return world;
    }
}
