using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CampFamilyTests
{
    [Fact]
    public void DinaCanRaiseKitAtHerAdoptedCampWithoutASeparateRoof()
    {
        var world = new World(1427, rules: RuleSet.CampFamilies);
        var comparison = new World(1427, rules: RuleSet.Councils);
        for (int i = 0; i < 581; i++)
        {
            world.Advance();
            comparison.Advance();
        }
        var birth = world.Observe();
        var dina = birth.People.Single(p => p.Name == "Dina");
        var site = Assert.IsType<CampBase>(dina.Base).Site;
        var kit = birth.People.Single(p => p.BornAt == birth.Tick);
        Assert.Equal(dina.Id, kit.ParentId);
        Assert.Equal(site, kit.At);
        Assert.Equal(site, dina.At);
        Assert.False(birth.Shelters![dina.Id].Covered);
        var camp = birth.Camps!.Single(c => c.Site == site);
        Assert.True(camp.Shelter!.Covered);
        Assert.Equal(birth.Tick, camp.LastUsed);
        Assert.Equal(1, kit.Home.Distance(site, true));
        Assert.DoesNotContain(birth.Camps!, c => c.Site == kit.Home);
        Assert.False(birth.Shelters[kit.Id].Covered);
        Assert.Null(kit.Base);
        Assert.Null(kit.Lesson);
        Assert.Empty(kit.Memory);
        Assert.Equal([site, kit.Home], kit.Trail!);
        Assert.Contains(birth.Events, e => e.Kind == "Born" && e.PersonId == kit.Id && e.CampSite == site);
        Assert.DoesNotContain(comparison.Observe().People, p => p.BornAt == birth.Tick);

        var resumed = World.Restore(birth);
        for (int i = 581; i < 665; i++) resumed.Advance();
        var fed = resumed.Observe();
        Assert.Equal("Received food", fed.People[kit.Id].Goal.Action);
        Assert.Equal(8, fed.People[kit.Id].Hunger);
        Assert.Equal(JsonSerializer.Serialize(birth), JsonSerializer.Serialize(
            World.Revisit(fed, 581, TestContext.Current.CancellationToken)));
        Assert.DoesNotContain(World.Revisit(fed, 580, TestContext.Current.CancellationToken).People,
            p => p.Id == kit.Id);
        birth.People[kit.Id] = kit with { Home = site };
        Assert.Throws<InvalidDataException>(() => World.Restore(birth));
    }
}
