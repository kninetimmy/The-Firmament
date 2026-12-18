using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SurvivalTests
{
    [Fact]
    public void DrinkingTakesAnHourBesideWaterAndReducesThirst()
    {
        foreach (var (before, after) in FirstWeek())
        {
            foreach (var person in after.People)
            {
                var previous = before.People[person.Id];
                bool drank = after.Events.Any(e => e.Tick == after.Tick && e.PersonId == person.Id && e.Kind == "Drank");
                Assert.Equal(drank, person.Thirst < previous.Thirst);
                if (!drank) continue;

                Assert.Equal(previous.At, person.At);
                var (x, y) = person.At;
                var terrain = after.Terrain;
                Assert.True(terrain[y][x - 1] == '~' || terrain[y][x + 1] == '~' ||
                    terrain[y - 1][x] == '~' || terrain[y + 1][x] == '~');
            }
        }
    }

    [Fact]
    public void FatigueFallsOnlyAtHomeAndRestFinishesWithRecovery()
    {
        foreach (var (before, after) in FirstWeek())
        {
            foreach (var person in after.People)
            {
                var previous = before.People[person.Id];
                if (after.Events.Any(e => e.Tick == after.Tick && e.PersonId == person.Id && e.Kind == "Rested"))
                    Assert.True(person.Fatigue < previous.Fatigue);

                if (person.Fatigue >= previous.Fatigue) continue;
                Assert.Equal(person.Home, previous.At);
                Assert.Equal(person.Home, person.At);
            }
        }
    }

    [Fact]
    public void RedcurrantsRegrowWithoutUpdatingAnasDistantMemory()
    {
        var world = new World(rules: RuleSet.FirstWeek);
        for (int hour = 1; hour <= 24; hour++)
        {
            world.Advance();
            var state = world.Observe();
            var bank = state.Patches[0];
            if (hour >= 4) Assert.Equal(hour == 24 ? 1 : 0, bank.Portions);
            if (hour < 9) continue;

            var ana = state.People[0];
            Assert.Equal(new Sighting(bank.Id, 0, 9), ana.Memory[0]);
            if (hour == 24) Assert.True(ana.At.Distance(bank.Site) > 1);
        }
    }

    [Fact]
    public void CoraChecksTheSameOldLeadWhetherOrNotFruitHasRegrown()
    {
        var orchard = new World(rules: RuleSet.FirstWeek);
        var barren = new World(regrowth: false, rules: RuleSet.FirstWeek);
        for (int hour = 1; hour <= 46; hour++)
        {
            orchard.Advance();
            barren.Advance();
        }

        var ripe = orchard.Observe();
        var empty = barren.Observe();
        Assert.Equal(1, ripe.Patches[0].Portions);
        Assert.Equal(0, empty.Patches[0].Portions);
        var cora = ripe.People[2];
        Assert.Equal(0, cora.Memory[0].Portions);
        Assert.Equal(0, cora.Goal.PatchId);
        Assert.Equal(1, cora.At.Distance(ripe.Patches[0].Site));
        Assert.Equal(cora.At, empty.People[2].At);
        Assert.Equal(cora.Goal, empty.People[2].Goal);

        orchard.Advance();
        barren.Advance();
        Assert.Equal("Ate", orchard.Observe().People[2].Goal.Action);
        var missed = barren.Observe();
        Assert.Contains(missed.Events, e => e.PersonId == 2 && e.Tick == missed.Tick && e.Kind == "Empty");
        Assert.Equal(1, missed.People[2].Goal.PatchId);
    }

    [Fact]
    public void AllFourFoundersMeetTheirNeedsThroughoutTheFirstWeek()
    {
        var week = FirstWeek().Select(pair => pair.After).ToArray();
        foreach (var state in week)
        {
            Assert.Equal(4, state.People.Length);
            foreach (var person in state.People)
            {
                Assert.InRange(person.Hunger, 0, 99);
                Assert.InRange(person.Thirst, 0, 99);
                Assert.InRange(person.Fatigue, 0, 99);
            }
        }

        var last = week[^1];
        foreach (var person in last.People)
        {
            var actions = last.Events.Where(e => e.PersonId == person.Id).Select(e => e.Kind);
            Assert.Contains("Ate", actions);
            Assert.Contains("Drank", actions);
            Assert.Contains("Rested", actions);
        }
    }

    private static IEnumerable<(Snapshot Before, Snapshot After)> FirstWeek()
    {
        var world = new World(rules: RuleSet.FirstWeek);
        var before = world.Observe();
        for (int i = 0; i < 168; i++)
        {
            world.Advance();
            var after = world.Observe();
            yield return (before, after);
            before = after;
        }
    }
}
