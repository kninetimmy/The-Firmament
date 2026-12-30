using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class PowerTests
{
    private static Snapshot Bank(RuleSet rules)
    {
        var start = CampAt(rules);
        var site = new Cell(15086, -7617);
        var camp = start.Camps![0];
        var bed = camp.Shelter! with { Site = site };
        var worker = start.People[0] with
        {
            At = site,
            Home = site,
            Base = new(site, 0, 4),
            Trail = [site],
            Hunger = 0
        };
        return start with
        {
            Camps = [camp with { Site = site, Shelter = bed, Woodpile = [new(0, site, 504), new(0, site, 525)] }],
            People = [worker],
            Shelters = [bed],
            Patches = [start.Patches[0] with { Site = site }]
        };
    }

    [Fact]
    public void ACurrentAndAnotherBoughPayForTwoCakesInOneWatch()
    {
        var start = Bank(RuleSet.Waterwheels);
        var mill = new HandMill(0, 510, 1);
        var home = start.Camps![0] with { HandMill = mill };
        start = start with { Camps = [home], People = [start.People[0] with { Drying = new(1, 402) }] };
        var byHand = Next(start with { Rules = RuleSet.PassageLogs.Label() });
        Assert.Single(byHand.Camps![0].Reserve!, s => s.Food.MillerId == 0);
        Assert.Equal(1, byHand.Camps[0].Shelter!.Branches);
        var powered = Next(start);
        Assert.Equal(Act.TurnedWaterwheel, powered.People[0].Goal.Code);
        Assert.Equal(0, powered.Camps![0].Shelter!.Branches);
        Assert.Equal(2, powered.Camps[0].HandMill!.Uses);
        Assert.Equal([529, 530], powered.Camps[0].Reserve!.Select(p => p.Food.PackedAt));
        Assert.All(powered.Camps[0].Reserve!, p =>
        {
            Assert.Equal(0, p.Food.MillerId);
            Assert.Equal(531, p.Food.DriedAt);
        });
        Next(powered);

        var shortOfWood = Next(start with { Camps = [home with { Shelter = home.Shelter! with { Branches = 1 } }] });
        Assert.Equal(Act.MilledFood, shortOfWood.People[0].Goal.Code);
        var split = Next(start with { Camps = [home with { Shelter = home.Shelter! with { Branches = 0 } }] });
        Assert.Equal(Act.TurnedWaterwheel, split.People[0].Goal.Code);
        Assert.Single(split.Camps![0].Woodpile!);
        var noon = Next(start with { Tick = 539 });
        Assert.Equal(Act.MilledFood, noon.People[0].Goal.Code);
    }

    [Fact]
    public void ALooseLidMovesOncePerVesselAndTheBankedFuelIsSpent()
    {
        var start = Bank(RuleSet.SteamTrials);
        var home = start.Camps![0];
        var pole = new CampPole(0, home.Site, 410);
        var kiln = new PitKiln(new(0, home.Site, 405), Fuel: new(425, pole));
        var pot = new ClayPot(0, home.Site, 420, 425, pole);
        home = home with
        {
            Workshop = new PotteryWorkshop(0, 400, 101) { Kiln = kiln },
            Pot = pot,
            Reserve = null,
            Woodpile = null
        };
        start = start with { Camps = [home] };
        var earlier = Next(start with { Rules = RuleSet.Waterwheels.Label() });
        Assert.NotNull(earlier.Camps![0].Workshop!.Kiln!.Fuel);
        var trial = Next(start);
        Assert.Equal(Act.LiftedLid, trial.People[0].Goal.Code);
        Assert.Null(trial.Camps![0].Workshop!.Kiln!.Fuel);
        Assert.Equal(new SteamTrial(0, 531, pole), trial.Camps[0].Pot!.Trial);
        Assert.Single(Next(trial).Events, e => e.Code == Act.LiftedLid);
        var cold = home with { Workshop = home.Workshop with { Kiln = kiln with { Fuel = null } } };
        Assert.DoesNotContain(Next(start with { Camps = [cold] }).Events, e => e.Code == Act.LiftedLid);
        var forged = trial.Camps[0] with { Pot = pot with { Trial = new(0, 424, pole) } };
        Assert.Throws<InvalidDataException>(() => Next(trial with { Camps = [forged] }));
    }
}
