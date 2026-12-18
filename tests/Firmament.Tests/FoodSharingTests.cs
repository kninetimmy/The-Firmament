using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodSharingTests
{
    private static World Run(int hour)
    {
        var world = new World(1430, rules: RuleSet.FoodSharing);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void AThirdOfTheLastPearCostsBelaFoodAndBothPeopleAnHour()
    {
        var world = Run(350);
        var saved = world.Observe();
        var bela = saved.People.Single(p => p.Name == "Bela");
        var zev = saved.People.Single(p => p.Name == "Zev");
        var grove = Assert.IsType<int>(bela.Goal.PatchId);
        Assert.Equal(0, saved.Patches[grove].Portions);
        Assert.Equal(zev.Id, bela.Goal.MealPartnerId);
        Assert.Equal(bela.Id, zev.Goal.MealPartnerId);
        Assert.Equal(4, bela.Hunger);
        Assert.Equal(42, zev.Hunger);

        var reopened = World.Restore(saved);
        reopened.Advance();
        world.Advance();
        var meal = reopened.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(meal));
        var giver = meal.People[bela.Id];
        var recipient = meal.People[zev.Id];
        Assert.Equal("Shared food", giver.Goal.Action);
        Assert.Equal("Received a share", recipient.Goal.Action);
        Assert.Equal(bela.At, giver.At);
        Assert.Equal(zev.At, recipient.At);
        Assert.Equal(5, giver.Hunger);
        Assert.Equal(23, recipient.Hunger);
        Assert.Equal(0, meal.Patches[grove].Portions);
        Assert.Equal(saved.Events, World.Revisit(meal, 350, TestContext.Current.CancellationToken).Events);

        var missing = meal.Events.Where(e => e.Kind != "Shared food");
        Assert.Throws<InvalidDataException>(() => World.Restore(meal with { Events = [.. missing] }));
        var wrong = saved.Events.Select(e => e.Kind == "Offered a share" ? e with { MealPartnerId = 0 } : e);
        Assert.Throws<InvalidDataException>(() => World.Restore(saved with { Events = [.. wrong] }));
    }

    [Theory]
    [InlineData(6, 43)] // Opposite sides of the same tree.
    [InlineData(8, 79)] // Two thirds would leave Bela hungry.
    public void BelaCanWinTheSamePearWithoutBeingAbleToShare(int y, int hunger)
    {
        var before = Run(349).Observe();
        var bela = before.People.Single(p => p.Name == "Bela");
        var zev = before.People.Single(p => p.Name == "Zev");
        before.People[bela.Id] = bela with { At = new(bela.At.X, y), Hunger = hunger };
        var world = World.Restore(before);
        world.Advance();
        var contest = world.Observe();
        Assert.Equal("Ate", contest.People[bela.Id].Goal.Action);
        Assert.Equal("Missed out", contest.People[zev.Id].Goal.Action);
        Assert.Null(contest.People[zev.Id].Goal.MealPartnerId);
        world.Advance();
        Assert.Equal(43, world.Observe().People[zev.Id].Hunger);
    }

    [Fact]
    public void ADependentGetsFirstClaimAndOneThirdCannotFeedTwoAdults()
    {
        var world = Run(494);
        var contest = world.Observe();
        var zev = contest.People.Single(p => p.Name == "Zev");
        var sela = contest.People.Single(p => p.Name == "Sela");
        Assert.Equal(zev.At, sela.At);
        Assert.Equal("Saved a share", zev.Goal.Action);
        Assert.Equal("Missed out", sela.Goal.Action);
        world.Advance();
        var iris = world.Observe().People.Single(p => p.Name == "Iris");
        Assert.Equal("Received food", iris.Goal.Action);
        Assert.Contains(zev.Name, iris.Goal.Reason);

        for (int i = 495; i < 504; i++) world.Advance();
        var later = world.Observe();
        var una = later.People.Single(p => p.Name == "Una");
        var quin = later.People.Single(p => p.Name == "Quin");
        var mara = later.People.Single(p => p.Name == "Mara");
        Assert.Contains(later.Events, e => e.Tick == 503 && e.PersonId == mara.Id && e.Kind == "Missed out");
        var received = Assert.Single(later.Events, e => e.Tick == 504 && e.Kind == "Received a share");
        Assert.Equal(quin.Id, received.PersonId);
        Assert.Equal(una.Id, received.MealPartnerId);
        Assert.Equal(later.Events, World.Restore(later).Observe().Events);
    }
}
