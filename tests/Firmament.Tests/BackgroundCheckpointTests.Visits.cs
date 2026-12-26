using System.Globalization;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void ChangingFruitNamesDoesNotChangeTheStartingState()
    {
        var world = new World(2326, rules: Newest);
        var start = world.Observe();
        using (var archive = NewArchive())
        using (var store = new WorldStore(Save, create: true) { Archive = archive, Keyframes = new(Folder) })
        {
            start.Patches[0] = start.Patches[0] with { Name = "Pears on the bank" };
            store.Initialize(start, ClockMode.Paused, legacy: false, keyed: true);
        }
        var header = JsonElement.Parse((byte[])Edit("SELECT state FROM weekly_state")!);
        Assert.False(header.GetProperty("Patches")[0].TryGetProperty("Name", out _));
        using var opened = Reopen(audit: true);
        DeepState.Same(world, opened.World);
        Assert.Equal(world.Observe().Patches[0].Name, opened.Clock.Published.Patches[0].Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OldSwedishStartingStatesAndAgeArchivesStillVerify(bool newAge)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            var world = newAge ? new World(1401, regrowth: false, RuleSet.Ages) : new World(2326, rules: Newest);
            // Original format 5 used the format 4 state writer at founding and at each new age.
            // Produce those bytes here, before any background receipt has been recorded.
            using (var store = new WorldStore(Save, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
                if (newAge)
                {
                    for (int i = 0; i < 425; i++)
                    {
                        world.Advance();
                        store.Save(world);
                    }
                    Assert.Null(world.BeginNewAge(1));
                    store.Save(world);
                }
            }
            Assert.Contains(world.Observe().Patches, p => p.Name.Contains('\u2212'));
            Edit("""
                PRAGMA user_version = 5;
                CREATE TABLE keyframes (hour INTEGER PRIMARY KEY, codec INTEGER NOT NULL, digest BLOB NOT NULL, seal BLOB NOT NULL) STRICT;
                """);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            using (var reopened = Reopen())
            {
                Assert.Null(reopened.Replayed);
                Assert.Equal(world.ReadJournal().Tick, reopened.Clock.Published.Tick);
                Assert.DoesNotContain(reopened.Clock.Published.Patches, p => p.Name.Contains('\u2212'));
            }
            // Damaging a state block must still fail even when the original label used a different minus sign.
            Edit(newAge
                ? "UPDATE state_parts SET state = X'00' WHERE hour = 425"
                : "UPDATE state_parts SET state = X'00' WHERE hour = -1");
            Assert.Throws<InvalidDataException>(() => Reopen(audit: true));
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
