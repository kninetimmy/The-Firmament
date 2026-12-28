using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TownWorkTests
{
    private const int Wren = 172, Dara = 154;
    private static readonly Cell Farm = new(-30937, -5699);
    private static readonly Cell Home = new(-30937, -5700);

    private static World Arriving() => DeepState.Control(2339, RuleSet.TownWork, 83);

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    [Fact]
    public void AShiftNextDoorPaysWithoutGivingUpASoundHome()
    {
        var world = Arriving();
        var home = world.Observe().People[Wren].Base;
        world.Advance();
        var state = world.Observe();
        Assert.Equal(home, state.People[Wren].Base);
        Assert.NotNull(state.People[Wren].Wage);
        var shift = Assert.Single(state.Events, e => e.Code == Act.WorkedNextDoor);
        Assert.True(World.IsSettlementEvent(shift));
        Assert.DoesNotContain(state.Events, e => e.Code == Act.MovedForWork);
        world.Advance();
        Assert.Equal(0, world.Observe().People[Wren].Hunger);
    }

    [Fact]
    public void BelaWalksFromAReportBeforeTakingANewBed()
    {
        const int bela = 116;
        var world = DeepState.Control(2339, RuleSet.TownWork, 153);
        var home = world.Observe().People[bela].Base;
        Assert.Equal(new Cell(-30924, -5696), home!.Site);
        for (int i = 1; i <= 2; i++)
        {
            world.Advance();
            var walker = world.Observe().People[bela];
            Assert.Equal(Act.SoughtWork, walker.Goal.Code);
            Assert.Equal(new Cell(home.Site.X - i, home.Site.Y), walker.At);
            Assert.Equal(home, walker.Base);
        }
        world.Advance();
        var hired = world.Observe();
        Assert.Equal(new Cell(-30926, -5696), hired.People[bela].Base!.Site);
        Assert.NotNull(hired.People[bela].Wage);
        Assert.Contains(hired.Events, e => e.Tick == 156 && e.PersonId == bela && e.Code == Act.MovedForWork);
    }

    [Fact]
    public void AfterAShortageWrenMovesOnlyAfterDryingDarasSurplusAndEatsTheWageNextHour()
    {
        var arrival = Arriving().Observe();
        arrival.People[Wren] = arrival.People[Wren] with { Pressure = new(Home, 82, 2, 1) };
        var world = Resume(arrival);
        var visitor = arrival.People[Wren];
        Assert.Equal((Act.SoughtWork, Farm, Home), (visitor.Goal.Code, visitor.At, visitor.Base!.Site));
        var shelf = arrival.Camps!.Single(c => c.Site == Farm).Reserve!;
        Assert.Equal([80, 82], shelf.Select(s => s.Food.PackedAt));

        world.Advance();
        var hired = world.Observe();
        var worker = hired.People[Wren];
        Assert.Equal((Farm, 84), (worker.Base!.Site, worker.Base.Since));
        Assert.Equal(shelf[0], worker.Wage);
        var dried = Assert.Single(hired.Camps!.Single(c => c.Site == Farm).Reserve!);
        Assert.Equal(shelf[1] with { Food = shelf[1].Food with { DriedAt = 84 } }, dried);
        var move = Assert.Single(hired.Events, e => e.Code == Act.MovedForWork);
        Assert.Equal((Wren, Farm), (move.PersonId, move.CampSite));
        Assert.True(World.IsSettlementEvent(move));
        Assert.True(World.IsExpansionEvent(move.Code));
        Assert.Contains(hired.Events, e => e.Code == Act.Leave && e.PersonId == Wren && e.CampSite == Home);
        Assert.Contains(hired.Events, e => e.Code == Act.Adopt && e.PersonId == Wren && e.CampSite == Farm);

        world.Advance();
        var fed = world.Observe().People[Wren];
        Assert.Equal((Act.CampMeal, 0), (fed.Goal.Code, fed.Hunger));
        Assert.Null(fed.Wage);

        var earlier = DeepState.Control(2339, RuleSet.PortWatch, 85).Observe();
        Assert.Equal(Home, earlier.People[Wren].Base!.Site);
        Assert.DoesNotContain(earlier.Events, e => e.Code is Act.MovedForWork or Act.SoughtWork);
    }

    [Theory]
    [InlineData("last portion")]
    [InlineData("hungry host")]
    [InlineData("resident specialist")]
    [InlineData("waste")]
    [InlineData("no farm")]
    [InlineData("no practice")]
    public void AnEarlierCallCannotGuaranteeAJob(string change)
    {
        var state = Arriving().Observe();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Farm);
        var farm = state.Camps![index];
        var host = state.People[Dara];
        switch (change)
        {
            case "last portion": state.Camps[index] = farm with { Reserve = [farm.Reserve![0]] }; break;
            case "hungry host": state.People[Dara] = host with { Hunger = World.Hungry - 1 }; break;
            case "resident specialist": state.People[Dara] = host with { Drying = new(1, 75) }; break;
            case "waste": state.Camps[index] = farm with { Commons = new(Dara, 80, 83) }; break;
            case "no farm": state.Camps[index] = farm with { Field = null }; break;
            case "no practice": state.People[Wren] = state.People[Wren] with { Drying = null }; break;
            default: throw new ArgumentOutOfRangeException(nameof(change));
        }
        var world = Resume(state);
        world.Advance();
        var next = world.Observe();
        Assert.Equal(Home, next.People[Wren].Base!.Site);
        Assert.Null(next.People[Wren].Wage);
        Assert.DoesNotContain(next.Events, e => e.Code == Act.MovedForWork);
    }

    [Fact]
    public void WrenHasToVisitToFindOutThatTheWorkIsGone()
    {
        var state = DeepState.Control(2339, RuleSet.TownWork, 82).Observe();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Farm);
        state.Camps![index] = state.Camps[index] with { Reserve = null };
        var world = Resume(state);
        world.Advance();
        var visitor = world.Observe().People[Wren];
        Assert.Equal((Act.SoughtWork, Farm), (visitor.Goal.Code, visitor.At));
        Assert.Equal(TownTrade.None, visitor.Sites!.Single(s => s.Site == Farm).Work);
        world.Advance();
        Assert.Equal(Home, world.Observe().People[Wren].Base!.Site);
        Assert.DoesNotContain(world.ReadJournal().Events, e => e.Code == Act.MovedForWork);
    }

    [Fact]
    public void AChildFollowsTheWorkerToTheNewFarm()
    {
        var world = DeepState.Control(2339, RuleSet.TownWork, 442);
        var state = world.Observe();
        var parent = state.People[169];
        var child = state.People[317];
        Assert.Equal(parent.Id, child.Caregiver?.PersonId ?? child.ParentId);
        Assert.Equal(442, parent.Base!.Since);
        Assert.Equal(parent.Base.Site, child.At);
        Assert.Contains(state.Events, e => e.Tick == 442 && e.PersonId == parent.Id && e.Code == Act.MovedForWork);
    }

    [Fact]
    public void ACheckpointCannotIntroduceAnUnknownTrade()
    {
        var state = Arriving().Observe();
        var sites = state.People[Wren].Sites!;
        int index = Array.FindIndex(sites, s => s.Site == Farm);
        sites[index] = sites[index] with { Work = (TownTrade)99 };
        Assert.Throws<InvalidDataException>(() => Resume(state));
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
    }

    [Fact]
    public void AVisitedWorkshopNeedsARealLoadAndPaysFromAnotherHousehold()
    {
        var state = Arriving().Observe();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Farm);
        var farm = state.Camps![index];
        var shelf = farm.Reserve!;
        var visitor = state.People[Wren];
        state.People[Wren] = visitor with
        {
            LastPotFiredAt = 60,
            Sites = [.. visitor.Sites!.Select(s => s.Site == Farm ? s with { Work = TownTrade.Pottery } : s)]
        };
        var bench = new PotteryWorkshop(Dara, 76, 58, new(Dara, Farm, 79));
        state.Camps[index] = farm with
        {
            Workshop = bench,
            Woodpile = [new(Dara, Home, 70), new(Dara, Home, 75)]
        };
        var world = Resume(state);
        world.Advance();
        var hired = world.Observe();
        var workshop = hired.Camps![index];
        Assert.Equal(Farm, hired.People[Wren].Base!.Site);
        Assert.Equal(shelf[0], hired.People[Wren].Wage);
        Assert.Equal(new PotteryJob(76, Dara, 79, shelf[0]), workshop.Pot!.Job);
        Assert.Equal(Wren, workshop.Pot.MakerId);
        Assert.Null(workshop.Workshop!.Load);
        Assert.Equal(shelf[1], Assert.Single(workshop.Reserve!));

        state.Camps[index] = state.Camps[index] with { Workshop = bench with { Load = null } };
        var empty = Resume(state);
        empty.Advance();
        Assert.Equal(Home, empty.Observe().People[Wren].Base!.Site);
    }

    [Fact]
    public void ARememberedOfferReplaysAcrossWorkerCounts()
    {
        var serial = DeepState.Control(2339, RuleSet.TownWork, 82);
        var parallel = new World(2339, rules: RuleSet.TownWork) { DecisionWorkers = 4, CampSightingGroups = 4 };
        for (int i = 0; i < 82; i++) parallel.Advance();
        Assert.Equal(serial.ReadJournal().Events, parallel.ReadJournal().Events);
        DeepState.SameAhead(serial, parallel, 6);
        var replay = World.Restore(serial.Observe());
        DeepState.SameAhead(serial, replay, 6);
    }
}
