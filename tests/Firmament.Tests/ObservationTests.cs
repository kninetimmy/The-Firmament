using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class ObservationTests
{
    [Fact]
    public void OnlyTheWitnessChangesCourseAndTheLeadSurvivesAClosedHost()
    {
        var world = new World(1407, regrowth: false, rules: RuleSet.Camps);
        var directory = Directory.CreateTempSubdirectory("firmament-watch-");
        var path = Path.Combine(directory.FullName, "witness.sqlite3");
        try
        {
            using (var store = new WorldStore(path, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running);
                for (int i = 0; i < 52; i++)
                {
                    world.Advance();
                    store.Save(world.Observe());
                }
            }

            using var reopened = new WorldStore(path, create: false);
            var (resumed, _) = reopened.Load();
            var seen = resumed.Observe();
            var dina = seen.People.Single(p => p.Name == "Dina");
            var yara = seen.People.Single(p => p.Name == "Yara");
            Assert.Equal(new Lead(yara.Id, 52, dina.At, yara.At), dina.Lead);
            Assert.Null(seen.People.Single(p => p.Name == "Wren").Lead);
            Assert.Null(dina.Trail);
            Assert.All(dina.Memory, sight => Assert.True(sight.Tick < 52));
            Assert.Equal("Seeking water", dina.Goal.Action);

            // Repeat the same hour without the observation, holding all other evidence fixed.
            seen.People[dina.Id] = dina with { Lead = null };
            var control = World.Restore(seen with
            {
                Events = seen.Events.Where(e => !(e.PersonId == dina.Id && e.Kind == "Watched")).ToArray()
            });
            for (int i = 53; i <= 81; i++)
            {
                world.Advance();
                resumed.Advance();
                control.Advance();
                if (i != 72) continue;
                var witness = resumed.Observe().People[dina.Id];
                var unwitnessed = control.Observe().People[dina.Id];
                Assert.Equal("Following a lead", witness.Goal.Action);
                Assert.Contains("Yara", witness.Goal.Reason);
                Assert.Equal(new Cell(22, 12), witness.At);
                Assert.Equal("Scouting", unwitnessed.Goal.Action);
                Assert.Equal(new Cell(23, 11), unwitnessed.At);
            }
            var after = resumed.Observe();
            Assert.Equal("Seeking water", after.People[dina.Id].Goal.Action);
            Assert.Null(after.People[dina.Id].Lead);
            Assert.DoesNotContain(after.Events, e => e.PersonId == dina.Id && e.Tick >= 52 && e.Kind == "Ate");
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(after));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ATwoStepRideCannotTeachASingleScoutingStep()
    {
        var world = new World(1440, rules: RuleSet.HarvestFirst);
        for (int i = 0; i < 569; i++) world.Advance();
        var seen = world.Observe();
        var ari = seen.People.Single(p => p.Name == "Ari");
        var cai = seen.People.Single(p => p.Name == "Cai");
        Assert.Contains(seen.Events, e => e.Tick == 569 && e.PersonId == ari.Id && e.Code == Act.Rode);
        Assert.Null(cai.Lead);
        Assert.DoesNotContain(seen.Events, e => e.Tick == 569 && e.PersonId == cai.Id && e.Code == Act.Watched);
    }

    [Fact]
    public void ALeadNeedsItsOwnWitnessAndCannotBeImportedIntoOlderRules()
    {
        var world = new World(1407, regrowth: false, rules: RuleSet.Camps);
        for (int i = 0; i < 52; i++) world.Advance();
        var state = world.Observe();
        var dina = state.People.Single(p => p.Name == "Dina");
        var wren = state.People.Single(p => p.Name == "Wren");
        state.People[wren.Id] = wren with { Lead = dina.Lead };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        Assert.Throws<InvalidDataException>(() => World.Restore(world.Observe() with { Rules = RuleSet.FirstExpedition.Label() }));
    }
}
