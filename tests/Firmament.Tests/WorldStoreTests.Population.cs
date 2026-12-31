using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void PopulationLimitIsFixedAtCreationAndMustFitTheFounders()
    {
        var options = Launch.Parse(["--population-limit", "245", "--seed", "2339"]);
        Assert.Equal(RuleSet.LimitedPopulation, options.Rules);
        Assert.Equal(245, options.PopulationLimit);
        Assert.Throws<InvalidDataException>(() => Launch.Parse(["--seed", "2339", "--population-limit", "244"]));
        Assert.Throws<InvalidDataException>(() => Launch.Parse(["--population-limit", "15001"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--population-limit", "lots"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--population-limit", "500", "--population-limit", "600"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--population-limit", "500", "--shore-caulking"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--population-limit", "500"]));
    }

    [Fact]
    public void TwoBirthsCompeteForOnePlaceAndTheSameChildIsBornAfterReopening()
    {
        var options = Launch.Parse(["--rules", "frontier-133", "--seed", "2339", "--population-limit", "251"]);
        var world = new World(options.Seed!.Value, options.Regrowth, options.Rules, options.PopulationLimit);
        var earlier = new World(2339, rules: RuleSet.ShoreCaulking);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, compressed: true);
            for (int hour = 1; hour <= 58; hour++)
            {
                world.Advance();
                earlier.Advance();
                store.Save(world);
            }
        }
        Assert.Equal(250, world.Observe().People.Length);
        Assert.Equal(earlier.ReadJournal().Events, world.ReadJournal().Events);
        using var opened = new WorldStore(FileName, create: false);
        var (resumed, _) = opened.Load();
        for (int hour = 59; hour <= 61; hour++)
        {
            world.Advance();
            earlier.Advance();
            resumed.Advance();
        }
        var state = resumed.Observe();
        Assert.Equal(251, state.PopulationLimit);
        Assert.Equal(251, state.People.Length);
        Assert.Equal(world.ReadJournal().Events, state.Events);
        var both = earlier.Observe().People.Where(p => p.BornAt == 59).ToArray();
        Assert.Equal(2, both.Length);
        Assert.Equal(both[0].ParentId, Assert.Single(state.People, p => p.BornAt == 59).ParentId);
        Assert.Equal(251, World.Revisit(state, 59, TestContext.Current.CancellationToken).People.Length);
        Assert.Equal(251, World.Restore(state).Observe().PopulationLimit);
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { PopulationLimit = null }));
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { PopulationLimit = 15_001 }));

        // Two deaths at H175 free two places. The old residents still have records.
        for (int hour = 62; hour <= 175; hour++) resumed.Advance();
        var later = resumed.Observe();
        Assert.Equal(253, later.People.Length);
        Assert.Equal(251, later.People.Count(p => !p.Dead));
        Assert.Equal(2, later.People.Count(p => p.BornAt == 175));
    }
}
