using System.Collections.Immutable;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class DaughterTownTests
{
    private static readonly Cell Source = new(15067, -7680);
    private static readonly Cell Bend = new(15064, -7680);
    private static readonly Cell Bank = new(15023, -7680);

    // Only the original village and the scout's outward walk are arranged.
    // The other adults pass a second bank on the way to the first one.
    private static World RiverVillage(RuleSet rules, bool scout = true)
    {
        var world = new World(2326, rules: rules) { DecisionWorkers = 1 };
        var start = world.Observe();
        var land = new Frontier(start.Seed, true, true);
        var course = Enumerable.Range(1, Source.X - Bank.X).Select(n => Source with { X = Source.X - n }).ToArray();
        var residents = start.People.Take(7).Select(p => p with
        {
            Home = Source,
            At = Source,
            Base = new(Source, 0, 10),
            Hunger = 0,
            Fatigue = 0,
            Thirst = 0,
            Memory = scout && p.Id == 0 ? [new(0, 1, 203), new(2, 6, 150)] : [new(0, 1, 203)],
            Goal = new(Act.AtCamp, "Looking for a building site.", 203),
            Lesson = new(10, null),
            Pursuit = new(Ambition.Build, 0, Provisioning: new(2, 160)),
            Drying = new(2, 180),
            Trail = scout && p.Id == 0 ? [Source, .. course] : [Source]
        }).ToArray();
        var source = new Camp(Source, 0, 10, 203, 100, 168)
        {
            Shelter = new(Source, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 13)]),
            Granary = new(0, 140, new(0, Source, 130), Enumerable.Range(0, 8)
                .Select(n => new CampPortion(0, new(0, 160 + n, 160 + n) { DriedAt = 180 })).ToImmutableList()),
            Commons = new(0, 155),
            Freight = new(3, 110, 120),
            Woodpile = [new(1, Source, 145)]
        };
        World.ReplayIndex.Resume(world, start with
        {
            Tick = 203,
            People = residents,
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = residents.Select(p => land.Bed(p.Home)).ToArray(),
            Camps = [source],
            Patches = [new(0, "Village pears", Source, 1, 1, 12), new(1, "Bend pears", Bend, 6, 6, 12),
                new(2, "Western pears", Bank with { X = Bank.X - 1 }, 12, 12, 3)]
        });
        return world;
    }

    private static Snapshot Through(World world, int tick)
    {
        for (int i = world.ReadJournal().Tick; i < tick; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void SettlersCanProvisionAnotherPartyFromTheirOwnHarvest()
    {
        var world = RiverVillage(RuleSet.DaughterTowns);
        var arrived = Through(world, 264);
        var village = Assert.Single(arrived.Camps!, c => c.Site == Source);
        Assert.Null(village.Woodpile);
        Assert.Null(village.Freight!.BuiltAt);
        var bank = Assert.Single(arrived.Camps!, c => c.Site == Bank);
        Assert.Equal(Source, bank.Origin!.From);
        Assert.Equal(6, bank.Origin.Founders!.Count);
        Assert.Null(bank.Granary);
        Assert.Equal(145, Assert.Single(bank.Woodpile!).StoredAt);
        Assert.Equal(120, bank.Freight!.BuiltAt);

        var before = Through(world, 275);
        var covered = Assert.Single(before.Camps!, c => c.Site == Bank);
        Assert.Equal(145, covered.Shelter!.Parts[^1].Pole!.StoredAt);
        Assert.Equal(1, covered.Shelter.Branches);
        Assert.Equal(World.ReserveCapacity, covered.Reserve!.Length);
        var after = Through(world, 276);
        var braced = Assert.Single(after.Camps!, c => c.Site == Bank);
        Assert.Equal(0, braced.Shelter!.Branches);
        Assert.Equal(Bank, braced.Granary!.Pole.Tree);
        Assert.Empty(braced.Granary.Stock);

        var ready = Through(world, 442);
        var home = Assert.Single(ready.Camps!, c => c.Site == Bank);
        var report = Assert.IsType<LandReport>(home.Proposal);
        Assert.Equal(Bend, report.Course[^1]);
        Assert.InRange(report.SeenAt, bank.Origin.DepartedAt, bank.Origin.SettledAt);
        Assert.Contains(arrived.People[report.ScoutId].Memory, s => s.PatchId == report.PatchId && s.Tick == report.SeenAt);
        Assert.Contains(ready.Events, e => e.Code == Act.Born && e.CampSite == Bank);
        Assert.Contains(ready.Events, e => e.Code == Act.StockedGranary && e.CampSite == Bank);

        var leaving = Through(world, 443);
        var guide = Assert.Single(leaving.People, p => p.Trek?.March?.Guide != null);
        Assert.Equal(Bank, guide.Trek!.From);
        var party = guide.Trek.March!.Adults!;
        Assert.Equal(4, party.Count);
        var remaining = Assert.Single(leaving.Camps!, c => c.Site == Bank).Granary!.Stock;
        Assert.NotEmpty(remaining);
        Assert.Equal(home.Granary!.Stock.Count - party.Count, remaining.Count);
        foreach (int id in party)
        {
            Assert.Contains(id, bank.Origin.Founders);
            var food = leaving.People[id].Trek!.Food!;
            Assert.Equal(2, food.PatchId);
            Assert.True(food.PackedAt > bank.Founded);
            Assert.NotNull(food.DriedAt);
            Assert.Contains(home.Granary.Stock, s => (s.Food with { StoredAt = null }) == food);
        }
        Assert.Contains(party, id => leaving.Events.Any(e => e.Code == Act.DriedRation &&
            e.CampSite == Bank && e.Tick == leaving.People[id].Trek!.Food!.DriedAt));

        var end = Through(world, 497);
        var next = Assert.Single(end.Camps!, c => c.Site == Bend);
        Assert.Equal(Bank, next.Origin!.From);
        Assert.Equal(leaving.Tick, next.Origin.DepartedAt);
        Assert.Equal(party.ToArray(), next.Origin.Founders!.ToArray());
        Assert.All(party, id => Assert.Equal(Bend, end.People[id].Base!.Site));
        Assert.Contains(end.People, p => p.Base?.Site == Bank && p.Base.Since == bank.Founded);
        Assert.Equal(2, end.Events.Count(e => e.Code == Act.FoundedTown));
    }

    [Fact]
    public void EarlierRulesLeaveTheCartAndDoNotSendASecondParty()
    {
        var earlier = Through(RiverVillage(RuleSet.Streets), 497);
        Assert.Single(earlier.Events, e => e.Code == Act.FoundedTown && e.CampSite == Bank);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.LoadedFoundingCart ||
            e.CampSite == Bank && e.Code is Act.BuiltGranary or Act.LedParty);
    }

    [Fact]
    public void ResidentsCountTheBinButCannotDepartWithoutAReport()
    {
        var current = Through(RiverVillage(RuleSet.DaughterTowns, scout: false), 205);
        var stayed = Assert.Single(current.Events, e => e.Code == Act.StayedForStores);
        Assert.Equal(Source, stayed.CampSite);
        Assert.Null(current.People[stayed.PersonId].Pressure);
        Assert.DoesNotContain(current.Events, e => e.Code is Act.ReportedLand or Act.LedParty);

        var earlier = Through(RiverVillage(RuleSet.Streets, scout: false), 205);
        Assert.Contains(earlier.Events, e => e.PersonId == stayed.PersonId && e.Code == Act.FeltCrowded);
    }

    [Fact]
    public void AStockedHouseholdCanDeclineAnUnplannedSearchEvenWithFruitToPack()
    {
        static Snapshot Decide(RuleSet rules)
        {
            var before = RiverVillage(rules, scout: false).Observe();
            var world = new World(before.Seed, rules: rules);
            World.ReplayIndex.Resume(world, before with
            {
                Patches = [new(0, "Village pears", Source, 8, 8, 12), .. before.Patches.Skip(1)]
            });
            world.Advance();
            return world.Observe();
        }

        var earlier = Decide(RuleSet.Streets);
        Assert.Contains(earlier.People, p => p.Trek?.From == Source);
        var current = Decide(RuleSet.DaughterTowns);
        Assert.All(current.People, p => Assert.Null(p.Trek));
    }

    [Fact]
    public void AReportWithoutTheLocalSurplusCannotFeedTheSecondParty()
    {
        var ready = Through(RiverVillage(RuleSet.DaughterTowns), 442);
        var bank = Assert.Single(ready.Camps!, c => c.Site == Bank);
        Assert.NotNull(bank.Proposal);
        var empty = new World(ready.Seed, rules: ready.Level);
        World.ReplayIndex.Resume(empty, ready with
        {
            Camps = [.. ready.Camps!.Select(c => c.Site == Bank
                ? c with { Granary = c.Granary! with { Stock = [] } } : c)]
        });
        empty.Advance();
        var stayed = empty.Observe();
        Assert.DoesNotContain(stayed.Events, e => e.CampSite == Bank && e.Code == Act.LedParty);
        Assert.All(bank.Origin!.Founders!, id => Assert.Equal(Bank, stayed.People[id].Base!.Site));
    }
}
