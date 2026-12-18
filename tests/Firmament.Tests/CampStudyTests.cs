using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CampStudyTests
{
    [Fact]
    public void SelaStudiesForksAtCampThenSpendsTwoBoughsOnTheRoof()
    {
        var world = new World(1424, rules: RuleSet.Homesteads);
        var earlier = new World(1424, rules: RuleSet.Generations);
        var site = new Cell(32, 10);
        for (int hour = 1; hour <= 584; hour++)
        {
            world.Advance();
            earlier.Advance();
        }
        var study = world.Observe();
        var sela = study.People.Single(p => p.Name == "Sela");
        Assert.Equal(site, sela.Base?.Site);
        Assert.Null(earlier.Observe().People[sela.Id].Lesson);
        Assert.Equal(new ShelterLesson(584, null), sela.Lesson);
        Assert.Contains(study.Events, e => e.Code == Act.Study && e.PersonId == sela.Id && e.CampSite == site);
        var bed = study.Camps!.Single(c => c.Site == site).Shelter!;
        Assert.Equal(2, bed.Forks.Length);
        Assert.Empty(bed.Parts);

        var resumed = World.Restore(study);
        for (int hour = 585; hour <= 593; hour++)
        {
            world.Advance();
            resumed.Advance();
        }
        var finished = resumed.Observe();
        var covered = finished.Camps!.Single(c => c.Site == site).Shelter!;
        Assert.True(covered.Covered);
        Assert.Equal(bed.Branches - 2, covered.Branches);
        Assert.All(covered.Parts, part => Assert.Equal(sela.Id, part.BuilderId));
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(finished));
    }
}
