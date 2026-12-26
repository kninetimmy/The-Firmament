using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FreightTests
{
    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static T State<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void KiraSpendsTwoBoughsAndBringsBackTwoRealPortionsInOneTrip()
    {
        var world = new World(2326, rules: RuleSet.Freight);
        var here = new Cell(15084, -7666);
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == here);
        var before = Reach(world, 51);
        Assert.Equal([43, 48], before.Events.Where(e => e.CampSite == here && e.Code == Act.StockedCamp)
            .Select(e => e.Tick));
        Assert.Equal(new FreightYard(2), Bed(before).Freight);
        Assert.Equal(2, Bed(before).Shelter!.Branches);
        var wheel = Reach(world, 52);
        Assert.Equal(Act.MadeWheel, wheel.People[100].Goal.Code);
        Assert.Equal(1, Bed(wheel).Shelter!.Branches);
        var cart = Reach(world, 53);
        Assert.Equal(Act.BuiltCart, cart.People[100].Goal.Code);
        Assert.Equal(0, Bed(cart).Shelter!.Branches);
        Assert.Equal(new FreightYard(2, 52, 53), Bed(cart).Freight);
        var loaded = Reach(world, 54);
        Assert.Equal(Act.HauledFreight, loaded.People[100].Goal.Code);
        Assert.Equal(cart.People[100].Fatigue + 4, loaded.People[100].Fatigue);
        Assert.Equal(1, here.Distance(loaded.Patches[17].Site, true));
        Assert.Equal((4, 2), (cart.Patches[17].Portions, loaded.Patches[17].Portions));
        Assert.Equal(2, loaded.People[100].Memory.Single(s => s.PatchId == 17).Portions);
        Assert.Equal([48, 54, 54], Bed(loaded).Reserve!.Select(s => s.Food.PackedAt));
        Assert.Equal(1, Bed(loaded).Freight!.Loads);
        Assert.Equal(0, Bed(cart).Freight!.Loads);

        var replay = World.Restore(cart);
        Assert.Equal(JsonSerializer.Serialize(loaded), JsonSerializer.Serialize(Reach(replay, 54)));
        var old = Reach(new World(2326, rules: RuleSet.BulkPreservation), 54);
        Assert.DoesNotContain(old.Events, e => e.Code is >= Act.MadeWheel and <= Act.RepairedCart);
        Assert.DoesNotContain("\"Freight\"", JsonSerializer.Serialize(Bed(old)));
    }

    [Theory]
    [InlineData("skill")]
    [InlineData("timber")]
    [InlineData("traffic")]
    public void AWorkshopCannotSkipItsPrerequisites(string missing)
    {
        var world = new World(2326, rules: RuleSet.Freight);
        Reach(world, 51);
        var people = State<Person[]>(world, "people");
        var camps = State<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == people[100].At);
        var camp = camps[index];
        if (missing == "skill") people[100] = people[100] with { Lesson = null };
        if (missing == "timber") camps[index] = camp with { Shelter = camp.Shelter! with { Branches = 0 } };
        if (missing == "traffic") camps[index] = camp with { Freight = new(1) };
        var after = Reach(world, 52);
        Assert.Null(camps[index].Freight!.WheelAt);
        Assert.DoesNotContain(after.Events, e => e.CampSite == camp.Site && e.Code == Act.MadeWheel);
    }

    [Fact]
    public void AMealClaimComesBeforeTheCartAndTheLastPearStaysOnTheTree()
    {
        var state = Reach(new World(2326, rules: RuleSet.Roadworks), 96);
        var actions = state.Events.Where(e => e.Tick == 96 && e.PatchId == 20 && e.Code != Act.Saw);
        Assert.Equal([Act.HitchedCart, Act.Ate, Act.HauledFreight], actions.Select(e => e.Code));
        Assert.Equal(1, state.Patches[20].Portions);
        var camp = state.Camps!.Single(c => c.Site == state.People[118].At);
        Assert.Single(camp.Reserve!, s => s.Food.PackedAt == 96);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATrainedHorseNeedsBrowseToPullOneMorePortionAndWearsOutTheAxle(bool hasHorse)
    {
        var world = new World(2326, rules: RuleSet.Roadworks);
        var ready = Reach(world, 251);
        var site = ready.People[118].At;
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        Assert.Equal(36, ready.People[118].Mount!.LearnedAt);
        Assert.Null(Bed(ready).Reserve);
        Assert.Equal(2, Bed(ready).Freight!.Loads);
        var hand = World.Restore(ready);
        if (hasHorse)
            Assert.True(State<Biosphere>(hand, "biosphere").Browse(site, ready.Ecology!.At(site).Forage));
        else
        {
            var people = State<Person[]>(hand, "people");
            people[118] = people[118] with { Mount = null };
        }
        var walked = Reach(hand, 252);
        var pulled = Reach(world, 252);
        Assert.Equal(2, Bed(walked).Reserve!.Length);
        Assert.Equal(3, Bed(pulled).Reserve!.Length);
        Assert.Equal(walked.Patches[20].Portions - 1, pulled.Patches[20].Portions);
        Assert.Equal(ready.Ecology!.At(site).Forage - 2, pulled.Ecology!.At(site).Forage);
        Assert.Equal(hasHorse ? 0 : ready.Ecology.At(site).Forage, walked.Ecology!.At(site).Forage);
        Assert.Equal(walked.People[118].Fatigue - 1, pulled.People[118].Fatigue);
        Assert.Equal(3, Bed(pulled).Freight!.Loads);
        Assert.Contains(pulled.Events, e => e.Tick == 252 && e.Code == Act.WornCart && e.CampSite == site);
    }

    [Fact]
    public void ReplacingAWornAxleCostsTheSparePoleAndLeavesOneForTheRoof()
    {
        var world = new World(1421, rules: RuleSet.Freight);
        var site = new Cell(25863, 3750);
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var before = Reach(world, 432);
        var worn = Bed(before).Freight!;
        Assert.Equal(3, worn.Loads);
        Assert.Equal(2, Bed(before).Woodpile!.Length);
        var split = Assert.Single(before.Events, e => e.Code == Act.WornCart && e.CampSite == site);
        Assert.DoesNotContain(before.Events, e => e.Tick > split.Tick && e.CampSite == site && e.Code == Act.HitchedCart);
        var after = Reach(world, 433);
        Assert.Equal(Act.RepairedCart, after.People[140].Goal.Code);
        Assert.Equal(Bed(before).Woodpile![0], Assert.Single(Bed(after).Woodpile!));
        Assert.Equal(worn with { Loads = 0, RepairedAt = 433 }, Bed(after).Freight);
    }
}
