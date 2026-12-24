using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class TextileTests
{
    private const int Ari = 85;
    private static readonly Cell Bank = new(15088, -7627);
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static Person[] People(World world) =>
        (Person[])typeof(World).GetField("people", Private)!.GetValue(world)!;

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void LegacySavesCannotAcquireCloaksOrTheirHistory()
    {
        Act[] actions = [Act.CutReeds, Act.WoveCloak, Act.WoreCloak, Act.WinterTimber, Act.WoreOutCloak];
        Assert.Equal(Enumerable.Range(292, 5), actions.Select(a => (int)a));
        var old = new World().Observe();
        var founder = old.People[0];
        Assert.DoesNotContain("\"Cloak\"", JsonSerializer.Serialize(founder));
        foreach (var action in actions)
        {
            var e = new Incident(0, 0, action, "Worked with reed fiber.");
            Assert.True(World.IsSettlementEvent(e));
            old.People[0] = founder with { Goal = new(action, e.Detail, 0) };
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, e] }));
        }
        old.People[0] = founder with { Cloak = new(Bank, 0) };
        Assert.Throws<InvalidDataException>(() => World.Restore(old));
    }

    [Fact]
    public void AStandCutForFiberCannotSupplyAnotherBundleWhenTheShoreIndexIsRebuilt()
    {
        var earlier = Reach(new World(2326, rules: RuleSet.DurableTools), 504);
        var world = new World(2326, rules: RuleSet.Textiles);
        var fiber = Reach(world, 504);
        Assert.Equal(earlier.Events.TakeWhile(e => e.Tick < 504), fiber.Events.TakeWhile(e => e.Tick < 504));
        Assert.Null(earlier.People[Ari].Cloak);
        Assert.Equal(Act.CutReeds, fiber.People[Ari].Goal.Code);
        Assert.Equal(new ReedCloak(Bank, 504), fiber.People[Ari].Cloak);
        Assert.Equal(Bank, Assert.Single(fiber.Events, e => e.Code == Act.CutReeds).RiverStep);
        Assert.Equal(504, world.CaptureBoatWithdrawals().Materials.ToDictionary()[Bank]);

        // Lose the bundle and rebuild the same withdrawal index used by boat builders after a history fork.
        var people = People(world);
        people[Ari] = people[Ari] with { Cloak = null };
        typeof(World).GetField("boatMaterialsTaken", Private)!.SetValue(world, null);
        var next = Reach(world, 505);
        Assert.Null(next.People[Ari].Cloak);
        Assert.Single(next.Events, e => e.RiverStep == Bank && e.Code == Act.CutReeds);
    }

    [Fact]
    public void AReedCloakBuysOneMoreStepBeforeTheTimberStop()
    {
        var world = new World(2326, rules: RuleSet.Textiles);
        var before = Reach(world, 543);
        var unprotected = World.Restore(before);
        var people = People(unprotected);
        people[Ari] = people[Ari] with { Cloak = null };

        Assert.Equal((new Cell(15084, -7617), 22), (before.People[Ari].At, before.People[Ari].Fatigue));
        var working = Reach(world, 544).People[Ari];
        var resting = Reach(unprotected, 544).People[Ari];
        Assert.Equal((Act.SeekWood, new Cell(15084, -7616), 23), (working.Goal.Code, working.At, working.Fatigue));
        Assert.Equal((Act.SeekTimberStop, new Cell(15085, -7617), 24), (resting.Goal.Code, resting.At, resting.Fatigue));
        Assert.Equal(544, working.Cloak!.TimberAt);
        Assert.Equal(7, working.Cloak.HoursLeft);
        Assert.DoesNotContain(unprotected.ReadJournal().Events, e => e.PersonId == Ari && e.Code == Act.WinterTimber);
    }

    [Fact]
    public void FromLooseFiberToWornPaddingReplaysWithTheCampAndWeatherRecords()
    {
        var world = new World(2326, rules: RuleSet.Textiles);
        var fiber = Reach(world, 504);
        var woven = Reach(world, 505).People[Ari];
        Assert.Equal(Act.WoveCloak, woven.Goal.Code);
        Assert.Equal(new ReedCloak(Bank, 504, 505, 24), woven.Cloak);
        var snow = Reach(world, 528);
        Assert.Equal(23, snow.People[Ari].Cloak!.HoursLeft);
        Assert.Contains(snow.Events, e => e.PersonId == Ari && e.Tick == 528 && e.Code == Act.SawWeather &&
            e.Detail.Contains("padded cloak") && !e.Detail.Contains("twice as fast"));
        Assert.Contains(snow.Events, e => e.PersonId == 107 && e.Tick == 528 && e.Code == Act.SawWeather &&
            e.Detail.Contains("under cover"));
        Assert.Equal(24, snow.People[107].Cloak!.HoursLeft);

        var worn = Reach(world, 551);
        var history = ValleyClock.CampEvents(worn, Bank, 551)
            .Where(e => e.PersonId == Ari && e.Code is >= Act.CutReeds and <= Act.WoreOutCloak);
        Assert.Equal([(504, Act.CutReeds), (505, Act.WoveCloak), (528, Act.WoreCloak),
            (544, Act.WinterTimber), (551, Act.WoreOutCloak)], history.Select(e => (e.Tick, e.Code)));
        Assert.Equal(new ReedCloak(Bank, 504, 505, 0, 551, 544), ValleyClock.Recent(worn).People[Ari].Cloak);
        var past = World.Revisit(worn, 544, TestContext.Current.CancellationToken);
        Assert.Equal(7, past.People[Ari].Cloak!.HoursLeft);
        var restored = World.Restore(JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(fiber))!);
        Assert.Equal(JsonSerializer.Serialize(worn), JsonSerializer.Serialize(Reach(restored, 551)));
    }
}
