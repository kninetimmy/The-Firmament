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

    [Fact]
    public void CoverFollowsEditsToTheForksAndPartsOfAPublishedPlot()
    {
        var world = Run(1429, 35);
        var state = world.Observe();
        int id = state.People.Single(p => p.Name == "Yara").Id;
        var bed = state.Shelters![id];
        Assert.True(bed.Covered);

        var fork = bed.Forks[0];
        bed.Forks[0] = bed.Forks[1];
        Assert.False(bed.Covered);
        bed.Forks[0] = fork;
        Assert.True(bed.Covered);

        bed.Parts[1] = bed.Parts[0];
        Assert.False(bed.Covered);
        Assert.False(JsonSerializer.Deserialize<ShelterPlot>(JsonSerializer.Serialize(bed))!.Covered);
        Assert.True(world.Observe().Shelters![id].Covered);
    }

    // Independent reference for the allocation-free frame check.
    private static bool Roofed(ShelterPlot bed)
    {
        static Corner Next(Corner c) => (Corner)(((int)c + 1) % 4);
        bool Supports(Corner corner) => bed.Forks.Contains(corner) ||
            bed.Parts.Any(p => p.Kind == PartKind.Post && p.From == corner && p.To == corner);
        return bed.Parts.Any(roof => roof.Kind == PartKind.Roof && roof.To == Next(roof.From) &&
            Supports(roof.From) && Supports(roof.To) &&
            bed.Parts.Any(b => b.Kind == PartKind.Beam && b.From == roof.From && b.To == roof.To));
    }

    [Fact]
    public void CoverMatchesTheSupportsAndSpanThroughEveryChangeOfFrame()
    {
        var corners = Enum.GetValues<Corner>();
        Corner[][] supports = [.. Enumerable.Range(0, 16).Select(set => corners.Where(c => (set >> (int)c & 1) != 0).ToArray())];
        ShelterPart[][] spans = [[], .. from kind in new[] { PartKind.Beam, PartKind.Roof }
                                       from first in corners
                                       from second in corners
                                       select new[] { new ShelterPart(kind, first, second, 0, 3) }];
        var site = new Cell(700, 100);
        var bare = new ShelterPlot(site, [], 2, false, []);
        Assert.False(bare.Covered);
        int roofs = 0, frames = 0;
        foreach (var forks in supports)
            foreach (var posts in supports)
                foreach (var beam in spans)
                    foreach (var roof in spans)
                    {
                        ShelterPart[] parts = [.. posts.Select(c => new ShelterPart(PartKind.Post, c, c, 0, 1)), .. beam, .. roof];
                        var bed = new ShelterPlot(site, forks, 2, false, parts);
                        bool expected = Roofed(bed);
                        frames++;
                        if (expected) roofs++;
                        if (bed.Covered != expected || (bare with { Forks = forks, Parts = parts }).Covered != expected ||
                            (bare with { Parts = parts }).Covered != Roofed(bare with { Parts = parts }) ||
                            (bed with { Forks = [] }).Covered != Roofed(bed with { Forks = [] }) ||
                            (bed with { Parts = parts[..^Math.Min(1, parts.Length)] }).Covered !=
                                Roofed(bed with { Parts = parts[..^Math.Min(1, parts.Length)] }) ||
                            (bed with { Branches = 0, Gathered = true }).Covered != expected || bed.Copy().Covered != expected)
                            Assert.Fail($"{string.Join(", ", forks)}: {string.Join<ShelterPart>(", ", parts)}");
                    }
        Assert.InRange(roofs, 1, frames - 1);
    }

    [Fact]
    public void RoofChecksPreservePlotEqualityAndCheckpointFormat()
    {
        var bed = new ShelterPlot(new(1, 2), [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 4, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 4, 6)]);
        var bare = bed with { Parts = [] };
        Assert.Equal(bed, bare with { Parts = bed.Parts });
        Assert.Equal(bed.GetHashCode(), (bare with { Parts = bed.Parts }).GetHashCode());
        Assert.NotEqual(bed, bare);

        const string saved = """{"Site":{"X":1,"Y":2},"Forks":["NW","NE"],"Branches":2,"Gathered":false,"Parts":[""" +
            """{"Kind":"Beam","From":"NW","To":"NE","BuilderId":4,"Tick":5},""" +
            """{"Kind":"Roof","From":"NW","To":"NE","BuilderId":4,"Tick":6}],"Covered":true}""";
        Assert.Equal(saved, JsonSerializer.Serialize(bed));
        // Read the parts, never the label beside them.
        foreach (var text in new[] { saved, saved.Replace("\"Covered\":true", "\"Covered\":false") })
            Assert.True(JsonSerializer.Deserialize<ShelterPlot>(text)!.Covered);
    }

    [Fact]
    public void ACheckpointWithMissingPartsIsStillRejected()
    {
        var world = Run(1429, 60);
        int id = world.Observe().People.Single(p => p.Name == "Zev").Id;
        foreach (var damage in new Func<ShelterPlot, ShelterPlot>[]
            { bed => bed with { Parts = null! }, bed => bed with { Forks = null! }, bed => bed with { Parts = [null!] } })
        {
            var state = world.Observe();
            state.Shelters![id] = damage(state.Shelters[id]);
            Assert.Throws<InvalidDataException>(() => World.Restore(state));
        }
    }
}
