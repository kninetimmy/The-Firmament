using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomesteadTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void DinaCanStayAfterTheSameMealAndBuildHerRoofFourHoursLater()
    {
        var earlier = new World(1408, rules: RuleSet.Generations);
        var world = new World(1408, rules: RuleSet.Homesteads);
        for (int hour = 1; hour <= 56; hour++)
        {
            earlier.Advance();
            world.Advance();
        }
        var meal = world.Observe().People.Single(p => p.Name == "Dina");
        Assert.Equal(Act.Ate, meal.Goal.Code);
        Assert.Equal(meal.Goal, earlier.Observe().People[meal.Id].Goal);
        earlier.Advance();
        world.Advance();
        Assert.Equal(Act.ReturningToCover, earlier.Observe().People[meal.Id].Goal.Code);
        var settled = world.Observe();
        var home = new CampBase(meal.At, meal.Goal.PatchId!.Value, 57);
        Assert.Equal(home, settled.People[meal.Id].Base);
        Assert.False(settled.Camps!.Single(c => c.Site == home.Site).Shelter!.Covered);
        var resumed = World.Restore(settled);
        for (int hour = 58; hour <= 61; hour++) resumed.Advance();
        var roof = resumed.Observe();
        Assert.Equal(home, roof.People[meal.Id].Base);
        Assert.Equal(Act.LaidRoof, roof.People[meal.Id].Goal.Code);
        Assert.True(roof.Camps!.Single(c => c.Site == home.Site).Shelter!.Covered);
    }

    // Stage the forager on a trail. Fruit, water, forks and boughs come from
    // the seed, and the forager must still win a claim before deciding.
    private static (World World, Person[] People) AtFruit(int x = 14, int y = -15, bool trained = false)
    {
        var world = new World(1422, rules: RuleSet.Homesteads);
        var people = (Person[])typeof(World).GetField("people", Fields)!.GetValue(world)!;
        int bank = y == -17 ? 12 : 13;
        people[0] = people[0] with
        {
            Home = new(22, y),
            At = new(x, y),
            Trail = Enumerable.Range(bank, 23 - bank).Reverse().Select(i => new Cell(i, y)).ToArray(),
            Memory = [],
            Hunger = 39,
            Thirst = 0,
            Fatigue = 0,
            Lesson = trained ? new(0, null) : null
        };
        return (world, people);
    }

    [Fact]
    public void SettlingCostsAnHourAndLeavesTheForksForLaterStudy()
    {
        var (world, people) = AtFruit();
        world.Advance();
        var meal = people[0];
        Assert.Equal(Act.Ate, meal.Goal.Code);
        Assert.Null(meal.Base);
        int patch = meal.Goal.PatchId!.Value;
        Assert.Equal(3, world.Observe().Patches[patch].Portions);

        world.Advance();
        var after = world.Observe();
        var person = after.People[0];
        Assert.Equal(new CampBase(meal.At, patch, after.Tick), person.Base);
        Assert.Equal(meal.Fatigue + 1, person.Fatigue);
        Assert.Equal(meal.Hunger + 1, person.Hunger);
        Assert.Equal(meal.Trail, person.Trail);
        Assert.Null(person.Lesson);
        Assert.Equal(3, after.Patches[patch].Portions);
        var bed = Assert.Single(after.Camps!).Shelter!;
        Assert.Equal(2, bed.Forks.Length);
        Assert.Equal(4, bed.Branches);
        Assert.Empty(bed.Parts);
        var entry = Assert.Single(after.Events, e => e.PersonId == person.Id && e.Code == Act.Adopt);
        Assert.Equal(meal.At, entry.CampSite);
        Assert.Equal(patch, entry.PatchId);
        Assert.Contains("two tree forks", entry.Detail);
        Assert.Contains("3 portions left", entry.Detail);
        Assert.Contains("Fresh water one step away", entry.Detail);
    }

    [Theory]
    [InlineData(15, -17, false, false)] // Four boughs, no forks and no lesson.
    [InlineData(15, -17, true, true)]
    [InlineData(14, -16, true, false)] // One fork and two boughs fall one short.
    public void TheMethodAndTheLocalMaterialsMustBothBeAvailable(int x, int y, bool trained, bool stays)
    {
        var (world, people) = AtFruit(x, y, trained);
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        world.Advance();
        Assert.Equal(stays, people[0].Base != null);
        Assert.Equal(stays, world.Observe().Camps!.Length > 0);
    }

    [Fact]
    public void AVisitorCanUseTheFinishedRoofWithoutKnowingHowToBuildOne()
    {
        var (world, people) = AtFruit(15, -17, trained: true);
        for (int i = 0; i < 16 && people[0].Goal.Code != Act.LaidRoof; i++) world.Advance();
        var camp = Assert.Single(world.Observe().Camps!);
        Assert.True(camp.Shelter!.Covered);
        Assert.Empty(camp.Shelter.Forks);
        Assert.Equal(0, camp.Shelter.Branches);
        people[0] = people[0] with { At = new(17, -17) };
        people[1] = people[1] with
        {
            Home = new(23, -17),
            Trail = [new(23, -17), .. people[0].Trail!],
            At = camp.Site,
            Memory = [],
            Hunger = 39,
            Thirst = 0,
            Fatigue = 0
        };
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        world.Advance();
        Assert.Equal(camp.Site, people[1].Base?.Site);
        Assert.Null(people[1].Lesson);
        Assert.Contains("shared roof", people[1].Goal.Reason);
    }

    [Fact]
    public void FourClaimsLeaveNoSurplusEvenForAWinner()
    {
        var (world, people) = AtFruit();
        for (int i = 1; i < 4; i++)
            people[i] = people[i] with
            {
                Home = new(22 - i, -15),
                At = people[0].At,
                Trail = people[0].Trail,
                Memory = [],
                Hunger = 39,
                Thirst = 0,
                Fatigue = 0
            };
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        Assert.Equal(0, Assert.Single(people[0].Memory).Portions);
        world.Advance();
        Assert.Null(people[0].Base);
        Assert.Empty(world.Observe().Camps!);
    }

    [Theory]
    [InlineData(17, false)]
    [InlineData(22, true)]
    public void ATeenagerOrACaregiverKeepsWalkingHome(int age, bool caring)
    {
        var (world, people) = AtFruit();
        people[0] = people[0] with { BornAt = -age * Frontier.HoursPerYear };
        if (caring)
            people[1] = people[1] with { BornAt = 1, ParentId = 0, Hunger = 0, At = people[0].At };
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        world.Advance();
        Assert.Equal(Act.ReturningToCover, people[0].Goal.Code);
        Assert.Null(people[0].Base);
    }

    [Theory]
    [InlineData(false, 22, 0, Act.ReturningToCover)]
    [InlineData(true, 16, 0, Act.ReturningToCover)]
    [InlineData(true, 22, 44, Act.SeekWater)]
    public void WaterAndReturnRoutesStillMatter(bool knowsBank, int homeX, int thirst, Act expected)
    {
        var (world, people) = AtFruit();
        people[0] = people[0] with
        {
            Home = new(homeX, -15),
            Trail = knowsBank ? people[0].Trail : people[0].Trail![..^1],
            Thirst = thirst
        };
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        world.Advance();
        Assert.Equal(expected, people[0].Goal.Code);
        Assert.Null(people[0].Base);
        Assert.Empty(world.Observe().Camps!);
    }

    [Fact]
    public void AForagerCannotSeeTheRoofAtHomeFallFromEightStepsAway()
    {
        var (world, people) = AtFruit();
        var beds = (ShelterPlot[])typeof(World).GetField("shelters", Fields)!.GetValue(world)!;
        var site = people[0].At;
        people[0] = people[0] with { At = people[0].Home, Hunger = 0 };
        beds[0] = new(people[0].Home, [Corner.NW, Corner.NE], 0, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 0), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 1)]);
        world.Advance();
        Assert.True(beds[0].Covered);
        people[0] = people[0] with { At = site, Hunger = 39 };
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        beds[0] = beds[0] with { Parts = beds[0].Parts[..^1] };
        world.Advance();
        Assert.Equal(Act.ReturningToCover, people[0].Goal.Code);
        Assert.Null(people[0].Base);
    }
}
