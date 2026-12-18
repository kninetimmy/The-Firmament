using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SeasonTests
{
    [Fact]
    public void OnlyTheRenewingFrontierFeedsTheGroupThroughWinter()
    {
        var renewing = new World(1407, rules: RuleSet.Seasonal);
        var finite = new World(1407, regrowth: false, rules: RuleSet.Seasonal);
        for (int hour = 1; hour <= 672; hour++)
        {
            renewing.Advance();
            finite.Advance();
        }

        var spring = renewing.Observe();
        Assert.Equal("Spring", spring.Season);
        Assert.Equal(30, spring.People.Length);
        var mobile = spring.People.Where(p => p.Hunger < 100).ToArray();
        Assert.Equal(26, mobile.Length);
        foreach (var person in mobile)
        {
            var winter = spring.Events.Where(e => e.PersonId == person.Id && e.Tick is >= 504 and < 672)
                .Select(e => e.Kind);
            Assert.Contains("Ate", winter);
            Assert.Contains("Drank", winter);
            Assert.Contains("Rested", winter);
        }

        var exhausted = finite.Observe();
        Assert.Equal(30, exhausted.People.Length);
        Assert.All(exhausted.People, p =>
        {
            Assert.Equal(100, p.Hunger);
            Assert.Equal("Out of leads", p.Goal.Action);
        });
        // Include the wild pears discovered after the five home patches ran out.
        Assert.Contains(exhausted.Patches, patch => !Frontier.InVale(patch.Site));
        Assert.All(exhausted.Patches, patch =>
        {
            Assert.Equal(0, patch.Portions);
            Assert.Equal(patch.Capacity, exhausted.Events.Count(e => e.Kind == "Ate" && e.PatchId == patch.Id));
        });
    }

    [Fact]
    public void DaraAndKiraReplanOnlyWhenTheySeeTheEmptyOrchard()
    {
        var world = new World(1407, rules: RuleSet.Seasonal);
        for (int hour = 1; hour <= 623; hour++) world.Advance();
        var before = world.Observe();
        var orchard = before.Patches.Single(p => p.Name == "Low orchard");
        Assert.Equal(1, orchard.Portions);

        world.Advance();
        var picked = world.Observe();
        Assert.Equal(0, picked.Patches[orchard.Id].Portions);
        var ana = picked.People.Single(p => p.Name == "Ana");
        Assert.Equal("Ate", ana.Goal.Action);
        Assert.Equal(orchard.Id, ana.Goal.PatchId);

        world.Advance();
        var arrival = world.Observe();
        var dara = arrival.People.Single(p => p.Name == "Dara");
        var kira = arrival.People.Single(p => p.Name == "Kira");
        Assert.Equal(dara.At, kira.At);
        Assert.Equal(1, dara.At.Distance(orchard.Site));
        Assert.Contains(new Sighting(orchard.Id, 4, 227), dara.Memory);
        Assert.Contains(new Sighting(orchard.Id, 1, 533), kira.Memory);

        world.Advance();
        var after = world.Observe();
        foreach (var traveler in new[] { dara, kira })
        {
            Assert.Equal(orchard.Id, traveler.Goal.PatchId);
            Assert.Equal(before.People[traveler.Id].Goal, traveler.Goal);
            var now = after.People[traveler.Id];
            Assert.Contains(new Sighting(orchard.Id, 0, after.Tick), now.Memory);
            Assert.Contains(after.Events, e => e.Tick == after.Tick && e.PersonId == traveler.Id &&
                e.Kind == "Empty" && e.PatchId == orchard.Id);
        }
        Assert.Equal("Seeking Pear grove", after.People[dara.Id].Goal.Action);
        Assert.Equal("Seeking Hill pears", after.People[kira.Id].Goal.Action);
        Assert.NotEqual(after.People[dara.Id].At, after.People[kira.Id].At);
    }

    [Fact]
    public void SummerThirstInterruptsPiasTripToTheOrchard()
    {
        var year = new World(1407, rules: RuleSet.Seasonal);
        var mild = new World(1407, rules: RuleSet.Camps);
        Person Pia(World world) => world.Observe().People.Single(p => p.Name == "Pia");
        for (int hour = 1; hour <= 171; hour++)
        {
            year.Advance();
            mild.Advance();
        }
        Assert.Equal(Pia(mild).At, Pia(year).At);
        Assert.Equal(Pia(mild).Goal, Pia(year).Goal);
        Assert.Equal("Seeking Low orchard", Pia(year).Goal.Action);

        year.Advance();
        mild.Advance();
        Assert.Equal("Seeking water", Pia(year).Goal.Action);
        Assert.Contains("Summer", Pia(year).Goal.Reason);
        Assert.Equal("Seeking Low orchard", Pia(mild).Goal.Action);
        Assert.Equal(Pia(mild).Thirst + 5, Pia(year).Thirst);
        Assert.NotEqual(Pia(mild).At, Pia(year).At);
    }

    [Fact]
    public void FinnLearnsThatWinterDelayedTheCurrantsOnlyWhenHeGetsThere()
    {
        var winter = new World(1407, rules: RuleSet.Seasonal);
        for (int i = 0; i < 503; i++) winter.Advance();
        // Compare identical autumn stocks, needs and memories, including the same summer.
        var mild = World.Restore(winter.Observe() with { Rules = RuleSet.Camps.Label() });
        for (int hour = 504; hour <= 522; hour++)
        {
            winter.Advance();
            mild.Advance();
        }
        var cold = winter.Observe();
        var warm = mild.Observe();
        var finn = cold.People.Single(p => p.Name == "Finn");
        Assert.Equal(0, cold.Patches[0].Portions);
        Assert.Equal(1, warm.Patches[0].Portions);
        Assert.Equal(warm.People[finn.Id].Memory, finn.Memory);
        Assert.Equal(warm.People[finn.Id].Goal, finn.Goal);
        Assert.Equal(1, finn.At.Distance(cold.Patches[0].Site));

        winter.Advance();
        mild.Advance();
        var found = winter.Observe();
        Assert.Contains(found.Events, e => e.Tick == 523 && e.PersonId == finn.Id && e.Kind == "Empty");
        Assert.Equal("Seeking Hill pears", found.People[finn.Id].Goal.Action);
        Assert.Equal("Ate", mild.Observe().People[finn.Id].Goal.Action);
    }

    [Fact]
    public void AYearWrapsOnTheSameHourAfterRestoreAndNeverRevivesFiniteFruit()
    {
        var world = new World(1407, regrowth: false, rules: RuleSet.Seasonal);
        Assert.Equal("Spring", world.Observe().Season);
        foreach (string next in new[] { "Summer", "Autumn", "Winter", "Spring" })
        {
            for (int i = 0; i < 167; i++) world.Advance();
            var last = world.Observe();
            var resumed = World.Restore(last);
            Assert.NotEqual(next, last.Season);
            resumed.Advance();
            world.Advance();
            var state = resumed.Observe();
            Assert.Equal(next, state.Season);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(state));
            Assert.All(state.Patches.Take(5), patch => Assert.Equal(0, patch.Portions));
        }
    }
}
