using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FarmlandTests
{
    private const int Seed = 2326;
    private static readonly Frontier Land = new(Seed, true, true);
    // Three clear cells on a wooded bank. The fourth is the river.
    private static readonly Cell Site = new(15047, -7681);
    private static readonly Cell East = new(15048, -7681);

    private static Snapshot Village()
    {
        var start = new World(Seed, rules: RuleSet.TownCenters).Observe();
        var resident = start.People[0] with
        {
            Home = Site,
            At = Site,
            Base = new(Site, 0, 10),
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Memory = [new(0, 1, 64)],
            Goal = new(Act.AtCamp, "At the meeting place.", 64),
            Lesson = new(12, null),
            Farming = new(1, 24, false),
            Pursuit = new(Ambition.Build, 0),
            Trail = [Site]
        };
        var camp = new Camp(Site, 0, 10, 64, 20, 168)
        {
            Shelter = new(Site, [Corner.NW, Corner.NE], 1, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 13)]),
            Commons = new(0, 30),
            Reserve = [new(0, new(0, 61, 61)), new(0, new(0, 62, 62))]
        };
        return start with
        {
            Tick = 64,
            People = [resident],
            Shelters = [Land.Bed(Site)],
            Camps = [camp],
            Fire = new(0, 1, 5, 0),
            Patches = [new(0, "Bank pears", Site, 1, 1, 12)],
            Events = []
        };
    }

    private static Snapshot Next(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void MilledCakesCannotSupplySeedForEitherKindOfField()
    {
        var state = Village();
        var camp = state.Camps![0];
        var dried = camp.Reserve!.Select(s => s with { Food = s.Food with { DriedAt = 63 } }).ToArray();
        state.Camps[0] = camp with { Reserve = dried };
        Assert.Equal(Act.Sowed, Next(state).People[0].Goal.Code);
        var cakes = dried.Select(s => s with { Food = s.Food with { MillerId = 0 } }).ToArray();
        state.Camps[0] = camp with { Reserve = cakes };
        var after = Next(state);
        Assert.Null(after.Camps![0].Field);
        Assert.Null(after.Camps[0].Farmland);
        Assert.Equal(cakes, after.Camps[0].Reserve);
    }

    [Fact]
    public void TwoFieldsCostSeparateSeedsAndHoursWithoutReplacingTheHouseholdRow()
    {
        var start = Village();
        var row = new FieldPlot(0, 0, 55, 79, 2) { TendedAt = 60 };
        var camp = start.Camps![0];
        start.Camps[0] = camp with { Field = row, Reserve = [.. camp.Reserve!, new(0, new(0, 63, 63))] };
        var first = Next(start);
        var plot = Assert.Single(first.Camps![0].Farmland!);
        Assert.Equal((0, 0, 65, 89, 2, 0), (plot.GrowerId, plot.SeedPatchId, plot.SownAt,
            plot.RipeAt, plot.Yield, plot.Portions));
        Assert.Equal(Act.SowedField, first.People[0].Goal.Code);
        Assert.Equal(2, first.People[0].Fatigue);
        Assert.Equal(start.Camps[0].Reserve![1..], first.Camps[0].Reserve);

        var made = Next(first);
        Assert.Equal(Act.MadePlough, made.People[0].Goal.Code);
        Assert.Equal(new Plough(0, 66), made.Camps![0].Plough);
        Assert.Equal(0, made.Camps[0].Shelter!.Branches);
        Assert.Equal(1, first.Camps[0].Shelter!.Branches);
        var second = Next(made);
        var fields = second.Camps![0].Farmland!;
        Assert.Equal(2, fields.Count);
        Assert.NotEqual(fields[0].Site, fields[1].Site);
        Assert.All(fields, f =>
        {
            Assert.Equal(1, Site.Distance(f.Site, true));
            Assert.False(Frontier.Water(Land.Terrain(f.Site)));
            Assert.DoesNotContain(second.Patches, patch => patch.Site == f.Site);
        });
        Assert.Equal(row, second.Camps[0].Field);
        Assert.Single(second.Camps[0].Reserve!);
        Assert.Single(first.Camps[0].Farmland!);

        var worked = Next(second with { Tick = 68 });
        Assert.Equal(Act.PloughedField, worked.People[0].Goal.Code);
        Assert.Equal(1, worked.Camps![0].Plough!.Uses);
        Assert.Equal([4, 2], worked.Camps[0].Farmland!.Select(f => f.Yield));
        Assert.Equal(2, fields[0].Yield);
        Assert.Equal(worked.Events, Next(second with { Tick = 68 }).Events);

        var older = Next(start with { Rules = RuleSet.FoodTallies.Label() });
        Assert.DoesNotContain("Farmland", JsonSerializer.Serialize(older.Camps![0]));
        Assert.DoesNotContain(older.Events, e => e.Code == Act.SowedField);
    }

    [Fact]
    public void EachShiftMovesOnePortionAndTheSecondDoesNotGetAnotherHourOfShelfLife()
    {
        var sown = Next(Village());
        var camp = sown.Camps![0];
        var plot = Assert.Single(camp.Farmland!);
        sown.Camps[0] = camp with { Reserve = null };
        var first = Next(sown with { Tick = plot.RipeAt - 1 });
        Assert.Equal(Act.HarvestedField, first.People[0].Goal.Code);
        Assert.Equal(1, Assert.Single(first.Camps![0].Farmland!).Portions);
        var last = Next(first);
        var stock = last.Camps![0].Reserve!;
        Assert.Null(last.Camps[0].Farmland);
        Assert.Equal([89, 90], stock.Select(s => s.Food.PackedAt));
        Assert.All(stock, portion =>
        {
            Assert.Equal(new FarmCrop(plot.Site, 0, 65, 89), portion.Food.FarmCrop);
            Assert.Equal(137, portion.Food.SpoilsAt);
        });
        Assert.Equal(1, last.Patches[0].Portions);

        last.People[0] = last.People[0] with { Hunger = World.Hungry - 1 };
        var meal = Next(last);
        Assert.Equal(Act.CampMeal, meal.People[0].Goal.Code);
        Assert.Equal(0, meal.People[0].Hunger);
        Assert.Equal(stock[1], Assert.Single(meal.Camps![0].Reserve!));
        var spoiled = Next(meal with { Tick = 136 });
        Assert.Null(spoiled.Camps![0].Reserve);
        Assert.Single(spoiled.Events, e => e.Code == Act.CampLoss && e.Tick == 137);
    }

    [Fact]
    public void AHungryHouseholdCanEatFromItsFieldBeforeTakingAGoat()
    {
        var state = Village();
        var parent = state.People[0] with { Hunger = World.Hungry - 1 };
        var child = new Person(1, "Iris", Site, Site, 25, 0, 0, [], new(Act.InCare, "At home.", 64), 0)
        { ParentId = 0, BornAt = 40, Pursuit = new(Ambition.Build, 40), Trail = [Site] };
        state = state with { People = [parent, child], Shelters = [.. state.Shelters!, Land.Bed(Site)] };
        var herd = new GoatHerd(3, 0, 0, 60, 50, 63);
        state.Camps![0] = state.Camps[0] with
        {
            Herd = herd,
            Reserve = null,
            Farmland = [new(East, 0, 0, 34, 58, Portions: 1)]
        };
        state.Patches[0] = state.Patches[0] with { Portions = 0 };
        var after = Next(state);
        Assert.Null(after.Camps![0].Farmland);
        Assert.Equal(herd, after.Camps[0].Herd);
        Assert.Null(after.Camps[0].Reserve);
        Assert.Equal(Act.SavedShare, after.People[0].Goal.Code);
        Assert.Equal(0, after.People[0].Hunger);
        Assert.Equal(Act.Fed, Next(after).People[1].Goal.Code);
    }

    [Fact]
    public void AFullShelfLeavesTheCropInPlaceUntilItSpoils()
    {
        var state = Village();
        var camp = state.Camps![0];
        var field = new TownField(East, 0, 0, 34, 58, Portions: 2);
        state.Camps[0] = camp with
        {
            Farmland = [field, new(Site with { Y = Site.Y + 1 }, 0, 0, 35, 59, Portions: 2)],
            Reserve = [.. camp.Reserve!, new(0, new(0, 63, 63))]
        };
        var held = Next(state);
        Assert.Equal(state.Camps[0].Farmland, held.Camps![0].Farmland);
        Assert.DoesNotContain(held.Events, e => e.Code is Act.SowedField or Act.HarvestedField);
        var lost = Next(state with { Tick = 105 });
        var loss = Assert.Single(lost.Events, e => e.Code == Act.LostField);
        Assert.Contains("2 portions spoiled unpicked", loss.Detail);
        Assert.DoesNotContain(field, lost.Camps![0].Farmland!);
    }

    [Fact]
    public void TheLastUseWearsOutThePloughButTheFieldKeepsItsExtraYield()
    {
        var sown = Next(Village());
        var camp = sown.Camps![0];
        sown.Camps[0] = camp with { Plough = new(0, 40, World.PloughLife - 1) };
        var worked = Next(sown with { Tick = 68 });
        Assert.Null(worked.Camps![0].Plough);
        Assert.Single(worked.Events, e => e.Code == Act.WoreOutPlough);
        var ripe = Next(worked with { Tick = 88 });
        Assert.Equal(3, Assert.Single(ripe.Camps![0].Farmland!).Portions);
        Assert.Single(ripe.Camps[0].Reserve!, s => s.Food.FarmCrop != null);
    }

    [Theory]
    [InlineData("one meal")]
    [InlineData("no practice")]
    [InlineData("exhausted")]
    [InlineData("child due")]
    [InlineData("occupied")]
    public void ExpansionNeedsSpareFoodTimeAndFreeLand(string obstacle)
    {
        var state = Village();
        var camp = state.Camps![0];
        var p = state.People[0];
        switch (obstacle)
        {
            case "one meal": state.Camps[0] = camp with { Reserve = [camp.Reserve![0]] }; break;
            case "no practice": state.People[0] = p with { Farming = null }; break;
            case "exhausted": state.People[0] = p with { Fatigue = 23 }; break;
            case "child due":
                var child = new Person(1, "Iris", Site, Site, World.Hungry, 0, 0, [], new(Act.Born, "Born here.", 40), 0)
                { BornAt = 40, ParentId = 0, Pursuit = new(Ambition.Build, 40), Trail = [Site] };
                state = state with { People = [p, child], Shelters = [.. state.Shelters!, Land.Bed(Site)] };
                break;
            case "occupied":
                var west = Site with { X = Site.X - 1 };
                var south = Site with { Y = Site.Y + 1 };
                var other = East with { X = East.X + 1 };
                var neighbor = camp with
                {
                    Site = other,
                    Shelter = camp.Shelter! with { Site = other },
                    Reserve = null,
                    Farmland = [new(East, 0, 0, 55, 79)]
                };
                state.People[0] = p with { Home = west };
                state = state with
                {
                    Shelters = [Land.Bed(west)],
                    Camps = [camp, neighbor],
                    Patches = [state.Patches[0], new(1, "Southern pears", south, 0, 1, 12)]
                };
                break;
        }
        var after = Next(state);
        Assert.Null(after.Camps![0].Farmland);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.SowedField);
        if (obstacle == "child due") Assert.Equal(Act.CampShare, after.People[0].Goal.Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrostOrRuinTakesTheFieldBeforeAnyoneCanHarvest(bool ruin)
    {
        var state = Village();
        var camp = state.Camps![0];
        state.Camps[0] = camp with
        {
            LastUsed = 503,
            DecayHours = ruin ? 1 : 168,
            Reserve = null,
            Farmland = [new(East, 0, 0, 480, 504)],
            Plough = new(0, 481, 1)
        };
        var after = Next(state with { Tick = 503 });
        Assert.Single(after.Events, e => e.Code == Act.LostField && e.CampSite == Site);
        Assert.Null(after.Camps![0].Farmland);
        Assert.Equal(ruin, after.Camps[0].Plough == null);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.HarvestedField);
    }

    [Fact]
    public void ACheckpointCannotDuplicateAFieldGrowItOnWaterOrHarvestEarly()
    {
        var state = Next(Village());
        var camp = state.Camps![0];
        var field = Assert.Single(camp.Farmland!);
        var water = Land.Neighbors(Site).First(c => Frontier.Water(Land.Terrain(c)));
        foreach (var bad in new[]
        {
            camp with { Farmland = [field, field] },
            camp with { Farmland = [field with { Site = water }] },
            camp with { Farmland = [field with { Portions = 1 }] },
            camp with { Plough = new(0, 40, World.PloughLife) }
        })
            Assert.Throws<InvalidDataException>(() => Next(state with { Camps = [bad] }));
    }
}
