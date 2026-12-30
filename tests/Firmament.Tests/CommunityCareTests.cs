using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class CommunityCareTests
{
    private static readonly Cell Bank = new(15064, -7680);
    private static readonly Cell NextBank = new(15065, -7680);

    private static Snapshot AtBank(RuleSet rules, Commons square)
    {
        var start = new World(2326, rules: rules).Observe();
        var residents = start.People.Take(2).Select(p => p with
        {
            At = Bank,
            Home = Bank,
            Base = new(Bank, 0, 5),
            Trail = [Bank],
            Hunger = 0,
            Thirst = p.Id == 1 ? 49 : 0,
            Fatigue = 0,
            Memory = [new(0, 1, 218)],
            Goal = new(Act.AtCamp, "At the shared roof.", 218),
            Lesson = new(2, null),
            Pursuit = new(Ambition.Provide, 1)
        }).ToArray();
        var roof = new ShelterPlot(Bank, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        return start with
        {
            Tick = 218,
            People = residents,
            Camps = [new(Bank, 0, 4, 218, 12, 168) { Shelter = roof, Commons = square }],
            Shelters = [roof, roof],
            Patches = [new(0, "Riverbank pears", Bank, 1, 1, 12)],
            Fire = new(0, 1, 5, 0),
            Events = []
        };
    }

    private static void BringLesson(Snapshot state, Act method)
    {
        state.People[1] = state.People[1] with { Practices = [new(method, NextBank, 50, 50)] };
        state.People[0] = state.People[0] with { Practices = [new(method, NextBank, 51, null, new(1, 51, 50))] };
    }

    [Fact]
    public void ReturningWasteCanPromptAnHourOfWorkBeforeTheNextDrink()
    {
        var square = new Commons(0, 12, CrowdedAt: 216, SickAt: 24, CleanedAt: 25);
        var state = AtBank(RuleSet.WaterProtection, square);
        var earlier = Next(state with { Rules = RuleSet.Cooling.Label() });
        Assert.Equal(new Illness(Bank, 219, 243), earlier.People[1].Illness);

        var after = Next(state);
        Assert.Equal((Act.ProtectedWater, 2), (after.People[0].Goal.Code, after.People[0].Fatigue));
        Assert.Equal(square with { CrowdedAt = null, CleanedAt = 219 }, after.Camps![0].Commons);
        Assert.Equal(Act.Drank, after.People[1].Goal.Code);
        Assert.Null(after.People[1].Illness);
        var work = Assert.Single(after.Events, e => e.Code == Act.ProtectedWater);
        Assert.Equal(Bank, work.CampSite);
        Assert.Contains("hour 24", work.Detail);
        Assert.Contains("hour 216", work.Detail);

        state.People[0] = state.People[0] with { Hunger = World.Hungry };
        Assert.NotNull(Next(state).People[1].Illness);
    }

    [Fact]
    public void OldWasteNoLongerThreatensADrinkerOrCostsAnotherHour()
    {
        var state = AtBank(RuleSet.Nursing, new(0, 12, CrowdedAt: 216, SickAt: 24, CleanedAt: 25));
        var after = Next(state with { Tick = 239 });
        Assert.Equal(state.Camps![0].Commons, after.Camps![0].Commons);
        Assert.Equal(Act.Drank, after.People[1].Goal.Code);
        Assert.Null(after.People[1].Illness);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.ProtectedWater);
    }

    [Fact]
    public void AStudentCanProtectTheFirstDrinkWithoutAHistoryOfSicknessHere()
    {
        var state = AtBank(RuleSet.WaterProtection, new(0, 12, CrowdedAt: 216));
        Assert.NotNull(Next(state).People[1].Illness);
        BringLesson(state, Act.ProtectedWater);
        var after = Next(state);
        Assert.Equal(Act.ProtectedWater, after.People[0].Goal.Code);
        Assert.Equal(Act.Drank, after.People[1].Goal.Code);
        Assert.Null(after.People[1].Illness);
    }

    [Fact]
    public void AStudentCanTendAnIllnessFromElsewhereButOnlyInPerson()
    {
        var state = AtBank(RuleSet.Nursing, new(0, 12));
        var illness = new Illness(NextBank, 216, 240);
        state.People[1] = state.People[1] with { Illness = illness, Trail = [NextBank, Bank] };
        Assert.Equal(illness, Next(state).People[1].Illness);
        BringLesson(state, Act.NursedNeighbor);
        var after = Next(state);
        Assert.Equal(Act.NursedNeighbor, after.People[0].Goal.Code);
        Assert.Equal(illness with { Until = 234 }, after.People[1].Illness);

        state.People[1] = state.People[1] with { At = NextBank };
        Assert.Equal(illness, Next(state).People[1].Illness);
    }

    [Fact]
    public void TheFirstSicknessStillNeedsCleanupThenOneHourOfCareShortensRecovery()
    {
        var state = AtBank(RuleSet.Nursing, new(0, 12, CrowdedAt: 216));
        var sick = Next(state);
        Assert.Equal(new Illness(Bank, 219, 243), sick.People[1].Illness);
        var cleaned = Next(sick);
        Assert.Equal(Act.CleanedCommons, cleaned.People[0].Goal.Code);
        Assert.Equal(sick.People[1].Illness, cleaned.People[1].Illness);
        var earlier = Next(cleaned with { Rules = RuleSet.WaterProtection.Label() });
        Assert.Equal(sick.People[1].Illness, earlier.People[1].Illness);

        var cared = Next(cleaned);
        Assert.Equal(Act.NursedNeighbor, cared.People[0].Goal.Code);
        Assert.Equal(cleaned.People[0].Fatigue + 2, cared.People[0].Fatigue);
        Assert.Equal(new Illness(Bank, 219, 237), cared.People[1].Illness);
        var work = Assert.Single(cared.Events, e => e.Code == Act.NursedNeighbor);
        Assert.Contains(cared.People[1].Name, work.Detail);
        Assert.Contains("hour 220", work.Detail);

        var world = new World(cared.Seed, rules: cared.Level);
        World.ReplayIndex.Resume(world, cared);
        for (int hour = cared.Tick; hour < 237; hour++) world.Advance();
        var end = world.Observe();
        Assert.Null(end.People[1].Illness);
        Assert.Single(end.Events, e => e.Code == Act.NursedNeighbor);
        Assert.Contains(end.Events, e => e.Code == Act.RecoveredFromIllness && e.PersonId == 1 && e.Tick == 237);
    }
}
