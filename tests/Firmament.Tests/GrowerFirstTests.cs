using System.Reflection;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class GrowerFirstTests
{
    private static readonly Cell Reeds = new(30468, -3430);
    private const int Cai = 27;

    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Plot(Snapshot state, Cell site) => state.Camps!.Single(c => c.Site == site);

    private static FieldInfo Field(string name) =>
        typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static T State<T>(World world, string name) => (T)Field(name).GetValue(world)!;

    [Fact]
    public void CaiEatsFirstKeepsSeedAndThreeResidentsEatTheNextCrop()
    {
        var old = new World(2473, rules: RuleSet.CropStorage);
        var world = new World(2473, rules: RuleSet.GrowerFirst);
        // Ripening entries gain a note about the shelf. Everything anyone did is the same.
        static object Deed(Incident e) => (e.Tick, e.PersonId, e.Code, e.CampSite, e.Code == Act.DepletedSoil ? "" : e.Detail);
        Assert.Equal(At(old, 133).Events.Select(Deed), At(world, 133).Events.Select(Deed));

        var shelved = At(old, 134);
        Assert.Equal(Act.StoredCrop, shelved.People[Cai].Goal.Code);
        Assert.Equal(2, Plot(shelved, Reeds).Field!.Portions);
        Assert.DoesNotContain(shelved.Events, e => e.Detail.Contains("off the shelf"));

        var ripe = At(world, 134);
        Assert.Equal(3, Plot(ripe, Reeds).Field!.Portions);
        var note = Assert.Single(ValleyClock.CampEvents(ripe, Reeds, 134), e => e is { Tick: 134, Code: Act.DepletedSoil });
        Assert.Contains("Keep 3 portions off the shelf until Cai Reed has eaten from this row.", note.Detail);
        Assert.All(ripe.Events.Where(e => e.Detail.Contains("off the shelf")), e =>
            Assert.Contains(ripe.People, p => p.Base?.Site == e.CampSite && p.Farming?.SawSpoilageAt != null));
        Assert.Contains(ripe.Events, e => e.Code == Act.DepletedSoil && e.Detail.Contains("ripened with 3 portions") &&
            !e.Detail.Contains("off the shelf"));
        Assert.Equal(3, Plot(At(world, 170), Reeds).Field!.Portions);

        Assert.Equal(Act.Harvested, At(world, 171).People[Cai].Goal.Code);
        var kept = At(world, 172);
        var lot = new SeedLot(Cai, Plot(ripe, Reeds).Field!.SeedPatchId, 110, 172);
        Assert.Equal(lot, Plot(kept, Reeds).TwinSeed);
        Assert.Equal(1, Plot(kept, Reeds).Field!.Portions);

        var end = At(world, 227);
        var before = At(old, 227);
        Assert.DoesNotContain(before.Events, e => e.TwinSeed != null && e.CampSite == Reeds);
        var meals = end.Events.Where(e => e.Code == Act.Harvested && e.TwinSeed == lot).ToArray();
        Assert.Equal([209, 211, 227], meals.Select(e => e.Tick));
        Assert.Equal(3, meals.Select(e => e.PersonId).Distinct().Count());

        // Two neighbors ate Cai's stored fruit under the earlier rules. They eat
        // other stock at the same hours when it stays on the row.
        foreach (var (person, hour) in new[] { (11, 154), (54, 161) })
        {
            Assert.Single(before.Events, e => e.PersonId == person && e.Tick == hour && e is { Code: Act.CampMeal, Crop: not null });
            Assert.Single(end.Events, e => e.PersonId == person && e.Tick == hour && e is { Code: Act.CampMeal, Crop: null });
        }
    }

    [Theory]
    [InlineData("untasted row", 0, 3)]
    [InlineData("two portions", 1, 1)]
    [InlineData("four portions", 1, 3)]
    [InlineData("seed already kept", 1, 2)]
    [InlineData("grower moved away", 1, 2)]
    [InlineData("grower died", 1, 2)]
    public void ResidentsWaitOnlyWhileTheGrowerCouldStillKeepSeed(string situation, int stored, int left)
    {
        var world = new World(2473, rules: RuleSet.GrowerFirst);
        At(world, 133);
        var camps = State<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == Reeds);
        var camp = camps[index];
        var row = camp.Field!;
        var people = State<Person[]>(world, "people");
        int stranger = people.First(p => p.Base != null && p.Base.Site != Reeds).Id;
        switch (situation)
        {
            case "two portions": camps[index] = camp with { Field = row with { Yield = 2 } }; break;
            case "four portions": camps[index] = camp with { Field = row with { Yield = 4 } }; break;
            case "seed already kept":
                camps[index] = camp with { TwinSeed = new(Cai, row.SeedPatchId, 60, 100) };
                break;
            case "grower moved away": camps[index] = camp with { Field = row with { GrowerId = stranger } }; break;
            case "grower died":
                camps[index] = camp with { Field = row with { GrowerId = stranger } };
                people[stranger] = people[stranger] with
                {
                    Base = people[Cai].Base,
                    Goal = new(Act.Died, "Died of old age.", 133, null)
                };
                break;
        }
        var next = At(world, 134);
        Assert.Equal(stored, next.Events.Count(e => e is { Tick: 134, Code: Act.StoredCrop } && e.CampSite == Reeds));
        Assert.Equal(left, Plot(next, Reeds).Field!.Portions);
        bool waiting = situation is "untasted row" or "four portions";
        Assert.Equal(waiting, next.Events.Last(e => e.Code == Act.DepletedSoil && e.CampSite == Reeds)
            .Detail.Contains("until Cai Reed has eaten"));
    }

    [Fact]
    public void AGrowerWhoNeverEatsFromTheRowCanLoseTheWholeCrop()
    {
        var site = new Cell(30759, 4531);
        var old = new World(1430, rules: RuleSet.CropStorage);
        var world = new World(1430, rules: RuleSet.GrowerFirst);
        Assert.Equal(2, Plot(At(old, 425), site).Field!.Portions);
        Assert.Equal(3, Plot(At(world, 425), site).Field!.Portions);
        var loss = Assert.Single(At(world, 455).Events, e => e is { Tick: 455, Code: Act.CropFailed } && e.CampSite == site);
        Assert.Contains("3 portions lost", loss.Detail);

        // Here the shelf would not have saved the portion either.
        var earlier = At(old, 455).Events.Where(e => e.Tick == 455 && e.CampSite == site).ToArray();
        Assert.Contains(earlier, e => e is { Code: Act.CampLoss, Crop.StoredAt: 425 });
        Assert.Contains(earlier, e => e.Code == Act.CropFailed && e.Detail.Contains("2 portions lost"));
    }

    [Fact]
    public void CoraKeepsTheSeedThatAnEarlyDepositCostHer()
    {
        var site = new Cell(-30927, -5696);
        var world = World.Restore(At(new World(2339, rules: RuleSet.CropStorage), 280));
        // Her history differs well before H280 when the new rule applies from founding.
        // Change the rule here, with the same row, people and shelf as before.
        Field("rules").SetValue(world, RuleSet.GrowerFirst);
        Assert.Equal(3, Plot(At(world, 284), site).Field!.Portions);
        Assert.Equal(Act.Harvested, At(world, 285).People[32].Goal.Code);
        var kept = Plot(At(world, 286), site).TwinSeed!;
        Assert.Equal((32, 254, 286), (kept.GrowerId, kept.SownAt, kept.KeptAt));
        var next = At(world, 360);
        Assert.Single(next.Events, e => e is { Tick: 336, Code: Act.Replanted } && e.TwinSeed == kept);
        Assert.Equal(3, Plot(next, site).Field!.Portions);
    }
}
