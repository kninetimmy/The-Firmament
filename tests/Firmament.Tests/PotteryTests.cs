using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class PotteryTests
{
    private const int Rae = 77, Alba = 175;
    private static readonly Cell PikeCamp = new(15091, -7631);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Shelf(Snapshot state, Cell site) => state.Camps!.Single(c => c.Site == site);

    // Change one condition in a disposable run without adding an observer intervention.
    private static void ChangePikeCamp(World world, Func<Camp, Camp> change)
    {
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        int index = camps.FindIndex(c => c.Site == PikeCamp);
        camps[index] = change(camps[index]);
    }

    [Fact]
    public void TaviDriesTheClayBurnsOnlyTheSpareAndLosesAnUnopenedPortion()
    {
        var site = new Cell(15088, -7628);
        var world = new World(2326, rules: RuleSet.Pottery);
        var shaped = At(world, 99);
        var pot = new ClayPot(49, new(15089, -7628), 99);
        Assert.Equal(pot, Shelf(shaped, site).Pot);
        Assert.Equal(Act.ShapedPot, shaped.People[49].Goal.Code);
        var drying = Shelf(At(world, 100), site);
        Assert.Equal(pot, drying.Pot);
        Assert.Equal([81, 95], drying.Woodpile!.Select(p => p.StoredAt));
        var fired = Shelf(At(world, 101), site);
        Assert.Equal(pot with { FiredAt = 101, Fuel = drying.Woodpile![1] }, fired.Pot);
        Assert.Equal(drying.Woodpile[0], Assert.Single(fired.Woodpile!));
        var sealedCamp = Shelf(At(world, 102), site);
        var portion = fired.Reserve![^1];
        Assert.Equal(fired.Reserve[..^1], sealedCamp.Reserve);
        Assert.Equal(fired.Pot! with { SealedAt = 102, Portion = portion }, sealedCamp.Pot);
        Assert.Equal(132, portion.Food.SpoilsAt);
        Assert.Equal(420, sealedCamp.Pot!.SpoilsAt);

        var lost = At(world, 420);
        Assert.Null(Shelf(lost, site).Pot);
        var work = lost.Events.Where(e => e.CampSite == site && e.Pot != null).ToArray();
        Assert.Equal([Act.ShapedPot, Act.FiredPot, Act.SealedPot, Act.BrokePot], work.Select(e => e.Code));
        Assert.All(work, e => Assert.True(World.IsSettlementEvent(e)));
        Assert.Equal(drying.Woodpile[1].Tree, work[1].Tree);
        Assert.Equal(sealedCamp.Pot, work[^1].Pot);
        Assert.Equal(420, work[^1].Tick);

        var earlier = At(new World(2326, rules: RuleSet.RackStudy), 102);
        Assert.Null(Shelf(earlier, site).Pot);
        Assert.DoesNotContain(earlier.Events, e => e.Pot != null);
        Assert.NotEqual(Act.ShapedPot, earlier.People[49].Goal.Code);
    }

    [Fact]
    public void AProtectedLastPortionStaysSealedAfterARefusal()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        var before = Shelf(At(world, 637), PikeCamp);
        Assert.Null(before.Reserve);
        Assert.Equal(82, before.Pot!.Portion!.GathererId);
        Assert.True(before.Mandate!.Open);
        ChangePikeCamp(world, camp => camp with { Mandate = before.Mandate with { ForSharing = 0, Against = 2 } });
        var denied = At(world, 638);
        Assert.Equal(Act.Refused, denied.People[Rae].Goal.Code);
        Assert.Equal(before.Pot, Shelf(denied, PikeCamp).Pot);
        Assert.Null(Shelf(denied, PikeCamp).Reserve);
        Assert.DoesNotContain(denied.Events, e => e.Tick == 638 && e.CampSite == PikeCamp && e.Code == Act.BrokePot);
    }

    [Fact]
    public void RaeAndAlbaEatTheSealedPearOrShareGoatMilkInstead()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        var before = At(world, 444);
        var pot = Shelf(before, PikeCamp).Pot!;
        Assert.Equal(Rae, pot.MakerId);
        Assert.Equal(442, pot.ShapedAt);
        Assert.Equal(444, pot.FiredAt);
        Assert.Equal(new CampPole(80, new(15086, -7631), 441), pot.Fuel);
        Assert.Null(pot.Portion);
        var without = World.Restore(before);
        ChangePikeCamp(without, camp => camp with { Pot = null });

        var filled = Shelf(At(world, 445), PikeCamp).Pot!;
        Assert.Equal(new CampPortion(82, new(11, 439, 439)), filled.Portion);
        Assert.Equal(487, filled.Portion!.Food.SpoilsAt);
        Assert.Equal(775, filled.SpoilsAt);
        foreach (var run in new[] { world, without })
        {
            var state = At(run, 639);
            var opening = state.Events.Where(e => e.CampSite == PikeCamp && e.Code == Act.BrokePot);
            if (run == world)
            {
                var broken = Assert.Single(opening);
                Assert.Equal((638, Rae, filled), (broken.Tick, broken.PersonId, broken.Pot));
                Assert.Contains(state.Events, e => e.Tick == 638 && e.PersonId == 82 && e.Code == Act.Released);
            }
            else Assert.Empty(opening);
            Assert.Null(Shelf(state, PikeCamp).Pot);
            Assert.Equal(Act.Feed, state.People[Rae].Goal.Code);
            Assert.Equal(Act.Fed, state.People[Alba].Goal.Code);
            Assert.Equal(6, state.People[Alba].Hunger);

            var end = At(run, 671);
            var winter = end.Events.Where(e => e.Tick >= 504).ToArray();
            var meals = winter.Where(e => e.PersonId == Rae &&
                e.Code is Act.CampMeal or Act.CampShare or Act.HerdMeal).ToArray();
            Assert.Equal([518, 558, 598, 638], meals.Select(e => e.Tick));
            var last = run == world ? Act.CampShare : Act.HerdMeal;
            Assert.Equal([Act.CampShare, Act.CampMeal, last, last], meals.Select(e => e.Code));
            Assert.Equal([519, 599, 639], winter.Where(e => e.PersonId == Alba && e.Code == Act.Fed).Select(e => e.Tick));
            Assert.Equal((33, 17), (end.People[Rae].Hunger, end.People[Alba].Hunger));
        }
    }
}
