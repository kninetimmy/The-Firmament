using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class ShelterTests
{
    private static World Run(int seed, int hours)
    {
        var world = new World(seed, rules: RuleSet.Shelters);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    [Fact]
    public void AChildCopiesTheSpanButSuppliesTheMissingSupport()
    {
        var world = Run(1429, 34);
        var before = world.Observe();
        var zev = before.People.Single(p => p.Name == "Zev");
        var yara = before.People[zev.ParentId!.Value];
        Assert.Equal("Yara", yara.Name);
        Assert.Null(zev.Lesson);
        Assert.Equal(1, zev.At.Distance(yara.Home));
        Assert.False(before.Shelters![yara.Id].Covered);

        // One step farther away: arriving within sight of the finished roof
        // is too late. Kinship and proximity alone cannot teach the method.
        before.People[zev.Id] = zev with { At = new Cell(18, 9) };
        var late = World.Restore(before);
        late.Advance();
        var arrived = late.Observe().People[zev.Id];
        Assert.Equal(1, arrived.At.Distance(yara.Home));
        Assert.Null(arrived.Lesson);

        world.Advance();
        var seen = world.Observe();
        Assert.Equal(new ShelterLesson(35, yara.Id), seen.People[zev.Id].Lesson);
        Assert.True(seen.Shelters![yara.Id].Covered);
        Assert.Empty(seen.Shelters[zev.Id].Parts);

        // Repeat with just the observation removed, preserving the entire walk.
        seen.People[zev.Id] = seen.People[zev.Id] with { Lesson = null };
        var missed = World.Restore(seen with
        {
            Events = seen.Events.Where(e => e.PersonId != zev.Id || e.Kind != "Learned shelter").ToArray()
        });
        for (int i = 36; i <= 60; i++)
        {
            world.Advance();
            missed.Advance();
        }

        var after = world.Observe();
        var teacher = after.Shelters![yara.Id];
        var pupil = after.Shelters[zev.Id];
        Assert.NotEqual(teacher.Site, pupil.Site);
        Assert.Equal([PartKind.Beam, PartKind.Roof], teacher.Parts.Select(p => p.Kind));
        Assert.Equal([Corner.NE], pupil.Forks);
        Assert.Equal([PartKind.Post, PartKind.Beam, PartKind.Roof], pupil.Parts.Select(p => p.Kind));
        Assert.All(pupil.Parts, p => Assert.Equal(zev.Id, p.BuilderId));
        Assert.True(pupil.Covered);
        Assert.False((pupil with { Parts = pupil.Parts[1..] }).Covered);
        Assert.False((pupil with { Parts = [.. pupil.Parts[..2], pupil.Parts[2] with { From = Corner.SE }] }).Covered);
        Assert.Empty(missed.Observe().Shelters![zev.Id].Parts);
        var replay = World.Revisit(after, 60, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(replay));
    }

    [Fact]
    public void ExhaustingLocalWoodLeavesAnOpenFrameAndOrdinaryRest()
    {
        var world = Run(1407, 39);
        var before = world.Observe();
        var oren = before.People.Single(p => p.Name == "Oren");
        var bed = before.Shelters![oren.Id];
        Assert.Equal(0, bed.Branches);
        Assert.False(bed.Gathered);
        Assert.Equal([PartKind.Post, PartKind.Post], bed.Parts.Select(p => p.Kind));
        Assert.False(bed.Covered);
        Assert.Contains("No wood", oren.Goal.Reason);
        world.Advance();
        Assert.Equal(8, oren.Fatigue - world.Observe().People[oren.Id].Fatigue);
    }

    [Fact]
    public void AStagedBoughAndLearnedMethodSurviveSleepAndReopening()
    {
        var world = new World(1414, rules: RuleSet.Shelters);
        var directory = Directory.CreateTempSubdirectory("firmament-roof-");
        var path = Path.Combine(directory.FullName, "roof.sqlite3");
        try
        {
            using (var store = new WorldStore(path, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running);
                for (int i = 1; i <= 40; i++)
                {
                    world.Advance();
                    store.Save(world.Observe());
                }
            }

            using var reopened = new WorldStore(path, create: false);
            var (resumed, _) = reopened.Load();
            var frame = resumed.Observe();
            int dina = frame.People.Single(p => p.Name == "Dina").Id;
            Assert.True(frame.Shelters![dina].Gathered);
            Assert.False(frame.Shelters[dina].Covered);
            Assert.NotNull(frame.People[dina].Lesson?.TeacherId);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(frame));

            for (int i = 41; i <= 77; i++)
            {
                world.Advance();
                resumed.Advance();
            }
            var built = resumed.Observe();
            Assert.True(built.Shelters![dina].Covered);
            Assert.False(built.Shelters[dina].Gathered);
            Assert.Equal(0, built.Shelters[dina].Branches);
            Assert.Equal(4, built.Shelters[dina].Parts.Length);
            resumed.Advance();
            world.Advance();
            Assert.Equal(12, built.People[dina].Fatigue - resumed.Observe().People[dina].Fatigue);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(resumed.Observe()));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ACheckpointCannotInventMaterialsSupportsOrLessons()
    {
        var world = Run(1429, 60);
        var state = world.Observe();
        int id = state.People.Single(p => p.Name == "Zev").Id;
        var bed = state.Shelters![id];
        state.Shelters[id] = bed with { Branches = bed.Branches + 1 };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        state.Shelters[id] = bed;
        bed.Parts[0] = bed.Parts[0] with { From = Corner.SE };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        state = world.Observe();
        state.People[id] = state.People[id] with { Lesson = new(35, id) };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        Assert.Throws<InvalidDataException>(() => World.Restore(world.Observe() with { Rules = RuleSet.Seasonal.Label() }));
        Assert.True(World.Restore(world.Observe()).Observe().Shelters![id].Covered);
    }
}
