using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class PortCraftTests
{
    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    // Found the port while the crew can still sow without a lesson.
    // Leave the mate asleep while the navigator works.
    private static Snapshot Yard(RuleSet rules, int branches = 1, int? storedAt = null, int fatigue = 30)
    {
        var state = PortYardTests.AtYard(RuleSet.WellLifecycle, storedAt: storedAt).Observe();
        var port = state.Camps![0];
        var yard = port with
        {
            Shelter = port.Shelter! with { Branches = branches }
        };
        return state with
        {
            Rules = rules.Label(),
            Camps = [yard, state.Camps[1]],
            People = [state.People[0] with { Fatigue = fatigue }, state.People[1]]
        };
    }

    [Theory]
    [InlineData(RuleSet.BridgeBracing, 2, false)]
    [InlineData(RuleSet.HullCaulking, 1, false)]
    [InlineData(RuleSet.HullCaulking, 2, true)]
    [InlineData(RuleSet.Wagonways, 2, true)]
    [InlineData(RuleSet.PassageEstimates, 2, true)]
    [InlineData(RuleSet.CrossingMemory, 2, true)]
    public void ASpareBranchAndAnIdleHourSaveOneFittingWatch(RuleSet rules, int branches, bool sealedHull)
    {
        var world = Resume(Yard(rules, branches));
        world.Advance();
        world.Advance();
        var fitted = world.Observe().Camps![0];
        Assert.Equal(new HullFitting(1, 98), fitted.Freighter!.Hull);
        Assert.Null(fitted.Freighter.Caulking);
        Assert.Equal(branches - 1, fitted.Shelter!.Branches);

        world.Advance();
        var waiting = world.Observe();
        var port = waiting.Camps![0];
        var seams = sealedHull ? new HullCaulking(1, 99) : null;
        Assert.Equal(seams, port.Freighter!.Caulking);
        Assert.Equal(sealedHull ? 0 : branches - 1, port.Shelter!.Branches);
        if (sealedHull)
            Assert.Single(waiting.Events, e => e.Code == Act.CaulkedHull && e.CampSite == port.Site);
        else
            Assert.DoesNotContain(waiting.Events, e => e.Code == Act.CaulkedHull);
        Assert.Null(waiting.People[1].Crossing);
        Assert.Equal(3, waiting.Patches.Single(p => p.Site == port.Site).Portions);

        world = Resume(waiting);
        world.Advance();
        var packed = world.Observe();
        Assert.Null(packed.Camps![0].Freighter);
        Assert.Single(packed.Events, e => e.Code == Act.ProvisionedShip && e.Tick == 100);
        Assert.All(packed.People, p => Assert.Equal(seams, p.Crossing!.Caulking));

        for (int i = 0; i < (sealedHull ? 3 : 4); i++) world.Advance();
        Assert.All(world.Observe().People, p => Assert.Equal(Act.BuiltShip, p.Goal.Code));
        world.Advance();
        Assert.All(world.Observe().People, p =>
        {
            Assert.Equal(Act.BoardedShip, p.Goal.Code);
            Assert.NotEqual(port.Site, p.At);
        });
    }

    [Fact]
    public void TheFitterGathersASpareBeforeCaulkingAndSavesOneWatch()
    {
        // The first bough frames the hold. While the orchard recovers, the
        // fitter lines the well and collects a pole for the roof at H103.
        var state = Yard(RuleSet.ShoreCaulking, fatigue: 100);
        var site = state.Camps![0].Site;
        var world = Resume(state with
        {
            Patches = state.Patches.Select(p => p.Site == site ? p with { Portions = 1, RegrowHours = 5 } : p).ToArray()
        });
        for (int i = 0; i < 7; i++) world.Advance();
        var waiting = world.Observe();
        var roof = Assert.Single(waiting.Camps![0].Woodpile!);
        Assert.Equal(new HullFitting(1, 98), waiting.Camps[0].Freighter!.Hull);
        var old = Resume(waiting with { Rules = RuleSet.Territories.Label() });
        old.Advance();
        var control = old.Observe();
        Assert.Equal(Act.AtCamp, control.People[1].Goal.Code);
        Assert.Equal(roof, Assert.Single(control.Camps![0].Woodpile!));

        world.Advance();
        var stored = world.Observe();
        var port = stored.Camps![0];
        var take = Assert.Single(stored.Events, e => e.Tick == 104 && e.Code == Act.TriedSkill && e.PersonId == 1);
        var shore = Assert.IsType<Cell>(take.RiverStep);
        Assert.Equal(1, site.Distance(shore));
        Assert.NotEqual(roof.Tree, shore);
        Assert.Single(stored.Events, e => e.Tick == 104 && e.Code == Act.StoredPole && e.Tree == shore);
        Assert.Equal(Act.StoredPole, stored.People[1].Goal.Code);
        Assert.Equal(control.People[1].Fatigue + 3, stored.People[1].Fatigue);
        Assert.Equal([roof, new CampPole(1, shore, 104)], port.Woodpile!);
        Assert.Null(port.Freighter!.Caulking);

        world.History!.Add(World.ReplayPoint.InMemory(waiting));
        for (int i = 0; i < 4; i++) world.Advance();
        var sealedPort = world.Observe().Camps![0];
        Assert.Equal(roof, Assert.Single(sealedPort.Woodpile!));
        Assert.Equal(new HullCaulking(1, 108), sealedPort.Freighter!.Caulking);

        // They can finally provision at H137. An unsealed ship boards at H142.
        for (int i = 0; i < 33; i++) world.Advance();
        var end = world.Observe();
        Assert.Single(end.Events, e => e.Code == Act.CaulkedHull);
        Assert.All(end.People, p =>
        {
            Assert.Equal(Act.BoardedShip, p.Goal.Code);
            Assert.Equal(4, end.Tick - p.Crossing!.Since);
        });
        var replay = World.Revisit(end, end.Tick, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(end), JsonSerializer.Serialize(replay));
    }

    [Fact]
    public void CaulkingLeavesTheLastNeighboringDriftwoodForTheOceanRig()
    {
        var start = Yard(RuleSet.ShoreCaulking, fatigue: 100);
        var site = start.Camps![0].Site;
        var world = Resume(start with
        {
            Patches = start.Patches.Select(p => p.Site == site ? p with { Portions = 1, RegrowHours = 5 } : p).ToArray()
        });
        for (int i = 0; i < 7; i++) world.Advance();
        var waiting = world.Observe();
        var port = waiting.Camps![0];
        Assert.Single(port.Woodpile!);
        var land = new Frontier(start.Seed, true, true);
        var beaches = land.Neighbors(port.Site).Where(s => land.Terrain(s) == 'b').ToList();
        var last = beaches.First(s => s != port.Woodpile![0].Tree);
        var crew = waiting.People.Select(p => p with
        {
            Drying = null,
            Seamanship = p.Id == 1 ? 3 : 0,
            Lesson = new(2, null)
        }).ToArray();
        world = Resume(waiting with { People = crew });
        world.RestoreBoatWithdrawals(new([.. beaches.Where(s => s != last).Append(port.Site)
            .Select(s => new KeyValuePair<Cell, int>(s, waiting.Tick))], []));
        world.Advance();
        var ready = world.CaptureKeyframe();
        var rested = ready.People.Select(p => p with
        {
            Goal = new(Act.AtCamp, "Ready for the return trip.", ready.Tick),
            Fatigue = 0,
            Hunger = 0,
            Thirst = 0
        }).ToArray();
        var stocked = ready.Patches.Select(p => p.Site == port.Site ? p with { Portions = 4 } : p).ToArray();
        var sailing = Resume(ready with
        {
            People = rested,
            Patches = stocked,
            Camps = [ready.Camps![0] with { Reserve = null }, ready.Camps[1]]
        });
        for (int i = 0; i < 4 && sailing.Observe().People[1].Crossing == null; i++) sailing.Advance();
        Assert.Contains(sailing.Observe().Events, e => e.Code == Act.FittedCasks && e.RiverStep == last);
        Assert.All(sailing.Observe().People, p => Assert.Equal(port.Origin!.From, p.Crossing!.SupplyShore));
        Assert.Single(ready.Camps![0].Woodpile!);
    }

    [Fact]
    public void TheMillCanTakeTheSpareButReplayCannotTakeItsDriftwoodAgain()
    {
        var world = Resume(Yard(RuleSet.ShoreCaulking, fatigue: 100));
        for (int i = 0; i < 9; i++) world.Advance();
        var stored = world.Observe();
        var pile = stored.Camps![0].Woodpile!;
        Assert.Equal(2, pile.Length);
        world.History!.Add(World.ReplayPoint.InMemory(stored));
        world.Advance();
        var milled = world.Observe().Camps![0];
        Assert.Equal(106, milled.HandMill!.BuiltAt);
        Assert.Equal(pile[0], Assert.Single(milled.Woodpile!));

        for (int i = 0; i < 5; i++) world.Advance();
        var replay = World.Revisit(world.Observe(), 111, TestContext.Current.CancellationToken);
        var port = replay.Camps![0];
        var spare = port.Woodpile![1];
        Assert.Equal(111, spare.StoredAt);
        Assert.Equal(1, port.Site.Distance(spare.Tree));
        Assert.DoesNotContain(pile, pole => pole.Tree == spare.Tree);
        Assert.Contains(replay.Events, e => e.Tick == 111 && e.Code == Act.TriedSkill && e.RiverStep == spare.Tree);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void TheFoundingMateMeasuresThePassageAndOrdersAnHourEarlier(int branches)
    {
        // At H98 the distance estimate gives H133. Both portions keep until
        // H134, but not for two trips as long as the founding crossing.
        var start = Yard(RuleSet.PassageLogs, branches, storedAt: 86);
        var old = Resume(start with { Rules = RuleSet.HullCaulking.Label() });
        var world = Resume(start);
        old.Advance();
        world.Advance();
        var measured = world.Observe();
        var port = measured.Camps![0];
        Assert.Null(old.Observe().Camps![0].PassageLog);
        Assert.Null(port.Freighter);
        Assert.Equal(1, port.Origin!.PartnerId);
        Assert.True(98 + 2 * (port.Origin.SettledAt - port.Origin.DepartedAt) > 134);
        Assert.Equal(new PassageLog(1, 97), port.PassageLog);
        Assert.Single(measured.Events, e => e.Code == Act.MeasuredPassage && e.PersonId == 1 && e.CampSite == port.Site);

        world = Resume(measured);
        world.Advance();
        old.Advance();
        var ordered = world.Observe().Camps![0];
        Assert.Equal(new Freighter(1, 98), ordered.Freighter);
        Assert.Equal(2, ordered.Reserve!.Length);
        Assert.All(ordered.Reserve, s => Assert.Equal(134L, s.Food.SpoilsAt));
        Assert.Null(old.Observe().Camps![0].Freighter);
        old.Advance();
        var control = old.Observe();
        // In the control the mill gets first call on the wood at H97.
        Assert.Contains(control.Events, e => e.Tick == 97 && e.Code == Act.BuiltHandMill);
        if (branches == 1)
        {
            Assert.Equal(0, control.Camps![0].Shelter!.Branches);
            Assert.Null(control.Camps[0].Freighter);
        }
        else Assert.Equal(new Freighter(1, 99), control.Camps![0].Freighter);
    }

    // Give the original crew a longer founding passage, then let the
    // navigator measure it at the yard before either sailor needs a meal.
    private static Snapshot MeasuredYard(RuleSet rules, int hours, bool dry = true, bool distant = false)
    {
        const int settled = 354, ready = 384;
        var start = SeaRouteTests.FoundPort(RuleSet.WellLifecycle);
        var port = start.Camps!.Single(c => c.Origin != null);
        var chart = port.Origin! with { DepartedAt = settled - hours, SettledAt = settled };
        if (distant) chart = chart with { From = port.Site with { X = port.Site.X - 1401 } };
        port = port with
        {
            Founded = chart.SettledAt,
            Origin = chart,
            Well = port.Well! with { DugAt = chart.SettledAt - 2 }
        };
        var crew = start.People.Select(p => p with { WaterHoles = default }).ToArray();
        var yard = SeaRouteTests.Harbour(start with { Tick = chart.SettledAt, Camps = [port], People = crew },
            dry: dry, ready: ready).Observe();
        var food = new Provision(0, ready - 1, ready) { DriedAt = ready };
        var full = yard.Camps![0] with { Reserve = [new(0, food), new(1, food)] };
        var world = Resume(yard with
        {
            Rules = rules.Label(),
            Camps = [full, yard.Camps[1]],
            People = [yard.People[0] with { Fatigue = 30 }, yard.People[1]]
        });
        world.Advance();
        var measured = world.Observe();
        var entry = Assert.Single(measured.Events, e => e.Code == Act.MeasuredPassage);
        Assert.Equal(new PassageLog(1, ready + 1), measured.Camps![0].PassageLog);
        Assert.Equal(!rules.HasPassageEstimates || hours < 168, entry.Detail.Contains("I'll allow at least"));
        return measured;
    }

    [Theory]
    [InlineData(RuleSet.Territories, 168, true)]
    [InlineData(RuleSet.Territories, 200, true)]
    [InlineData(RuleSet.PassageEstimates, 167, true)]
    [InlineData(RuleSet.PassageEstimates, 168, false)]
    [InlineData(RuleSet.PassageEstimates, 200, false)]
    [InlineData(RuleSet.CrossingMemory, 200, false)]
    public void ALongFoundingPassageCannotByItselfEmptyAStockedShelf(RuleSet rules, int hours, bool order)
    {
        var world = Resume(MeasuredYard(rules, hours));
        world.Advance();
        var state = world.Observe();
        var port = state.Camps![0];
        Assert.Equal(2, port.Reserve!.Length);
        Assert.All(port.Reserve, portion => Assert.Equal(state.Tick + 333L, portion.Food.SpoilsAt));
        Assert.Equal(order, port.Freighter != null);
        Assert.Equal(order, state.Events.Any(e => e.Code == Act.StartedFreighter));
    }

    [Theory]
    [InlineData(RuleSet.Territories, 200, true)]
    [InlineData(RuleSet.PassageEstimates, 167, true)]
    [InlineData(RuleSet.PassageEstimates, 168, false)]
    [InlineData(RuleSet.PassageEstimates, 200, false)]
    public void OnePortionStillSendsAShipButTheCrewOnlyCitesAUsefulTally(RuleSet rules, int hours, bool cited)
    {
        var state = MeasuredYard(rules, hours);
        var port = state.Camps![0];
        var shortShelf = port with { Reserve = [port.Reserve![0]] };
        var world = Resume(state with { Camps = [shortShelf, state.Camps[1]] });
        // Frame, fit, vote on the last portion, then provision the ship.
        for (int i = 0; i < 4; i++) world.Advance();
        var packed = world.Observe();
        Assert.Single(packed.Events, e => e.Code == Act.ProvisionedShip);
        var plan = Assert.Single(packed.Events, e => e.Code == Act.PlannedSupplyRun && e.PersonId == 1);
        Assert.Equal(cited, plan.Detail.Contains($"tally allows {2 * hours} hours"));
        var back = SeaRouteTests.Cross(world);
        Assert.Contains(back.Events, e => e.Code == Act.DriedCargo);
        Assert.Contains(back.Events, e => e.Code == Act.SuppliedPort);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiscountingALongTallyDoesNotExtendTheRangeOfCargo(bool distant)
    {
        var state = MeasuredYard(RuleSet.PassageEstimates, 200, dry: false, distant: distant);
        var empty = state.Camps![0] with { Reserve = null };
        var world = Resume(state with { Camps = [empty, state.Camps[1]] });
        for (int i = 0; i < 4; i++) world.Advance();
        var waiting = world.Observe();
        Assert.Equal(!distant, waiting.Camps![0].Freighter?.Hull != null);
        Assert.DoesNotContain(waiting.Events, e => e.Code == Act.PlannedSupplyRun);
    }

    [Fact]
    public void AReopenedChartNeedsEvidenceFromTheNamedWorker()
    {
        var world = Resume(Yard(RuleSet.PassageLogs, storedAt: 86));
        world.Advance();
        var saved = world.Observe();
        var port = saved.Camps![0];
        var forged = port with { PassageLog = port.PassageLog! with { WorkerId = 0 } };
        Assert.Throws<InvalidDataException>(() => Resume(saved with { Camps = [forged, saved.Camps[1]] }));
    }

    [Fact]
    public void AShipCannotBeSealedDuringTheHourItWasPacked()
    {
        var world = Resume(Yard(RuleSet.HullCaulking, branches: 2));
        for (int i = 0; i < 4; i++) world.Advance();
        var saved = world.Observe();
        var ship = saved.People[1].Crossing!;
        var late = ship with { Caulking = ship.Caulking! with { Tick = ship.Since } };
        var crew = saved.People.Select(p => p with { Crossing = late }).ToArray();
        Assert.Throws<InvalidDataException>(() => Resume(saved with { People = crew }));
    }
}
