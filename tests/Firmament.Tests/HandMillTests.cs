using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HandMillTests
{
    private const int Miller = 62, Gatherer = 64;
    private static readonly Cell Site = new(12558, -6770);

    private static Camp Here(Snapshot state) => state.Camps!.Single(c => c.Site == Site);

    private static Snapshot Next(Snapshot state, Camp camp)
    {
        int index = Array.FindIndex(state.Camps!, c => c.Site == Site);
        state.Camps![index] = camp;
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AResidentWhoHasDriedFruitMakesAMillAndKeepsOneCakeOnTheShelf()
    {
        var world = DeepState.Control(1407, RuleSet.TownCenters, 75);
        var before = world.Observe();
        var shelf = Here(before).Reserve!;
        Assert.Equal(2, Here(before).Shelter!.Branches);
        Assert.Equal(1, before.People[Miller].Drying!.Practice);
        world.Advance();
        var built = world.Observe();
        Assert.Equal(new HandMill(Miller, 76), Here(built).HandMill);
        Assert.Equal(1, Here(built).Shelter!.Branches);
        Assert.Equal(shelf, Here(built).Reserve);
        Assert.Equal(Act.BuiltHandMill, built.People[Miller].Goal.Code);
        Assert.Equal(before.People[Miller].Fatigue + 2, built.People[Miller].Fatigue);

        world.Advance();
        var after = world.Observe();
        var camp = Here(after);
        var cake = shelf[0] with { Food = shelf[0].Food with { DriedAt = 77, MillerId = Miller } };
        Assert.Equal((Gatherer, 66, 114L), (cake.GathererId, cake.Food.PackedAt, shelf[0].Food.SpoilsAt));
        Assert.Equal(402, cake.Food.SpoilsAt);
        Assert.Equal([shelf[1], shelf[2], cake], camp.Reserve!);
        Assert.Equal(0, camp.Shelter!.Branches);
        Assert.Equal(new HandMill(Miller, 76, 1), camp.HandMill);
        Assert.Equal(built.People[Miller].Fatigue + 2, after.People[Miller].Fatigue);
        var work = Assert.Single(after.Events, e => e.Code == Act.MilledFood && e.CampSite == Site);
        Assert.True(World.IsSettlementEvent(work));
        Assert.Contains("402 instead of hour 114", work.Detail);

        var reopened = World.Restore(after);
        while (reopened.ReadJournal().Tick < 114) reopened.Advance();
        var later = reopened.Observe();
        Assert.Contains(cake, Here(later).Reserve!);
        later.People[Miller] = later.People[Miller] with { Hunger = World.Hungry - 1 };
        var meal = Next(later, Here(later) with { Reserve = [cake] });
        Assert.Equal(Act.CampMeal, meal.People[Miller].Goal.Code);
        Assert.Equal(0, meal.People[Miller].Hunger);
        Assert.DoesNotContain(cake, Here(meal).Reserve ?? []);

        var earlier = DeepState.Control(1407, RuleSet.FoodTallies, 77).Observe();
        Assert.Equal(shelf, Here(earlier).Reserve);
        Assert.DoesNotContain("HandMill", JsonSerializer.Serialize(Here(earlier)));
        Assert.DoesNotContain("MillerId", JsonSerializer.Serialize(Here(earlier)));
    }

    [Fact]
    public void TheCakeStillSpoilsFourteenDaysFromPicking()
    {
        var state = DeepState.Control(1407, RuleSet.TownCenters, 77).Observe();
        var camp = Here(state);
        var cake = Assert.Single(camp.Reserve!, s => s.Food.MillerId == Miller);
        // Isolate the last hour on the shelf without intervening meals or a roof collapse.
        var last = state with { Tick = cake.Food.PackedAt + 14 * 24 - 1 };
        var after = Next(last, camp with { LastUsed = last.Tick, Reserve = [cake] });
        Assert.DoesNotContain(cake, Here(after).Reserve ?? []);
        Assert.Contains(after.Events, e => e.Tick == 402 && e.Code == Act.CampLoss && e.CampSite == Site &&
            e.PersonId == Gatherer && e.PatchId == cake.Food.PatchId);
    }

    [Fact]
    public void AFieldCropComesFirstAndItsAgeAndContributorSurviveTheLastUse()
    {
        var state = DeepState.Control(1407, RuleSet.TownCenters, 76).Observe();
        var camp = Here(state);
        var shelf = camp.Reserve!;
        var row = shelf[0] with { Food = shelf[0].Food with { Crop = new(Site, Gatherer, 40, 64, Gatherer, 66, 35) } };
        var field = shelf[1] with
        {
            Food = shelf[1].Food with { FarmCrop = new(new(Site.X + 1, Site.Y), Gatherer, 46, 70) },
            TradedAt = 76
        };
        var after = Next(state, camp with
        {
            HandMill = new(Miller, 73, World.MillLife - 1),
            Reserve = [row, field, shelf[2]]
        });
        var cake = field with { Food = field.Food with { DriedAt = 77, MillerId = Miller } };
        Assert.Equal(70 + 14 * 24, cake.Food.SpoilsAt);
        Assert.Equal([row, shelf[2], cake], Here(after).Reserve!);
        Assert.Null(Here(after).HandMill);
        Assert.Contains(after.Events, e => e.Tick == 77 && e.CampSite == Site && e.Code == Act.WoreOutMill);
    }

    [Fact]
    public void IdenticalPortionsCostSeparateLoads()
    {
        var state = DeepState.Control(1407, RuleSet.TownCenters, 76).Observe();
        var camp = Here(state);
        var portion = camp.Reserve![0];
        var result = Here(Next(state, camp with { Reserve = [portion, portion, camp.Reserve[2]] }));
        Assert.Equal(portion, result.Reserve![0]);
        Assert.Single(result.Reserve, s => s.Food.MillerId != null);
        Assert.Equal(1, result.HandMill!.Uses);
    }

    [Theory]
    [InlineData("last portion")]
    [InlineData("already dried")]
    [InlineData("expired")]
    [InlineData("hungry neighbor")]
    [InlineData("only roof pole")]
    [InlineData("open roof")]
    public void UnsuitableFoodOrAnEarlierClaimLeavesTheMillIdle(string reason)
    {
        var state = DeepState.Control(1407, RuleSet.TownCenters, 76).Observe();
        var camp = Here(state);
        var shelf = camp.Reserve!;
        var bed = camp.Shelter!;
        switch (reason)
        {
            case "last portion": camp = camp with { Reserve = [shelf[0]] }; break;
            case "already dried":
                var dried = shelf[0] with { Food = shelf[0].Food with { DriedAt = 74, MillerId = Miller } };
                camp = camp with { Reserve = [shelf[2], dried] };
                break;
            case "expired":
                var old = shelf[0] with { Food = new(shelf[0].Food.PatchId, 29, 29) };
                camp = camp with { Reserve = [old, shelf[2]] };
                break;
            case "hungry neighbor":
                state.People[Gatherer] = state.People[Gatherer] with { Hunger = World.Hungry - 1 };
                break;
            case "only roof pole":
                camp = camp with { Shelter = bed with { Branches = 0 }, Woodpile = [new(Gatherer, Site, 74)] };
                break;
            case "open roof": camp = camp with { Shelter = bed with { Parts = bed.Parts[..^1] } }; break;
            default: throw new ArgumentOutOfRangeException(nameof(reason));
        }
        var after = Next(state, camp);
        Assert.Equal(camp.HandMill, Here(after).HandMill);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.MilledFood && e.CampSite == Site);
        if (reason == "expired")
            Assert.Contains(after.Events, e => e.Tick == 77 && e.Code == Act.CampLoss && e.CampSite == Site);
        if (reason == "hungry neighbor") Assert.Equal(Act.CampMeal, after.People[Gatherer].Goal.Code);
        if (reason == "only roof pole") Assert.Equal(camp.Woodpile, Here(after).Woodpile);
    }

    [Fact]
    public void RuinLosesTheMillAndAResumeRejectsExhaustedTools()
    {
        var state = DeepState.Control(1407, RuleSet.TownCenters, 76).Observe();
        var camp = Here(state);
        var after = Next(state, camp with { DecayHours = 1 });
        Assert.Null(Here(after).HandMill);
        Assert.Contains(after.Events, e => e.Tick == 77 && e.CampSite == Site && e.Code == Act.LostMill);
        var exhausted = camp with { HandMill = new(Miller, 72, World.MillLife) };
        Assert.Throws<InvalidDataException>(() => Next(state, exhausted));
    }
}
