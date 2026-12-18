using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FamilyCampTests
{
    // Stage the ages and walks. Ana must still win a meal, adopt the bed
    // and build its roof before Bram arrives at the same wild pear tree.
    private static (World World, Person[] People) Visit(RuleSet rules = RuleSet.Households, int hours = 6)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var world = new World(1422, rules: rules);
        typeof(World).GetField("tick", fields)!.SetValue(world, 18 * Frontier.HoursPerYear + 1);
        var people = (Person[])typeof(World).GetField("people", fields)!.GetValue(world)!;
        var site = new Cell(14, -15);
        var bank = new Cell(13, -15);
        var home = new Cell(15, -15);
        people[0] = people[0] with
        {
            BornAt = -24 * Frontier.HoursPerYear,
            Home = new(17, -15),
            At = site,
            Trail = [new(17, -15), new(16, -15), home, site, bank],
            Memory = [],
            Hunger = 39,
            Thirst = 0,
            Fatigue = 23,
            Lesson = new(1, null)
        };
        for (int i = 0; i < hours; i++) world.Advance();
        people[1] = people[1] with
        {
            BornAt = 1,
            Home = home,
            At = site,
            Trail = [home, site, bank],
            Memory = [],
            Hunger = 39,
            Thirst = 0,
            Fatigue = 0
        };
        return (world, people);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BramSpendsAnHourJoiningAnaAfterHisOwnMeal(bool caregiver)
    {
        var (world, people) = Visit();
        if (caregiver)
        {
            people[2] = people[2] with { Goal = new(Act.Died, "Died.", 2) };
            people[1] = people[1] with { ParentId = 2, Caregiver = new(0, 3) };
        }
        var site = people[0].Base!.Site;
        int patch = people[0].Base!.PatchId;
        Assert.Equal(3, world.Observe().Patches[patch].Portions);
        world.Advance();
        var meal = world.Observe();
        var bram = meal.People[1];
        var bed = meal.Camps!.Single(c => c.Site == site);
        Assert.True(bed.Shelter!.Covered);
        Assert.False(meal.Shelters![bram.Id].Covered);
        Assert.Equal(Act.Ate, bram.Goal.Code);
        Assert.Equal(patch, bram.Goal.PatchId);
        Assert.Equal(2, meal.Patches[patch].Portions);
        Assert.Null(bram.Base);

        world.Advance();
        var joined = world.Observe();
        var resident = joined.People[bram.Id];
        Assert.Equal(new CampBase(site, patch, joined.Tick), resident.Base);
        Assert.Equal(bram.Home, resident.Home);
        Assert.Equal(bram.Trail, resident.Trail);
        Assert.Null(resident.Lesson);
        Assert.Equal(bram.Hunger + 1, resident.Hunger);
        Assert.Equal(bram.Fatigue + 1, resident.Fatigue);
        Assert.Equal(2, joined.Patches[patch].Portions);
        Assert.Equal(new Sighting(patch, 2, joined.Tick), Assert.Single(resident.Memory));
        Assert.Equal(bed.Uses + 1, joined.Camps!.Single(c => c.Site == site).Uses);
        var entry = Assert.Single(joined.Events, e => e.PersonId == bram.Id && e.Code == Act.Adopt);
        Assert.Equal(joined.Tick, entry.Tick);
        Assert.Equal(site, entry.CampSite);
        Assert.Equal(patch, entry.PatchId);
        Assert.Contains(caregiver ? "Ana, my former caregiver" : "Ana, my parent", entry.Detail);
        Assert.Contains("shared roof", entry.Detail);
        Assert.Contains("2 portions at Wild pears", entry.Detail);
        Assert.Contains("Fresh water one step away", entry.Detail);
    }

    [Fact]
    public void BramChecksTheFoodAfterWalkingOverFromHome()
    {
        var (world, people) = Visit();
        var site = people[0].Base!.Site;
        int patch = people[0].Base!.PatchId;
        people[1] = people[1] with
        {
            At = people[1].Home,
            Hunger = 10,
            Goal = new(Act.Rested, "Woke up at home.", world.ReadJournal().Tick)
        };
        world.Advance();
        var visit = world.Observe();
        Assert.Equal(Act.VisitFamily, visit.People[1].Goal.Code);
        Assert.Equal(site, visit.People[1].At);
        Assert.Null(visit.People[1].Base);
        world.Advance();
        var joined = world.Observe();
        Assert.Equal(new CampBase(site, patch, joined.Tick), joined.People[1].Base);
        Assert.Contains(joined.People[1].Memory, m => m.PatchId == patch && m.Tick == joined.Tick);
        Assert.Equal(12, joined.People[1].Hunger);
    }

    [Fact]
    public void EarlierRulesSendBramHomeAfterTheSameMeal()
    {
        var (world, people) = Visit(RuleSet.FamilyDays);
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        world.Advance();
        Assert.Equal(Act.ReturningToCover, people[1].Goal.Code);
        Assert.Null(people[1].Base);
    }

    [Fact]
    public void BramCannotBorrowAnasRouteToWater()
    {
        var (world, people) = Visit();
        people[1] = people[1] with { Trail = [people[1].Home, people[1].At] };
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        world.Advance();
        Assert.Null(people[1].Base);
    }

    [Fact]
    public void AnAbsentParentCannotBeJoined()
    {
        var (world, people) = Visit();
        world.Advance();
        people[0] = people[0] with { At = new(13, -15) };
        world.Advance();
        Assert.Null(people[1].Base);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Frontier.HoursPerYear)]
    public void NeitherAFounderNorASeventeenYearOldJoins(int birth)
    {
        var (world, people) = Visit();
        people[1] = people[1] with { BornAt = birth };
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        world.Advance();
        Assert.Null(people[1].Base);
    }

    [Fact]
    public void ABeamIsNotYetARoofWhenBramDecides()
    {
        var (world, people) = Visit(hours: 4);
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        Assert.False(Assert.Single(world.Observe().Camps!).Shelter!.Covered);
        world.Advance();
        Assert.Equal(Act.LaidRoof, people[0].Goal.Code);
        Assert.Null(people[1].Base);
    }

    [Fact]
    public void ThreeHungryVisitorsLeaveNoFruitForAnotherDay()
    {
        var (world, people) = Visit();
        foreach (var (id, home) in new[] { (2, new Cell(13, -15)), (4, new Cell(16, -15)) })
            people[id] = people[id] with
            {
                Home = home,
                At = people[1].At,
                Trail = people[0].Trail,
                Memory = [],
                Hunger = 39,
                Thirst = 0
            };
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        Assert.Equal(0, Assert.Single(people[1].Memory).Portions);
        world.Advance();
        Assert.Null(people[1].Base);
    }
}
