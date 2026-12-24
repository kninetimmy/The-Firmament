using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SharedCampTests
{
    private static World Run(int seed, int hour, bool shared = true)
    {
        var world = new World(seed, rules: shared ? RuleSet.SharedCamps : RuleSet.Riverbanks);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void SelaFinishesYarasFrameWithTheLastBoughAcrossAReopening()
    {
        var world = Run(1709, 560);
        var state = world.Observe();
        var yara = state.People.Single(p => p.Name == "Yara");
        var sela = state.People.Single(p => p.Name == "Sela");
        var site = Assert.IsType<CampBase>(yara.Base).Site;
        Assert.Equal(site, sela.Base?.Site);
        ShelterPlot Bed(Snapshot s) => s.Camps!.Single(c => c.Site == site).Shelter!;
        var frame = Bed(state);
        Assert.False(frame.Covered);
        Assert.True(frame.Gathered);
        Assert.Equal(0, frame.Branches);
        Assert.Equal([PartKind.Post, PartKind.Beam], frame.Parts.Select(p => p.Kind));
        Assert.All(frame.Parts, p => Assert.Equal(yara.Id, p.BuilderId));
        var gather = Assert.Single(state.Events, e => e.Tick == 560 && e.CampSite == site);
        Assert.Equal(sela.Id, gather.PersonId);
        Assert.Equal("Gathered wood", gather.Kind);

        var resumed = World.Restore(state);
        var unread = world.Observe();
        frame.Parts[0] = frame.Parts[0] with { BuilderId = sela.Id };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        world.Advance();
        resumed.Advance();
        var built = resumed.Observe();
        Assert.False(Bed(unread).Covered);
        Assert.Equal(yara.Id, Bed(unread).Parts[0].BuilderId);
        Assert.True(Bed(built).Covered);
        Assert.False(Bed(built).Gathered);
        Assert.Equal(sela.Id, Bed(built).Parts.Single(p => p.Kind == PartKind.Roof).BuilderId);
        Assert.Equal(yara.Id, Bed(world.Observe()).Parts[0].BuilderId);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(built));
        for (int i = 562; i <= 595; i++) resumed.Advance();
        var returned = resumed.Observe().People[yara.Id];
        Assert.Equal(site, returned.At);
        Assert.Equal("Returning to the roof", returned.Goal.Action);
    }

    [Fact]
    public void RaeReturnsForTheRoofAfterTheSameLastMealThatSentHerHome()
    {
        var bare = Run(1427, 623, shared: false).Observe();
        var world = Run(1427, 623);
        var roofed = world.Observe();
        var rae = roofed.People.Single(p => p.Name == "Rae");
        var yara = roofed.People.Single(p => p.Name == "Yara");
        var camp = Assert.IsType<CampBase>(rae.Base);
        Incident Meal(Snapshot s) => Assert.Single(s.Events, e =>
            e.Tick == 622 && e.PersonId == rae.Id && e.Kind == "Ate" && e.PatchId == camp.PatchId);
        Assert.Equal(Meal(bare), Meal(roofed));
        Assert.Equal(0, roofed.Patches[camp.PatchId].Portions);
        Assert.Equal(0, bare.Patches[camp.PatchId].Portions);
        Assert.Null(bare.People[rae.Id].Base);
        Assert.Equal("Returning to cover", bare.People[rae.Id].Goal.Action);
        Assert.Equal(new ShelterLesson(596, yara.Id), rae.Lesson);
        Assert.Contains(rae.Sites!, s => s.Site == camp.Site && s.Roofed);
        Assert.Equal("Under the roof", rae.Goal.Action);

        for (int i = 624; i <= 674; i++) world.Advance();
        var away = world.Observe();
        var returning = away.People[rae.Id];
        Assert.NotEqual(camp.Site, returning.At);
        Assert.Equal("Returning to the roof", returning.Goal.Action);
        Assert.Equal(0, returning.Memory.Single(m => m.PatchId == camp.PatchId).Portions);
        var resumed = World.Restore(away);
        for (int i = 675; i <= 685; i++) resumed.Advance();
        var arrived = resumed.Observe().People[rae.Id];
        Assert.Equal(camp.Site, arrived.At);
        resumed.Advance();
        var after = resumed.Observe();
        Assert.Equal(12, arrived.Fatigue - after.People[rae.Id].Fatigue);
        Assert.Contains(after.Events, e => e.PersonId == rae.Id && e.Tick == 680 && e.Kind == "Drank");
        Assert.Equal(away.Events, World.Revisit(after, 674, TestContext.Current.CancellationToken).Events);
    }

    [Fact]
    public void ABareBeamCannotHoldACampOrGiveAnyoneAMemoryOfARoof()
    {
        var state = Run(1430, 592).Observe();
        var wren = state.People.Single(p => p.Name == "Wren");
        var site = new Cell(35, 8);
        var bed = state.Camps!.Single(c => c.Site == site).Shelter!;
        Assert.Equal(PartKind.Beam, bed.Parts.Last().Kind);
        Assert.False(bed.Covered);
        Assert.Null(wren.Base);
        Assert.Contains(state.Events, e => e.PersonId == wren.Id && e.Kind == "Left camp" && e.Tick == 592);
        var resumed = World.Restore(state);
        var sights = wren.Sites!;
        int index = Array.FindIndex(sights, s => s.Site == site);
        sights[index] = sights[index] with { Roofed = true };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));

        for (int i = 593; i <= 686; i++) resumed.Advance();
        var ruins = World.Restore(resumed.Observe()).Observe().Camps!.Single(c => c.Site == site);
        Assert.True(ruins.IsRuin(686));
        Assert.Empty(ruins.Shelter!.Parts);
        Assert.Equal(bed.Branches, ruins.Shelter.Branches);
    }
}
