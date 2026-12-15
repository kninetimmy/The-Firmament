using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoundingGroupTests
{
    [Fact]
    public void EquallyHungryNeighborsDisagreeAboutAnExtraStepForMoreFruit()
    {
        var world = new World();
        var start = world.Observe();
        var cora = start.People.Single(p => p.Name == "Cora");
        var finn = start.People.Single(p => p.Name == "Finn");
        Assert.Equal(cora.Hunger, finn.Hunger);
        Assert.Equal(cora.Thirst, finn.Thirst);
        Assert.Equal(cora.Memory, finn.Memory);
        var bank = start.Patches.Single(p => p.Name == "Redcurrant bank");
        var hill = start.Patches.Single(p => p.Name == "Hill pears");
        foreach (var person in new[] { cora, finn })
        {
            Assert.Equal(3, person.At.Distance(bank.Site) - 1);
            Assert.Equal(4, person.At.Distance(hill.Site) - 1);
        }

        world.Advance();
        var trip = world.Observe();
        Assert.Equal(bank.Id, trip.People[finn.Id].Goal.PatchId);
        Assert.Equal(hill.Id, trip.People[cora.Id].Goal.PatchId);
        Assert.Contains(bank.Name, trip.People[cora.Id].Goal.Reason);

        for (int hour = 2; hour <= 5; hour++) world.Advance();
        var meals = world.Observe().Events.Where(e => e.Kind == "Ate");
        Assert.Contains(meals, e => e.Tick == 4 && e.PersonId == finn.Id && e.PatchId == bank.Id);
        Assert.Contains(meals, e => e.Tick == 5 && e.PersonId == cora.Id && e.PatchId == hill.Id);
    }

    [Fact]
    public void ALongerTripDependsOnRememberedStockEvenWhenTheOrchardIsAlmostEmpty()
    {
        var renewing = new World();
        var finite = new World(regrowth: false);
        for (int hour = 1; hour <= 27; hour++)
        {
            renewing.Advance();
            finite.Advance();
        }

        var full = renewing.Observe();
        var low = finite.Observe();
        var orchard = low.Patches.Single(p => p.Name == "Low orchard");
        Assert.Equal(1, orchard.Portions);
        Assert.Equal(6, full.Patches[orchard.Id].Portions);
        var jori = low.People.Single(p => p.Name == "Jori");
        Assert.Contains(new Sighting(orchard.Id, 6, 0), jori.Memory);
        Assert.Equal(orchard.Id, jori.Goal.PatchId);
        Assert.Equal(full.People[jori.Id].Goal, jori.Goal);
        Assert.Equal(full.People[jori.Id].At, jori.At);
    }

    [Theory]
    [InlineData(1407)]
    [InlineData(1408)]
    [InlineData(1409)]
    public void AllThirtyMeetTheirNeedsForEightHundredHours(int seed)
    {
        var world = new World(seed);
        var start = world.Observe();
        Assert.Equal(30, start.People.Length);
        Assert.Distinct(start.People.Select(p => p.Name));
        Assert.Distinct(start.People.Select(p => p.Home));
        foreach (var p in start.People) Assert.Equal('.', start.Terrain[p.Home.Y][p.Home.X]);

        for (int hour = 1; hour <= 800; hour++)
        {
            world.Advance();
            foreach (var p in world.Observe().People)
            {
                Assert.InRange(p.Hunger, 0, 99);
                Assert.InRange(p.Thirst, 0, 99);
                Assert.InRange(p.Fatigue, 0, 99);
            }
        }

        var end = world.Observe();
        foreach (var p in end.People)
        {
            var actions = end.Events.Where(e => e.PersonId == p.Id).Select(e => e.Kind);
            Assert.Contains("Ate", actions);
            Assert.Contains("Drank", actions);
            Assert.Contains("Rested", actions);
        }
    }

    [Fact]
    public void WithoutRegrowthEveryPortionIsEatenOnceAndTheGroupRunsOutOfFood()
    {
        var world = new World(regrowth: false);
        var start = world.Observe();
        for (int hour = 1; hour <= 168; hour++) world.Advance();
        var end = world.Observe();
        foreach (var patch in start.Patches)
        {
            Assert.Equal(0, end.Patches[patch.Id].Portions);
            Assert.Equal(patch.Portions, end.Events.Count(e => e.PatchId == patch.Id && e.Kind == "Ate"));
        }
        Assert.All(end.People, p => Assert.Equal(100, p.Hunger));
        Assert.All(end.People, p => Assert.Equal("Out of leads", p.Goal.Action));
    }
}
