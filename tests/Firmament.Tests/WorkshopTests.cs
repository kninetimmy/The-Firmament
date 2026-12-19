using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class WorkshopTests
{
    private const int Mara = 42, Tavi = 49, Esme = 89;
    private static readonly Cell Site = new(15088, -7628);
    private static readonly Cell Bank = new(15089, -7628);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp CampAt(Snapshot state) => state.Camps!.Single(c => c.Site == Site);

    [Fact]
    public void TaviEarnsMarasPearWhileTheSecondPotDriesAndEatsTheSealedFruitInWinter()
    {
        var world = new World(2326, rules: RuleSet.Workshops);
        var ready = At(world, 427);
        var camp = CampAt(ready);
        var bench = new PotteryWorkshop(Tavi, 426, 101);
        Assert.Equal(bench with { Load = new(Tavi, Bank, 427) }, camp.Workshop);
        Assert.Equal(101, ready.People[Tavi].LastPotFiredAt);
        Assert.Contains(ready.Events, e => e.PersonId == Tavi && e.Tick == 101 && e.Code == Act.FiredPot);
        Assert.Contains(ready.Events, e => e.PersonId == Mara && e.Tick == 345 && e.Code == Act.StockedCamp && e.CampSite == Site);
        var stock = camp.Reserve!;
        var wage = stock[1];
        Assert.Equal((Mara, 345, 346), (wage.GathererId, wage.Food.PackedAt, wage.Food.DriedAt));

        var shaped = At(world, 428);
        var pot = new ClayPot(Tavi, Bank, 428) { Job = new(426, Tavi, 427, wage) };
        Assert.Equal(bench, CampAt(shaped).Workshop);
        Assert.Equal(pot, CampAt(shaped).Pot);
        Assert.Equal([stock[0], stock[2]], CampAt(shaped).Reserve!);
        Assert.Equal(wage, shaped.People[Tavi].Wage);
        var drying = At(world, 429);
        Assert.Null(drying.People[Tavi].Wage);
        Assert.Equal(Act.CampMeal, drying.People[Tavi].Goal.Code);
        Assert.Equal(0, drying.People[Tavi].Hunger);
        Assert.Equal(pot, CampAt(drying).Pot);

        var sealedCamp = CampAt(At(world, 437));
        var sealedPot = Assert.IsType<ClayPot>(sealedCamp.Pot);
        Assert.Equal(pot.Job, sealedPot.Job);
        Assert.Equal(436, sealedPot.FiredAt);
        Assert.Equal(camp.Woodpile![1], sealedPot.Fuel);
        Assert.Equal(camp.Woodpile[0], Assert.Single(sealedCamp.Woodpile!));
        Assert.Equal(430, sealedPot.Portion!.Food.PackedAt);
        Assert.Equal(766, sealedPot.SpoilsAt);

        var winter = At(world, 627);
        var work = winter.Events.Where(e => e.CampSite == Site && e.Tick >= 426 &&
            (e.Pot != null || e.Code is Act.OpenedWorkshop or Act.DugClay)).ToArray();
        Assert.Equal([Act.OpenedWorkshop, Act.DugClay, Act.ShapedPot, Act.FiredPot, Act.SealedPot, Act.BrokePot],
            work.Select(e => e.Code));
        Assert.All(work, e => Assert.True(World.IsSettlementEvent(e)));
        Assert.Equal((627, sealedPot), (work[^1].Tick, work[^1].Pot));
        Assert.Equal(Act.CampMeal, winter.People[Tavi].Goal.Code);
        Assert.Equal(bench, CampAt(winter).Workshop);
        Assert.Null(CampAt(winter).Pot);
    }

    [Fact]
    public void WithoutMarasPortionEsmePaysInsteadAndFiringWaitsTenHours()
    {
        var world = new World(2326, rules: RuleSet.Workshops);
        var ready = At(world, 427);
        var stock = CampAt(ready).Reserve!;
        var withoutMara = World.Restore(ready);
        var withoutBoth = World.Restore(ready);
        ChangeShelf(withoutMara, [stock[0], stock[2]]);
        ChangeShelf(withoutBoth, [stock[0]]);

        Assert.Equal(Esme, At(withoutMara, 428).People[Tavi].Wage!.GathererId);
        Assert.Equal(0, At(withoutMara, 429).People[Tavi].Hunger);
        Assert.Equal(436, CampAt(At(world, 437)).Pot!.FiredAt);
        Assert.Null(CampAt(At(withoutMara, 437)).Pot!.FiredAt);
        Assert.Equal(446, CampAt(At(withoutMara, 447)).Pot!.FiredAt);

        var waiting = At(withoutBoth, 428);
        Assert.Null(waiting.People[Tavi].Wage);
        Assert.Null(CampAt(waiting).Pot);
        Assert.Equal(CampAt(ready).Workshop, CampAt(waiting).Workshop);
        Assert.Contains(stock[0], CampAt(waiting).Reserve!);
    }

    private static void ChangeShelf(World world, CampPortion[] stock)
    {
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        int index = camps.FindIndex(c => c.Site == Site);
        camps[index] = camps[index] with { Reserve = stock };
    }

    [Fact]
    public void AriUsesKirasBenchAndClayButTheRackTakesTheSparePole()
    {
        const int kira = 40, ari = 55;
        var state = At(new World(1667, rules: RuleSet.Workshops), 3167);
        var camp = state.Camps!.Single(c => c.Site == new Cell(-26823, 1086));
        Assert.Equal(new PotteryWorkshop(kira, 2143, 1146), camp.Workshop);
        var pot = Assert.IsType<ClayPot>(camp.Pot);
        Assert.Equal((ari, 3165), (pot.MakerId, pot.ShapedAt));
        var job = Assert.IsType<PotteryJob>(pot.Job);
        Assert.Equal((2143, kira, 2819), (job.BuiltAt, job.DiggerId, job.DugAt));
        Assert.Equal((kira, 3049), (job.Wage.GathererId, job.Wage.Food.PackedAt));
        Assert.Contains(state.Events, e => e.PersonId == ari && e.Tick == 3166 && e.Code == Act.CampMeal);
        Assert.Equal(Act.BuiltRack, state.People[ari].Goal.Code);
        Assert.Single(camp.Woodpile!);
        Assert.Null(pot.FiredAt);
    }

    [Fact]
    public void HouseholdPotteryKeepsItsEarlierDecisionWithoutWorkshops()
    {
        var old = At(new World(2326, rules: RuleSet.Pottery), 428);
        Assert.Null(CampAt(old).Workshop);
        Assert.Null(old.People[Tavi].LastPotFiredAt);
        Assert.Equal(426, CampAt(old).Pot!.ShapedAt);
        Assert.Equal(428, CampAt(old).Pot!.FiredAt);
        Assert.Null(CampAt(old).Pot!.Job);
        Assert.Null(old.People[Tavi].Wage);
    }
}
