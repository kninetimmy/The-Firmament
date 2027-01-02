using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class FertilityTests
{
    private static readonly Cell Thin = new(-30918, -5704);
    private static readonly Cell Pen = new(-30939, -5701);
    private static readonly Cell Rotation = new(-30951, -5713);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Plot(Snapshot s, Cell site) => s.Camps!.Single(c => c.Site == site);

    [Fact]
    public void FallowGroundRecoversInFoundingOrderEvenAfterBothCampsFallToRuin()
    {
        var world = new World(2339, rules: RuleSet.SettlementStreets);
        Camp Abandoned(Cell site, int grower) => new(site, grower, 1, 2, 1, 48)
        {
            Shelter = new(site, [], 0, false, []),
            Soil = new(1, new(grower, 1), BareSince: 2)
        };
        var first = Abandoned(new(700, 100), 1);
        var second = Abandoned(new(600, 100), 0);
        World.ReplayIndex.Resume(world, world.Observe() with { Tick = 72, Camps = [first, second] });
        world.Advance();
        Assert.Equal(1, Plot(world.Observe(), first.Site).Soil!.Fertility);
        world.Advance();
        var after = world.Observe();
        Assert.Equal([first.Site, second.Site], after.Events.Where(e => e.Code == Act.FallowRecovery)
            .Select(e => e.CampSite!.Value));
        Assert.Equal(2, Plot(after, second.Site).Soil!.Fertility);
    }

    [Fact]
    public void RestedGroundKeepsItsHistoryAndDoesNotHideAFieldLoss()
    {
        var world = new World(2339, rules: RuleSet.DryLandCamps);
        var start = world.Observe();
        start.People[0] = start.People[0] with { Sowing = new(Thin, 16, new(0, 10, 12)) };
        var soil = new Soil(3, new(0, 44), BareSince: 118, Recovery: new(Act.FallowRecovery, new(0, 118)));
        Camp Uncovered(Cell site) => new(site, 0, 1, 46, 1, 48)
        {
            Shelter = new(site, [], 0, false, []),
            Soil = soil
        };
        var bare = Uncovered(Rotation);
        var planted = Uncovered(Thin) with
        {
            LastUsed = 189,
            Soil = soil with { BareSince = null },
            Field = new(0, 0, 184, 208, 2)
        };
        World.ReplayIndex.Resume(world, start with { Tick = 189, Camps = [bare, planted] });

        world.Advance();
        var after = world.Observe();
        Assert.Equal(soil, Plot(after, bare.Site).Soil);
        Assert.Null(Plot(after, planted.Site).Field);
        Assert.Equal(soil with { BareSince = 190 }, Plot(after, planted.Site).Soil);
        Assert.Single(after.Events, e => e.Code == Act.CropFailed && e.CampSite == planted.Site);
    }

    [Fact]
    public void AThirdCropLosesOnePortionAndAnUntendedSeedlingDoesNotSpendTheLastNutrients()
    {
        var world = new World(2339, rules: RuleSet.Fertility);
        var earlier = new World(2339, rules: RuleSet.Reclamation);
        Assert.Equal(At(earlier, 50).Events, At(world, 50).Events);
        var old = At(earlier, 128);
        Assert.Null(Plot(old, Thin).Soil);
        Assert.DoesNotContain("\"Soil\"", JsonSerializer.Serialize(Plot(old, Thin)));
        Assert.Equal(2, Plot(At(world, 51), Thin).Soil!.Fertility);
        Assert.Equal(1, Plot(At(world, 128), Thin).Soil!.Fertility);

        var before = At(world, 185);
        var fed = World.Restore(before);
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(fed)!;
        int i = camps.FindIndex(c => c.Site == Thin);
        var plot = camps[i];
        camps[i] = plot with { Soil = plot.Soil! with { Fertility = 2 } };
        var hungry = Plot(At(world, 186), Thin);
        var fertile = Plot(At(fed, 186), Thin);
        Assert.Equal(1, hungry.Field!.Yield);
        Assert.Equal(hungry.Field with { Yield = 2 }, fertile.Field);
        Assert.Equal(hungry.Reserve, fertile.Reserve);
        var failed = Plot(At(world, 204), Thin);
        Assert.Null(failed.Field);
        Assert.Equal(1, failed.Soil!.Fertility);
        var exhausted = Plot(At(world, 231), Thin);
        Assert.Equal(1, exhausted.Field!.Portions);
        Assert.Equal(0, exhausted.Soil!.Fertility);
        Assert.Null(Plot(At(world, 251), Thin).Field);
        Assert.Equal(252, Plot(At(world, 252), Thin).Soil!.Clover!.Tick);
    }

    [Fact]
    public void AFullShelfBuysTimeForCloverAndAnotherResidentCanTurnItUnder()
    {
        var world = new World(2339, rules: RuleSet.Fertility);
        var before = At(world, 206);
        var bare = Plot(before, Rotation);
        Assert.Equal(1, bare.Soil!.Fertility);
        Assert.Equal(3, bare.Reserve!.Length);
        var planted = At(world, 207);
        var cover = Plot(planted, Rotation);
        Assert.Equal(new SoilWork(163, 207), cover.Soil!.Clover);
        Assert.Null(cover.Field);
        Assert.Null(cover.Soil.BareSince);
        Assert.Equal(bare.Reserve, cover.Reserve);
        Assert.Equal(before.Ecology!.At(Rotation).Forage - 1, planted.Ecology!.At(Rotation).Forage);
        Assert.Equal(before.People[163].Fatigue + 2, planted.People[163].Fatigue);
        var replay = World.Restore(planted);
        Assert.Equal(cover.Soil, Plot(At(world, 230), Rotation).Soil);
        var turned = At(world, 231);
        var soil = Plot(turned, Rotation).Soil!;
        Assert.Equal(3, soil.Fertility);
        Assert.Null(soil.Clover);
        Assert.Equal(new SoilRecovery(Act.TurnedClover, new(233, 231), new(163, 207)), soil.Recovery);
        Assert.Null(Plot(turned, Rotation).Field);
        Assert.Equal(2, Plot(At(world, 232), Rotation).Field!.Yield);
        var ripe = At(world, 256);
        var row = Plot(ripe, Rotation);
        Assert.Equal(3, row.Field!.Portions);
        Assert.Equal(252, row.Field.Diversion!.Tick);
        Assert.Equal(2, row.Soil!.Fertility);
        Assert.Equal(soil.Recovery, row.Soil.Recovery);
        Assert.Equal(JsonSerializer.Serialize(ripe), JsonSerializer.Serialize(At(replay, 256)));
        var past = World.Revisit(ripe, 207, TestContext.Current.CancellationToken);
        Assert.Equal(cover.Soil, Plot(past, Rotation).Soil);
        var altered = ripe.Camps!.Select(c => c.Site == Rotation ? c with { Soil = soil } : c).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(ripe with { Camps = altered }));
    }

    [Fact]
    public void OneFeedingProducesOneBatchAndNoPortionsAreTakenForSpreading()
    {
        var world = new World(2339, rules: RuleSet.Fertility);
        var prior = At(world, 193);
        var before = Plot(prior, Pen);
        Assert.True(before.Herd!.HasManure);
        Assert.Equal(175, before.Herd.FedAt);
        Assert.Equal(1, before.Soil!.Fertility);
        var spread = At(world, 194);
        var after = Plot(spread, Pen);
        Assert.Equal(Act.SpreadManure, spread.People[198].Goal.Code);
        Assert.Equal(prior.People[198].Fatigue + 2, spread.People[198].Fatigue);
        Assert.Equal(before.Herd with { HasManure = false }, after.Herd);
        Assert.Equal(before.Reserve, after.Reserve);
        Assert.Equal(3, after.Soil!.Fertility);
        Assert.Equal(new SoilRecovery(Act.SpreadManure, new(198, 194), new(before.Herd.KeeperId, 175)),
            after.Soil.Recovery);
        var log = ValleyClock.CampEvents(At(world, 361), Pen, 361).ToArray();
        Assert.Single(log, e => e.Code == Act.FedHerd && e.Tick == 175 && e.PersonId == before.Herd.KeeperId);
        Assert.Single(log, e => e.Code == Act.SpreadManure && e.Detail.Contains("hour 175."));
    }

    [Fact]
    public void FallowTimeStartsWhenTheRowClearsAndFrostDestroysUnturnedClover()
    {
        var world = new World(2339, rules: RuleSet.Fertility);
        var rested = new Cell(-30931, -5694);
        var bare = Plot(At(world, 176), rested).Soil!;
        Assert.Equal((105, 2), (bare.BareSince, bare.Fertility));
        var recovered = Plot(At(world, 177), rested).Soil!;
        Assert.Equal(3, recovered.Fertility);
        Assert.Equal(Act.FallowRecovery, recovered.Recovery!.Code);
        var site = new Cell(-30926, -5697);
        var before = Plot(At(world, 503), site).Soil!;
        Assert.Equal(new SoilWork(93, 481), before.Clover);
        var winter = At(world, 504);
        Assert.Equal(before with { Clover = null, BareSince = 504 }, Plot(winter, site).Soil);
        Assert.Single(ValleyClock.CampEvents(winter, site, 504), e => e.Tick == 504 && e.Code == Act.LostClover);
        Assert.Single(ValleyClock.CampEvents(winter, rested, 504), e => e.Code == Act.FallowRecovery);
    }
}
