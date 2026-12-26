using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class CoastalRecoveryTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-coast-");

    public void Dispose() => directory.Delete(recursive: true);

    [Fact]
    public void ReopeningTheCoastPreservesTheFoundersAndTheirNextDay()
    {
        var control = new World(1432, regrowth: true, rules: RuleSet.CoastalFounders);
        var founding = control.Observe();
        var path = Path.Combine(directory.FullName, "coast.sqlite3");
        using (var store = new WorldStore(path, create: true))
        {
            store.Initialize(founding, ClockMode.Running);
            for (int i = 0; i < 24; i++)
            {
                control.Advance();
                store.Save(control.Observe());
            }
        }

        using var reopened = new WorldStore(path, create: false);
        var (resumed, _) = reopened.Load();
        var firstDay = control.Observe();
        Assert.Contains(firstDay.People, p => p.Memory.Length > 0 && p.Trail is { Length: > 0 });
        Assert.Equal(JsonSerializer.Serialize(firstDay), JsonSerializer.Serialize(resumed.Observe()));
        for (int i = 0; i < 24; i++)
        {
            control.Advance();
            resumed.Advance();
        }

        var published = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(published));
        var start = World.Revisit(published, 0, TestContext.Current.CancellationToken);
        Assert.Equal(founding.CoastalFounders, start.People.Length);
        Assert.Equal(founding.Events, start.Events);
        foreach (var founder in founding.People)
        {
            var person = start.People[founder.Id];
            Assert.Equal((founder.Id, founder.Name, founder.Home, founder.BornAt),
                (person.Id, person.Name, person.Home, person.BornAt));
            Assert.Equal(founder.Memory, person.Memory);
            Assert.Equal(founder.Trail, person.Trail);
        }
    }

    // Keep the first drink on frontier-81. Wren still drinks at the bank
    // under newer rules even when somebody at a well drinks first.
    [Theory]
    [InlineData(RuleSet.GrowerFirst, null)]
    [InlineData(null, 82)]
    public void NewestRulesStillSpendAnHourDrinkingFreshWater(RuleSet? rules, int? resident)
    {
        var world = new World(1432, regrowth: true, rules: rules ?? Enum.GetValues<RuleSet>().Max());
        for (int i = 0; i < 48; i++) world.Advance();
        var state = world.Observe();
        var drink = state.Events.FirstOrDefault(e => e.Code == Act.Drank && (resident == null || e.PersonId == resident));
        Assert.NotNull(drink);

        var token = TestContext.Current.CancellationToken;
        var before = World.Revisit(state, drink.Tick - 1, token).People[drink.PersonId];
        var after = World.Revisit(state, drink.Tick, token).People[drink.PersonId];
        var land = new Frontier(state.Seed, planet: true, waterways: true);
        Assert.Contains(land.Neighbors(before.At), cell => Frontier.Fresh(land.Terrain(cell)));
        Assert.Equal(before.At, after.At);
        Assert.Equal(before.Hunger + 1, after.Hunger);
        Assert.True(before.Thirst > 0);
        Assert.Equal(0, after.Thirst);
    }
}
