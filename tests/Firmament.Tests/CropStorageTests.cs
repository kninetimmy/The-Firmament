using System.Reflection;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class CropStorageTests
{
    private static readonly Cell Site = new(-30935, -5694);
    private static readonly CropSource First = new(Site, 118, 125, 149, 124, 149, 124);

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Shelf(Snapshot state) => state.Camps!.Single(c => c.Site == Site);

    private static T State<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void DaraStoresOneOfDinasTwoPortionsAndDinaEatsItAsPay()
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        var old = new World(2339, rules: RuleSet.Fertility);
        var before = At(world, 148);
        Assert.Equal(At(old, 148).Events, before.Events);
        Assert.Equal(124, before.People[124].Farming!.SawSpoilageAt);
        Assert.Null(old.Observe().People[124].Farming!.SawSpoilageAt);
        Assert.Contains(before.Events, e => e is { Tick: 124, PersonId: 124, Code: Act.CropFailed });
        Assert.Equal(2, Shelf(At(old, 149)).Field!.Portions);

        var stored = At(world, 149);
        var camp = Shelf(stored);
        Assert.Equal(1, camp.Field!.Portions);
        Assert.Equal(3, camp.Reserve!.Length);
        var portion = Assert.Single(camp.Reserve, s => s.Food.Crop != null);
        Assert.Equal(First, portion.Food.Crop);
        Assert.Equal(149, portion.Food.PackedAt);
        Assert.Equal(197, portion.Food.SpoilsAt);
        Assert.Equal(Act.StoredCrop, stored.People[124].Goal.Code);
        Assert.Equal(before.People[124].Fatigue + 2, stored.People[124].Fatigue);
        Assert.Equal(before.People[124].Farming, stored.People[124].Farming);
        Assert.Equal(before.People[124].Hunger + 1, stored.People[124].Hunger);
        Assert.Equal(355, (int)Act.StoredCrop);
        Assert.Equal(First, At(world, 157).People[118].Wage!.Food.Crop);
        var eaten = At(world, 158);
        Assert.Null(eaten.People[118].Wage);
        Assert.Equal(0, eaten.People[118].Hunger);
        var without = At(old, 158);
        Assert.Equal(22, without.People[118].Hunger);
        Assert.DoesNotContain(without.Events, e => e.Crop != null);
        var trail = ValleyClock.CampEvents(eaten, Site, 158).Where(e => e.Crop == First).ToArray();
        Assert.Equal([Act.StoredCrop, Act.CampMeal], trail.Select(e => e.Code));
        Assert.All(trail, e => Assert.True(World.IsSettlementEvent(e)));
        Assert.Single(ValleyClock.CampEvents(eaten, Site, 149), e => e.Crop == First);
        Assert.DoesNotContain(Shelf(eaten).Reserve!, s => s.Food.Crop == First);
        Assert.Equal(eaten.Events, At(World.Restore(stored), 158).Events);
        var bad = stored.Camps!.Select(c => c.Site != Site ? c : c with
        {
            Reserve = [.. camp.Reserve.Select(s => s != portion ? s :
                s with { Food = s.Food with { Crop = First with { RipeAt = 150 } } })]
        }).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(stored with { Camps = bad }));
    }

    [Theory]
    [InlineData("no lesson")]
    [InlineData("meal due")]
    [InlineData("last slot claimed")]
    [InlineData("full")]
    public void ASparePortionNeedsExperienceTimeAndShelfSpace(string obstacle)
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        var before = At(world, 148);
        var residents = State<Person[]>(world, "people");
        var camp = Shelf(before);
        switch (obstacle)
        {
            case "no lesson":
                residents[124] = residents[124] with { Farming = null };
                break;
            case "meal due":
                residents[118] = residents[118] with { Hunger = World.Hungry - 1 };
                break;
            case "last slot claimed":
                int patch = residents[118].Base!.PatchId;
                var patches = State<Patch[]>(world, "patches");
                patches[patch] = patches[patch] with { Portions = 3 };
                break;
            case "full":
                var camps = State<List<Camp>>(world, "camps");
                camps[camps.FindIndex(c => c.Site == Site)] = camp with
                {
                    Reserve = [new(118, new(camp.Field!.SeedPatchId, 147, 147)), .. camp.Reserve!]
                };
                break;
        }
        var next = At(world, 149);
        Assert.DoesNotContain(next.Events, e => e.Code == Act.StoredCrop);
        Assert.Equal(2, Shelf(next).Field!.Portions);
        if (obstacle == "meal due") Assert.Equal(Act.CampMeal, next.People[118].Goal.Code);
        if (obstacle == "last slot claimed") Assert.Equal(Act.StockedCamp, next.People[118].Goal.Code);
        if (obstacle is "full" or "last slot claimed") Assert.Equal(3, Shelf(next).Reserve!.Length);
    }

    [Fact]
    public void YaraKeepsPairedSeedEvenWhenThereIsRoomForFood()
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        var before = At(world, 364);
        var grower = before.People[173];
        Assert.Equal(142, grower.Farming!.SawSpoilageAt);
        var camps = State<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == grower.At);
        var camp = camps[index];
        Assert.Equal(2, camp.Field!.Portions);
        camps[index] = camp with { Reserve = camp.Reserve![..2] };
        var next = At(world, 365);
        Assert.Equal(Act.KeptSeed, next.People[173].Goal.Code);
        Assert.Equal(1, next.Camps![index].Field!.Portions);
        Assert.Equal(365, next.Camps[index].TwinSeed!.KeptAt);
    }

    [Fact]
    public void AnEarlierDepositCanLeaveTooLittleForSeedAfterTheFirstMeal()
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        var fork = World.Restore(At(world, 280));
        var people = State<Person[]>(fork, "people");
        var lesson = people[32].Farming!;
        Assert.True(lesson.PickFirst);
        Assert.Equal(254, lesson.SawSpoilageAt);
        // Keep the earlier rule about eating from the row; withhold only storage.
        people[32] = people[32] with { Farming = lesson with { SawSpoilageAt = null } };
        var site = new Cell(-30927, -5696);
        Camp AfterMeal(World run) => At(run, 285).Camps!.Single(c => c.Site == site);
        Assert.Equal(1, AfterMeal(world).Field!.Portions);
        Assert.Equal(2, AfterMeal(fork).Field!.Portions);
        Assert.Equal(Act.Harvested, world.Observe().People[32].Goal.Code);
        Assert.Equal(Act.Harvested, fork.Observe().People[32].Goal.Code);
        Assert.Equal(Act.KeptSeed, At(fork, 286).People[32].Goal.Code);
        var actual = At(world, 302);
        Assert.DoesNotContain(actual.Events, e => e.PersonId == 32 && e.Code == Act.KeptSeed && e.Tick > 280);
        Assert.Single(actual.Events, e => e is { Tick: 302, Code: Act.CampLoss, Crop.StoredAt: 281, PersonId: 32 });
    }

    [Fact]
    public void PickingLaterBuysNoExtraHoursAndOnlyTheDriedPortionSurvives()
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        var site = new Cell(-30931, -5695);
        Camp Plot(int tick) => At(world, tick).Camps!.Single(c => c.Site == site);
        var shelf = Plot(152).Reserve!.Where(s => s.Food.Crop != null).ToArray();
        Assert.Equal([151, 152], shelf.Select(s => s.Food.PackedAt));
        Assert.All(shelf, s =>
        {
            Assert.Equal(138, s.Food.Crop!.RipeAt);
            Assert.Equal(186, s.Food.SpoilsAt);
            Assert.Equal(162, (s.Food with { StoredAt = null }).SpoilsAt);
            Assert.Equal(474, new ClayPot(135, site, 120, Portion: s).SpoilsAt);
        });
        var dried = Assert.Single(Plot(186).Reserve!, s => s.Food.Crop != null);
        Assert.Equal(shelf[0].Food.Crop, dried.Food.Crop);
        Assert.Equal(474, dried.Food.SpoilsAt);
        var log = At(world, 204).Events;
        Assert.Single(log, e => e is { Tick: 186, Code: Act.CampLoss } && e.Crop == shelf[1].Food.Crop);
        Assert.Single(log, e => e is { Tick: 204, Code: Act.FedHerd } && e.Crop == shelf[0].Food.Crop);
    }
}
