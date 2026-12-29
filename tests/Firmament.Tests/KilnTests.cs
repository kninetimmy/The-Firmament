using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class KilnTests
{
    private static readonly Cell Rich = new(15086, -7619);

    private static Snapshot WithRock(Cell rock, RuleSet rules = RuleSet.Kilns)
    {
        var start = CampAt(rules);
        var camp = start.Camps![0];
        var load = new RockLoad(0, new(rock, 211), 515, camp.Site, 528);
        return start with
        {
            Camps = [camp with { Workshop = new(0, 205, 101), Reserve = null, Ore = [load] }],
            Excavations = [new(rock, 1)]
        };
    }

    [Fact]
    public void ALoadMotivatesADraftChannelAndOnePoleFiresExactlyTwoBatches()
    {
        var before = WithRock(Rich);
        var lined = Next(before);
        var camp = lined.Camps![0];
        Assert.Equal(Act.LinedKiln, lined.People[0].Goal.Code);
        Assert.Equal(531, camp.Workshop!.Kiln!.Lining.DugAt);
        Assert.Null(camp.Workshop.Kiln.Flue);
        Assert.Null(camp.LastSmelt);
        var dry = Next(lined);
        Assert.Null(dry.Camps![0].Workshop!.Kiln!.Flue);
        var draft = Next(dry);
        Assert.Equal(Act.BuiltSmelter, draft.People[0].Goal.Code);
        Assert.Equal(533, draft.Camps![0].Workshop!.Kiln!.Flue!.Tick);
        var first = Next(draft);
        var hot = first.Camps![0];
        Assert.True(hot.LastSmelt!.Bead);
        Assert.Equal(1, hot.Beads);
        Assert.Single(hot.Woodpile!);
        Assert.Equal(new Charcoal(534, hot.LastSmelt.Fuel), hot.Workshop!.Kiln!.Fuel);

        var second = Next(first with { Camps = [hot with { Ore = camp.Ore }] });
        var spent = second.Camps![0];
        Assert.Equal(534, spent.LastSmelt!.CharcoalAt);
        Assert.Equal(2, spent.Beads);
        Assert.Null(spent.Workshop!.Kiln!.Fuel);
        Assert.Equal(hot.Woodpile, spent.Woodpile);
        var third = Next(second with { Camps = [spent with { Ore = camp.Ore }] });
        Assert.Single(third.Camps![0].Ore);
        Assert.Equal(2, third.Camps[0].Beads);
        Assert.Null(Next(WithRock(Rich, RuleSet.HouseholdCrafts)).Camps![0].Workshop!.Kiln);
    }

    [Fact]
    public void PoorRockStillCostsAChargeAndDoesNotTeachSmelting()
    {
        var state = WithRock(new(15088, -7629));
        for (int hour = 0; hour < 4; hour++) state = Next(state);
        Assert.Equal(Act.FailedSmelt, state.People[0].Goal.Code);
        Assert.Null(state.People[0].Smelting);
        Assert.False(state.Camps![0].LastSmelt!.Bead);
        Assert.Equal(0, state.Camps[0].Beads);
        Assert.Single(state.Camps[0].Woodpile!);
    }

    [Fact]
    public void AHelperLearnsFrictionWithoutBeingCreditedWithAPotOrABead()
    {
        var before = WithRock(Rich);
        var maker = before.People[0];
        var helper = maker with { Id = 1, Name = "Helper", LastPotFiredAt = null };
        var lined = Next(before with { People = [maker, helper], Shelters = [.. before.Shelters!, before.Shelters![0]] });
        var pupil = lined.People[1];
        Assert.Equal(new FiringLesson(0, 531, 101), pupil.FiringLesson);
        Assert.Equal(Act.LearnedFiring, pupil.Goal.Code);
        Assert.Null(pupil.LastPotFiredAt);
        Assert.Null(pupil.Smelting);
        var away = new Cell(15087, -7628);
        var teacher = lined.People[0] with { At = away, Trail = [maker.At, away] };
        var cold = lined with { People = [teacher, pupil with { Fatigue = 22 }] };
        Assert.Contains(Next(cold).Events, e => e.Code == Act.LitHearth && e.PersonId == 1);
    }
}
