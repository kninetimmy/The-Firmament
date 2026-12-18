using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class InheritanceTests
{
    [Fact]
    public void AClaimTransfersTheFrameButNotTheBuildersKnowledgeOrWood()
    {
        var world = new World(1430, rules: RuleSet.Inheritance);
        for (int i = 0; i < 8586; i++) world.Advance();
        var before = world.Observe();
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var fen = before.People.Single(p => p.Name == "Fen");
        Assert.Equal("Died", gwen.Goal.Action);
        Assert.Null(fen.Claim);
        Assert.Null(fen.Lesson);
        Assert.InRange(fen.At.Distance(gwen.Home, true), 0, 1);

        world.Advance();
        var claimed = world.Observe();
        var heir = claimed.People[fen.Id];
        Assert.Equal(new HomeClaim(gwen.Id, gwen.Id, claimed.Tick), heir.Claim);
        Assert.Equal(gwen.Home, heir.At);
        Assert.Equal(fen.Home, heir.Home);
        Assert.Null(heir.Lesson);
        Assert.Equal(JsonSerializer.Serialize(before.Shelters![gwen.Id]),
            JsonSerializer.Serialize(claimed.Shelters![gwen.Id]));
        Assert.Single(claimed.People, p => p.Claim?.PlotId == gwen.Id && p.Goal.Action != "Died");
        for (int i = 8587; i < 8604; i++) world.Advance();
        var study = world.Observe().People[fen.Id];
        Assert.Equal(new ShelterLesson(8604, null), study.Lesson);
        Assert.Contains("old beam", study.Goal.Reason);
    }

    [Fact]
    public void AChildBornInCampReusesRaesBeamAndPaysForANewRoofAfterReopening()
    {
        var world = new World(1430, rules: RuleSet.Inheritance);
        for (int i = 0; i < 8710; i++) world.Advance();
        var before = world.Observe();
        var uma = before.People.Single(p => p.Name == "Uma");
        var rae = before.People.Single(p => p.Name == "Rae");
        Assert.Contains(before.Events, e => e.PersonId == uma.Id && e.Kind == "Born" && e.CampSite != null);
        Assert.Equal(new HomeClaim(rae.Id, rae.Id, 8690), uma.Claim);
        Assert.True(uma.Claim!.Since - uma.BornAt >= before.CareHours);
        var frame = before.Shelters![rae.Id];
        Assert.False(frame.Covered);
        var beam = Assert.Single(frame.Parts, part => part.Kind == PartKind.Beam);
        Assert.Equal(rae.Id, beam.BuilderId);
        Assert.Equal(1, frame.Branches);
        world.Advance();
        var gathered = world.Observe();
        Assert.True(gathered.Shelters![rae.Id].Gathered);
        Assert.Equal(0, gathered.Shelters[rae.Id].Branches);
        var resumed = World.Restore(gathered);
        resumed.Advance();
        var repaired = resumed.Observe();
        var bed = repaired.Shelters![rae.Id];
        Assert.Equal("Repaired roof", repaired.People[uma.Id].Goal.Action);
        Assert.True(bed.Covered);
        Assert.False(bed.Gathered);
        Assert.Contains(beam, bed.Parts);
        Assert.Equal(uma.Id, Assert.Single(bed.Parts, part => part.Kind == PartKind.Roof).BuilderId);
        Assert.Equal(JsonSerializer.Serialize(before.Shelters[uma.Id]),
            JsonSerializer.Serialize(repaired.Shelters[uma.Id]));
        world.Advance();
        Assert.Equal(world.Observe().Events, repaired.Events);
    }
}
