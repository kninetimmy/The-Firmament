using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RegionTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void DistantGrazingAndBirthsDoNotDependOnAViewer()
    {
        var watched = new World(1422, rules: RuleSet.Weather);
        var initial = watched.Observe();
        var north = new Cell(16384, -16384);
        var first = initial.Ecology!.At(north);
        Assert.Equal((51, 25), (first.Goats, first.Horses));
        for (int i = 0; i < 13; i++) Advance(watched, 24);
        var later = watched.Observe();
        Assert.All(later.People, p => Assert.True(p.At.Distance(north, true) > 10000));
        var distant = later.Ecology!.At(north);
        Assert.Equal((60, 29), (distant.Goats, distant.Horses));
        Assert.True(distant.Forage < first.Forage);
        Assert.Equal(first, initial.Ecology.At(north));
        Assert.Equal(WeatherKind.Clear, distant.Weather);
        Assert.Equal(WeatherKind.Storm, later.Ecology.At(new(0, 0)).Weather);
        Assert.Contains(later.Events, e => e.Tick == 312 && e.Code == Act.TookShelter);

        var alone = Advance(new World(1422, rules: RuleSet.Weather), later.Tick);
        Assert.Equal(JsonSerializer.Serialize(alone), JsonSerializer.Serialize(later));
        var winter = Advance(watched, 288);
        Assert.Equal(WeatherKind.Snow, winter.Ecology!.At(new(0, 0)).Weather);
        Assert.Contains(winter.Events, e => e.Tick == 600 && e.Code == Act.SawWeather && e.Detail.Contains("Snow"));
        var revisit = World.Revisit(winter, 500, TestContext.Current.CancellationToken);
        Assert.Equal(Advance(World.Restore(later), 188).Ecology!.Regions, revisit.Ecology!.Regions);
    }

    [Fact]
    public void HuntingAndCaptureWithdrawAnimalsOnceAndCannotRewriteHistory()
    {
        var world = new World(1407, rules: RuleSet.Husbandry);
        var start = Advance(world, 48);
        var after = Advance(world, 15);
        var grid = after.Ecology!;
        Assert.NotEmpty(grid.Taken);
        Assert.Equal(grid.Taken.Count, grid.Taken.Distinct().Count());
        foreach (var group in grid.Taken.GroupBy(t => grid.Index(t.Site)))
        {
            var was = start.Ecology!.Regions[group.Key];
            var now = grid.Regions[group.Key];
            int firstHour = start.Ecology.Taken.Count(t => grid.Index(t.Site) == group.Key);
            Assert.Equal(group.Count() - firstHour, was.Goats + was.Horses - now.Goats - now.Horses);
        }
        Assert.DoesNotContain(after.Wildlife!, a => grid.Taken.Contains(a));
        var saved = World.Restore(after);
        grid.Regions[0] = grid.Regions[0] with { Goats = 999 };
        Assert.Throws<InvalidDataException>(() => World.Restore(after));
        Assert.Equal(JsonSerializer.Serialize(Advance(world, 31)), JsonSerializer.Serialize(Advance(saved, 31)));
        Assert.Null(Advance(new World(1407, rules: RuleSet.Farming), 63).Ecology);
    }

    [Fact]
    public void ARemoteImpactDoesNotTellTheFoundersWhatHappened()
    {
        var world = new World(102860, rules: RuleSet.Weather);
        var before = Advance(world, 23);
        Assert.Equal(79, before.Ecology!.Regions[210].Goats);
        var hit = Advance(world, 1);
        var crater = Assert.Single(hit.Ecology!.Regions, r => r.Weather == WeatherKind.Impact);
        Assert.Equal(crater, hit.Ecology.Regions[210]);
        Assert.Equal((0, 0, 0), (crater.Goats, crater.Horses, crater.Forage));
        Assert.DoesNotContain(hit.Events, e => e.Code == Act.SawWeather && e.Detail.Contains("Impact"));
        Assert.DoesNotContain(Advance(world, 24).Ecology!.Regions, r => r.Weather == WeatherKind.Impact);
    }

    [Fact]
    public void HurricaneSpoilsFoodBeforeTheRoofCanBeRepaired()
    {
        var world = new World(1452, rules: RuleSet.Weather);
        var site = new Cell(17, 26);
        var before = Advance(world, 455).Camps!.Single(c => c.Site == site);
        Assert.True(before.Shelter!.Covered);
        Assert.NotEmpty(before.Reserve!);
        var after = Advance(world, 1);
        var camp = after.Camps!.Single(c => c.Site == site);
        Assert.Equal(new Damage(456, WeatherKind.Hurricane, true), camp.LastDamage);
        Assert.Contains(after.Events, e => e.Tick == 456 && e.Code == Act.CampLoss && e.CampSite == site);
        Assert.True(camp.Shelter!.Covered);
        Assert.Equal(456, camp.Shelter.Parts[^1].Tick);
        Assert.Equal(244, camp.Shelter.Parts[^1].Pole!.StoredAt);
    }

    [Fact]
    public void WildfireBurnsFruit()
    {
        var world = new World(1420, rules: RuleSet.Weather);
        var before = Advance(world, 263);
        var fire = Advance(world, 1);
        Assert.Equal(WeatherKind.Wildfire, fire.Ecology!.At(before.Patches[3].Site).Weather);
        Assert.Equal(4, before.Patches[3].Portions);
        Assert.Equal(0, fire.Patches[3].Portions);
        Assert.Contains(fire.Events, e => e.Tick == 264 && e.Code == Act.Spoiled && e.PersonId == 0);
    }

    [Theory]
    [InlineData(346, 30, 11, 888, 888, 0)]
    [InlineData(1410, 10, -13, 3539, 3552, 3)]
    public void WildfireDestroysATendedField(int seed, int x, int y, int ripeAt, int fireAt, int portions)
    {
        var farm = new World(seed, rules: RuleSet.Weather);
        var site = new Cell(x, y);
        var row = Advance(farm, fireAt - 1).Camps!.Single(c => c.Site == site).Field!;
        Assert.NotNull(row.TendedAt);
        Assert.Equal(ripeAt, row.RipeAt);
        Assert.Equal(portions, row.Portions);
        var burned = Advance(farm, 1);
        Assert.Null(burned.Camps!.Single(c => c.Site == site).Field);
        Assert.Contains(burned.Events, e => e.Tick == fireAt && e.Code == Act.CropFailed &&
            e.CampSite == site && e.Detail.Contains("Wildfire"));
    }

    [Fact]
    public void TheClimateKeepsAdvancingAcrossAnEmptyMillennium()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Weather);
        var lost = Advance(world, 1305);
        Assert.NotNull(lost.ExtinctAt);
        Assert.Null(world.BeginNewAge(1));
        var later = world.Observe();
        Assert.Equal(lost.Tick + 1000 * Frontier.HoursPerYear, later.Tick);
        Assert.NotEqual(lost.Ecology!.Regions, later.Ecology!.Regions);
        Assert.All(later.People.Skip(lost.People.Length), p => Assert.Equal(WeatherKind.Clear, p.LocalWeather));
        Assert.Equal(later.Ecology.Regions, World.Restore(later).Observe().Ecology!.Regions);
    }
}
