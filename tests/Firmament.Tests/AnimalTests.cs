using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class AnimalTests
{
    private static Snapshot Run(int seed, int hours, RuleSet rules = RuleSet.Husbandry)
    {
        var world = new World(seed, rules: rules);
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    private static Snapshot At(Snapshot journal, int hour) =>
        World.Revisit(journal, hour, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(Act.Hunted)]
    [InlineData(Act.MissedHunt)]
    public void AGoatHuntTakesTwoHoursEvenWhenItFails(Act outcome)
    {
        var state = Run(1407, 63);
        var entry = state.Events.First(e => e.Code == outcome);
        var stalking = Assert.Single(state.Events, e =>
            e.Tick == entry.Tick - 1 && e.PersonId == entry.PersonId && e.Code == Act.Stalk);
        var before = At(state, stalking.Tick - 1).People[entry.PersonId];
        var during = At(state, stalking.Tick).People[entry.PersonId];
        var after = At(state, entry.Tick).People[entry.PersonId];

        Assert.Equal(before.At, during.At);
        Assert.Equal(during.At, after.At);
        Assert.True(during.Fatigue > before.Fatigue + 1);
        Assert.True(after.Fatigue > during.Fatigue + 1);
        if (outcome == Act.Hunted) Assert.True(after.Hunger < during.Hunger);
        else Assert.Equal(during.Hunger + 1, after.Hunger);

        Assert.DoesNotContain(Run(state.Seed, entry.Tick, RuleSet.Farming).Events,
            e => e.Code is Act.Stalk or Act.Hunted or Act.MissedHunt or Act.TamedHorse);
    }

    [Fact]
    public void TwoHuntersAtTheSameSiteTakeOnlyOneGoat()
    {
        var state = Run(1407, 63);
        Cell site = new(9, 10);
        var stalking = At(state, 62);
        var hunters = stalking.People.Where(p => p.At == site && p.Goal.Code == Act.Stalk).ToArray();
        Assert.Equal(2, hunters.Length);
        var outcomes = state.Events.Where(e => e.Tick == 63 && hunters.Any(p => p.Id == e.PersonId)).ToArray();
        Assert.Single(outcomes, e => e.Code == Act.Hunted);
        Assert.Single(outcomes, e => e.Code == Act.MissedHunt);
        Assert.Single(state.Ecology!.Taken, take => take.Site == site && !take.Horse);
    }

    [Fact]
    public void CampGoatsUseWorkProvideMilkBreedAndAreLostWithoutCare()
    {
        var state = Run(1430, 1028);
        Cell site = new(35, 8);
        var caught = state.Events.First(e => e.Code == Act.CaughtGoat && e.CampSite == site);
        var feed = state.Events.First(e => e.Code == Act.FedHerd && e.CampSite == site);
        var milk = state.Events.First(e => e.Code == Act.HerdMeal && e.CampSite == site);
        var birth = state.Events.First(e => e.Code == Act.KidBorn && e.CampSite == site);
        Assert.True(caught.Tick < feed.Tick && feed.Tick < milk.Tick && milk.Tick < birth.Tick);
        Assert.NotNull(caught.PatchId);
        Assert.Equal(caught.PatchId, milk.PatchId);
        Assert.Equal(1, At(state, caught.Tick).Camps!.Single(c => c.Site == site).Herd!.Count);
        Assert.Equal(feed.Tick, At(state, feed.Tick).Camps!.Single(c => c.Site == site).Herd!.FedAt);
        var beforeMilk = At(state, milk.Tick - 1).People[milk.PersonId];
        var afterMilk = At(state, milk.Tick).People[milk.PersonId];
        Assert.True(afterMilk.Hunger < beforeMilk.Hunger);
        Assert.Equal(3, At(state, birth.Tick).Camps!.Single(c => c.Site == site).Herd!.Count);

        var last = At(state, state.Tick - 1).Camps!.Single(c => c.Site == site).Herd;
        Assert.NotNull(last);
        Assert.Equal(state.Tick - 48, last.FedAt);
        Assert.Contains(state.Events, e => e.Tick == state.Tick && e.Code == Act.LostHerd && e.CampSite == site);
        Assert.Null(state.Camps!.Single(c => c.Site == site).Herd);
    }

    [Fact]
    public void ConsecutiveGoatCatchesEachLeaveARecord()
    {
        var state = Run(1428, 5712, RuleSet.HarvestFirst);
        var site = new Cell(7, -3);
        var cora = state.People.Single(p => p.Name == "Cora");
        Assert.Equal(2, state.Camps!.Single(c => c.Site == site).Herd!.Count);
        var catches = state.Events.Where(e => e.Code == Act.CaughtGoat && e.CampSite == site &&
            e.PersonId == cora.Id && e.Tick >= 5711).ToArray();
        Assert.Equal([5711, 5712], catches.Select(e => e.Tick));
        Assert.Equal(5712, cora.Goal.Since);
        Assert.Equal(catches[1].Detail, cora.Goal.Reason);
    }

    [Fact]
    public void AThirdOfTheHuntFeedsFenOnTheFollowingHour()
    {
        var state = Run(1407, 666, RuleSet.Weather);
        var fen = state.People.Single(p => p.Name == "Fen");
        var hunt = Assert.Single(state.Events, e => e.Tick == 665 && e.PersonId == fen.ParentId && e.Code == Act.Hunted);
        Assert.Contains("third for Fen", hunt.Detail);
        Assert.Equal(Act.Feed, state.People[hunt.PersonId].Goal.Code);
        Assert.Equal(Act.Fed, fen.Goal.Code);
        Assert.Equal(2, fen.Hunger);
    }

    [Fact]
    public void RidingFollowsPracticeAndOnlyAddsAKnownStepTowardFood()
    {
        var state = Run(1407, 63);
        var entry = state.Events.First(e => e.Code == Act.Rode);
        var before = At(state, entry.Tick - 1).People[entry.PersonId];
        var rider = At(state, entry.Tick).People[entry.PersonId];
        var mount = Assert.IsType<HorseMount>(rider.Mount);
        Assert.True(mount.TamedAt < mount.PracticedAt && mount.PracticedAt < mount.LearnedAt &&
            mount.LearnedAt < entry.Tick);
        Assert.Contains(state.Events, e => e.PersonId == rider.Id && e.Tick == mount.PracticedAt && e.Code == Act.RidingPractice);
        Assert.Contains(state.Events, e => e.PersonId == rider.Id && e.Tick == mount.LearnedAt && e.Code == Act.LearnedRiding);

        int patchId = Assert.IsType<int>(entry.PatchId);
        Assert.Contains(before.Memory, m => m.PatchId == patchId);
        Assert.Equal((IEnumerable<Cell>?)before.Trail ?? [], rider.Trail ?? []);
        Assert.Equal(2, before.At.Distance(rider.At, state.Wraps));
        Assert.False(Frontier.Water(new Frontier(state.Seed, state.Wraps).Terrain(rider.At)));
    }
}
