using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class LivestockTests
{
    private const int Bram = 121;
    private static readonly Cell Site = new(15085, -7618);

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void PackGoatActionsAreSettlementRecordsButNotLegacyActions()
    {
        Act[] codes = [Act.LedPackGoat, Act.GoatHaul, Act.EmptyPack];
        Assert.Equal(Enumerable.Range(336, 3), codes.Select(code => (int)code));
        var old = Reach(new World(), 1);
        foreach (var code in codes)
        {
            var entry = new Incident(old.Tick, 0, code, "Led the buck.");
            old.People[0] = old.People[0] with { Goal = new(code, entry.Detail, old.Tick) };
            Assert.True(World.IsSettlementEvent(entry));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, entry] }));
        }
    }

    [Fact]
    public void AKeptPairBreedsAndTheBuckCarriesASecondRealPortion()
    {
        var foot = new World(2326, rules: RuleSet.CropSelection);
        var pack = new World(2326, rules: RuleSet.Livestock);
        var before = Reach(pack, 191);
        Assert.Equal(Reach(foot, 191).Events, before.Events);
        var prior = Reach(foot, 192);
        var state = Reach(pack, 192);
        var history = ValleyClock.CampEvents(state, Site, 192).ToArray();
        Assert.Equal([29, 98], history.Where(e => e.Code == Act.CaughtGoat).Select(e => e.Tick));
        Assert.Contains(history, e => e.Code == Act.KidBorn && e.Tick == 170);
        Assert.Contains(history, e => e.Code == Act.FedHerd && e.Tick == 190 && e.PersonId == Bram);
        Assert.Contains(history, e => e.Code == Act.LedPackGoat && e.Tick == 192 && e.PersonId == Bram);
        var haul = Assert.Single(history, e => e.Code == Act.GoatHaul);
        Assert.Equal((Bram, 192), (haul.PersonId, haul.Tick));
        int patch = Assert.IsType<int>(haul.PatchId);
        Assert.Equal(1, state.Patches[patch].Site.Distance(Site, state.Wraps));
        Assert.Equal(3, prior.Patches[patch].Portions);
        Assert.Equal(2, state.Patches[patch].Portions);
        Assert.Contains(state.People[Bram].Memory, m => m.PatchId == patch && m.Tick == 192 && m.Portions == 2);
        Assert.Equal(prior.Ecology!.At(Site).Forage - 1, state.Ecology!.At(Site).Forage);
        Assert.Equal(prior.People[Bram].Fatigue + 1, state.People[Bram].Fatigue);

        var byHand = prior.Camps!.Single(c => c.Site == Site);
        var byGoat = state.Camps!.Single(c => c.Site == Site);
        Assert.Equal(before.Camps!.Single(c => c.Site == Site).Uses + 1, byHand.Uses);
        Assert.Equal(byHand.Uses, byGoat.Uses);
        Assert.Equal(192, byGoat.LastUsed);
        var hand = Assert.Single(byHand.Reserve!);
        Assert.DoesNotContain("GoatPack", JsonSerializer.Serialize(hand));
        var shelf = byGoat.Reserve!;
        Assert.Equal(2, shelf.Length);
        Assert.Equal(hand, Assert.Single(shelf, portion => portion.GoatPack == null));
        var extra = Assert.Single(shelf, portion => portion.GoatPack != null);
        Assert.Equal(hand with { GoatPack = new(Bram, 190, 170) }, extra);
    }

    [Fact]
    public void AnEarlierClaimLeavesThePackEmptyWithoutRefundingTheBrowse()
    {
        var prior = Reach(new World(1430, rules: RuleSet.CropSelection), 135);
        var state = Reach(new World(1430, rules: RuleSet.Livestock), 135);
        var miss = Assert.Single(state.Events, e => e.Code == Act.EmptyPack);
        Assert.Equal((25, 135), (miss.PersonId, miss.Tick));
        var site = Assert.IsType<Cell>(miss.CampSite);
        int patch = Assert.IsType<int>(miss.PatchId);
        Assert.Contains(state.Events, e => e.Tick == 135 && e.PatchId == patch &&
            e.Code == Act.StockedCamp && e.PersonId == 18);
        Assert.Equal(1, state.Patches[patch].Portions);
        Assert.Equal(prior.Ecology!.At(site).Forage - 1, state.Ecology!.At(site).Forage);
        Assert.Equal(prior.People[25].Fatigue + 1, state.People[25].Fatigue);
        var camp = state.Camps!.Single(c => c.Site == site);
        Assert.Equal(prior.Camps!.Single(c => c.Site == site).Uses, camp.Uses);
        Assert.Null(Assert.Single(camp.Reserve!).GoatPack);
        Assert.DoesNotContain(state.Events, e => e.Code == Act.GoatHaul);
    }

    [Fact]
    public void WithoutAWorkRationTheGathererCanOnlyCarryOne()
    {
        var world = new World(1667, rules: RuleSet.Livestock);
        var before = Reach(world, 937);
        var state = Reach(world, 938);
        var dara = state.People[34];
        var camp = state.Camps!.Single(c => c.Site == dara.At);
        Assert.Equal(0, state.Ecology!.At(camp.Site).Forage);
        Assert.Equal(3, camp.Herd!.Count);
        int patch = dara.Base!.PatchId;
        Assert.Equal(5, before.Patches[patch].Portions);
        Assert.Equal(4, state.Patches[patch].Portions);
        Assert.Null(Assert.Single(camp.Reserve!).GoatPack);
        Assert.Contains(state.Events, e => e.Tick == 938 && e.PersonId == dara.Id && e.Code == Act.EmptyPack);
        Assert.Equal(Act.StockedCamp, dara.Goal.Code);
    }

    [Fact]
    public void SameHourLossesIdentifyThePortionCarriedByGoat()
    {
        var world = new World(1430, rules: RuleSet.Livestock);
        var site = new Cell(30737, 4578);
        var before = Reach(world, 337);
        var loads = before.Camps!.Single(c => c.Site == site).Reserve!
            .Where(p => p.GathererId == 178 && p.Food.PackedAt == 314).ToArray();
        Assert.Equal(2, loads.Length);
        Assert.Equal(loads[0].Food, loads[1].Food);
        Assert.Equal(new GoatPack(178, 297, 246), Assert.Single(loads, p => p.GoatPack != null).GoatPack);

        var spoiled = Reach(world, 338);
        var losses = ValleyClock.CampEvents(spoiled, site, 338)
            .Where(e => e.Tick == 338 && e.PersonId == 178 && e.Code == Act.CampLoss).ToArray();
        Assert.Equal(2, losses.Length);
        Assert.All(losses, e => Assert.Contains("at hour 314 spoiled uneaten.", e.Detail));
        var byGoat = Assert.Single(losses, e => e.Detail.Contains("pack goat"));
        Assert.Contains("fed at hour 297", byGoat.Detail);
        Assert.Single(spoiled.Camps!.Single(c => c.Site == site).Reserve!);
    }

    [Fact]
    public void ThePackLoadCanFeedTheHerdOnceAcrossARestart()
    {
        var world = new World(2326, rules: RuleSet.Livestock);
        var saved = Reach(world, 192);
        var restored = World.Restore(saved);
        var fed = Reach(world, 208);
        Assert.Equal(JsonSerializer.Serialize(fed), JsonSerializer.Serialize(Reach(restored, 208)));
        var meal = Assert.Single(ValleyClock.CampEvents(fed, Site, 208), e => e.Code == Act.FedHerd && e.Tick == 208);
        Assert.Contains("The buck carried it here.", meal.Detail);
        Assert.Null(Assert.Single(fed.Camps!.Single(c => c.Site == Site).Reserve!).GoatPack);

        var earlier = World.Revisit(fed, 192, TestContext.Current.CancellationToken);
        var shelf = earlier.Camps!.Single(c => c.Site == Site).Reserve!;
        int load = Array.FindIndex(shelf, portion => portion.GoatPack != null);
        Assert.True(load >= 0);
        Assert.Equal(new GoatPack(Bram, 190, 170), shelf[load].GoatPack);
        shelf[load] = shelf[load] with { GoatPack = null };
        Assert.Throws<InvalidDataException>(() => World.Restore(earlier));
    }
}
