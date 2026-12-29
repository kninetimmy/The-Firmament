using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class DurableHomeTests
{
    [Fact]
    public void BuildingTheWallChangesWhoIsAwakeToVote()
    {
        static Snapshot ToVote(RuleSet level)
        {
            var world = new World(65795824, rules: level);
            for (int i = 0; i < 29; i++) world.Advance();
            return world.Observe();
        }

        var before = ToVote(RuleSet.Kilns);
        var after = ToVote(RuleSet.DurableHomes);
        Assert.Equal("Bela Cove", after.People[56].Name);
        Assert.Contains(before.Events, e => e.PersonId == 56 && e.Tick == 29 && e.Code == Act.Voted);
        Assert.Contains(after.Events, e => e.PersonId == 56 && e.Tick == 27 && e.Code == Act.PackedMud);
        Assert.Equal(Act.SleepUnderRoof, after.People[56].Goal.Code);
        Assert.DoesNotContain(after.Events, e => e.PersonId == 56 && e.Tick == 29 && e.Code == Act.Voted);
    }

    private static Snapshot Roof(RuleSet level = RuleSet.DurableHomes)
    {
        var start = CampAt(level);
        var builder = start.People[0] with
        {
            Lesson = new(2, null),
            BornAt = -45 * Frontier.HoursPerYear,
            LastPotFiredAt = null,
            Goal = new(Act.AtCamp, "At the bed.", start.Tick),
            Hunger = 5
        };
        var camp = start.Camps![0];
        var bed = camp.Shelter!;
        var pole = new CampPole(0, camp.Site, 450);
        bed = bed with { Parts = [bed.Parts[0], bed.Parts[1] with { Tick = 480, Pole = pole }] };
        return start with
        {
            People = [builder],
            Camps = [camp with { Shelter = bed, Reserve = null, Herd = new(2, 0, 0, 527, 527, null) }],
            Patches = [start.Patches[0] with { Portions = 1 }]
        };
    }

    [Fact]
    public void ColdAndPriorRepairsCanTurnTheSameShelterIntoAHouse()
    {
        var start = Roof();
        var hut = Next(start);
        Assert.Equal(Act.PackedMud, hut.People[0].Goal.Code);
        Assert.Equal(531, hut.Camps![0].Shelter!.Dwelling!.Mud!.DugAt);
        var shack = Next(hut);
        Assert.Equal(Act.BracedHome, shack.People[0].Goal.Code);
        var house = Next(shack);
        Assert.Equal(Act.HungDoor, house.People[0].Goal.Code);
        var bed = house.Camps![0].Shelter!;
        Assert.Equal(start.Camps![0].Shelter!.Parts, bed.Parts);
        Assert.Equal(0, bed.Branches);
        Assert.Equal(start.Camps[0].Woodpile, house.Camps[0].Woodpile);
        Assert.Equal(3 * Frontier.HoursPerYear, bed.RoofHours);
        Assert.Null(Next(Roof(RuleSet.Kilns)).Camps![0].Shelter!.Dwelling);
    }

    [Fact]
    public void ABraceKeepsTheRoofThroughItsFirstWinterButItStillWearsOut()
    {
        var before = Roof();
        var camp = before.Camps![0];
        var bed = camp.Shelter!;
        var braced = bed with { Dwelling = new(Brace: new(0, 520, null)) };
        bool Covered(ShelterPlot plot, int years)
        {
            int hour = 480 + years * Frontier.HoursPerYear - 1;
            var state = before with
            {
                Tick = hour,
                People = [before.People[0] with { Lesson = null, Hunger = World.Hungry }],
                Camps = [camp with { Shelter = plot, LastUsed = hour, Woodpile = null }]
            };
            return Next(state).Camps![0].Shelter!.Covered;
        }
        Assert.False(Covered(bed, 1));
        Assert.True(Covered(braced, 1));
        Assert.False(Covered(braced, 2));
    }

    [Fact]
    public void ReopeningRejectsADoorWithoutItsBrace()
    {
        var before = Roof();
        var camp = before.Camps![0];
        var bed = camp.Shelter! with { Dwelling = new(Door: new(0, 520, null)) };
        var bad = before with { Camps = [camp with { Shelter = bed }] };
        Assert.Throws<InvalidDataException>(() => Next(bad));
    }

    [Fact]
    public void ARepairCanJustifyBracingInSummerWithoutMudOrASecondPole()
    {
        var before = Roof();
        var camp = before.Camps![0];
        var bed = camp.Shelter!;
        var summer = before with
        {
            Tick = 850,
            Camps = [camp with { LastUsed = 850, Woodpile = [camp.Woodpile![0]], Herd = new(1, 0, 0, 847, 847, null) }]
        };
        var built = Next(summer);
        Assert.Equal(Act.BracedHome, built.People[0].Goal.Code);
        Assert.Null(built.Camps![0].Shelter!.Dwelling!.Mud);
        var bare = summer.Camps![0] with { Shelter = bed with { Branches = 0 } };
        var shortOfWood = Next(summer with { Camps = [bare] });
        Assert.Null(shortOfWood.Camps![0].Shelter!.Dwelling);
        Assert.Single(shortOfWood.Camps[0].Woodpile!);
    }
}
