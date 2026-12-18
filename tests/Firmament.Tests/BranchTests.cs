using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class BranchTests
{
    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static Snapshot Through(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void ZevFillsOneSkinAndDrinksItOnTheDryStretch()
    {
        var world = new World(1430, rules: RuleSet.Branches);
        var filled = Through(world, 286);
        var zev = filled.People.Single(p => p.Name == "Zev");
        Assert.Equal(Act.FilledSkin, zev.Goal.Code);
        Assert.Equal(new Cell(11, -14), zev.Trek!.WaterFrom);
        var resumed = World.Restore(filled);
        var thirsty = Through(resumed, 300).People[zev.Id];
        Assert.Equal(45, thirsty.Thirst);
        Assert.Equal(zev.Trek.WaterFrom, thirsty.Trek!.WaterFrom);
        var drank = Through(resumed, 301).People[zev.Id];
        Assert.Equal(thirsty.At, drank.At);
        Assert.Equal(Act.Drank, drank.Goal.Code);
        Assert.Equal(0, drank.Thirst);
        Assert.Null(drank.Trek!.WaterFrom);
        Assert.Equal(Through(world, 302).Events, Through(resumed, 302).Events);
        var old = Through(new World(1430, rules: RuleSet.Homesteads), 302);
        Assert.DoesNotContain(old.Events, e => e.Code == Act.FilledSkin);
    }

    [Fact]
    public void LioLeavesFoodAndAResidentBehindAndWinsANewBed()
    {
        var world = new World(1421, rules: RuleSet.Branches);
        var departure = Through(world, 746);
        var lio = departure.People.Single(p => p.Name == "Lio");
        var trek = Assert.IsType<Trek>(lio.Trek);
        Assert.True(trek.FromCamp);
        Assert.Equal(new Cell(14, 18), trek.From);
        Assert.Equal(1, departure.Patches[trek.Food!.PatchId].Portions);
        var resumed = World.Restore(departure);
        var settled = Through(resumed, 763);
        var site = new Cell(12, 26);
        var camp = settled.Camps!.Single(c => c.Site == site);
        Assert.Equal(new BranchOrigin(trek.From, 746, 763, lio.Id, null), camp.Origin);
        Assert.Equal(site, settled.People[lio.Id].Base?.Site);
        Assert.Equal(trek.From, settled.People.Single(p => p.Name == "Bela").Base?.Site);
        Assert.Contains(settled.Events, e => e.PersonId == lio.Id && e.Tick == 762 && e.Code == Act.Ate);
        Assert.Equal(JsonSerializer.Serialize(Through(world, 763)), JsonSerializer.Serialize(settled));
        var before = World.Revisit(settled, 762, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(before.Camps!, c => c.Site == site);
        var forged = camp with { Origin = camp.Origin! with { DepartedAt = 700 } };
        var altered = settled.Camps!.Select(c => c.Site == site ? forged : c).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(settled with { Camps = altered }));
    }

    [Fact]
    public void TheLastResidentCannotLaunchABranch()
    {
        var world = new World(1421, rules: RuleSet.Branches);
        var state = Through(world, 745);
        var lio = state.People.Single(p => p.Name == "Lio");
        var people = Field<Person[]>(world, "people");
        foreach (var p in people)
            if (p.Id != lio.Id && p.Base?.Site == lio.At) people[p.Id] = p with { Base = null };
        Assert.False(Through(world, 746).People[lio.Id].Trek?.FromCamp == true);
    }

    [Fact]
    public void AVisitorCanJoinTheFounderWhenTheCampCanSpareTwoMeals()
    {
        // Stage Ana at Lio's bed with a stored surplus. Both still have to
        // cross the ground, inspect the new site and agree on the bed.
        var world = new World(1421, rules: RuleSet.Branches);
        Through(world, 745);
        var people = Field<Person[]>(world, "people");
        var lio = people.Single(p => p.Name == "Lio");
        var ana = people.Single(p => p.Name == "Ana");
        people[ana.Id] = ana with
        {
            At = lio.At,
            Trail = lio.Trail,
            Hunger = lio.Hunger,
            Thirst = lio.Thirst,
            Fatigue = 0,
            LastTrekAt = null,
            Provision = null
        };
        var camps = Field<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == lio.At);
        int patch = lio.Base!.PatchId;
        var older = new CampPortion(lio.Id, new(patch, 728, 728));
        var newer = new CampPortion(lio.Id, new(patch, 730, 730));
        camps[index] = camps[index] with { Reserve = [older, newer] };

        var start = Through(world, 746);
        Assert.Equal(ana.Id, start.People[lio.Id].Trek!.PartnerId);
        Assert.Equal(lio.Id, start.People[ana.Id].Trek!.PartnerId);
        Assert.Equal(730, start.People[lio.Id].Trek!.Food!.PackedAt);
        Assert.Equal(746, start.People[ana.Id].Trek!.Food!.PackedAt);
        Assert.Equal(1, start.Patches[patch].Portions);
        Assert.Equal(older, Assert.Single(start.Camps![index].Reserve!));
        var settled = Through(world, 763);
        var bed = Assert.Single(settled.Camps!, c => c.Origin?.PartnerId == ana.Id);
        Assert.Equal(lio.Id, bed.Origin!.LeaderId);
        Assert.Equal(bed.Site, settled.People[ana.Id].Base?.Site);
        Assert.Equal(bed.Site, settled.People[lio.Id].Base?.Site);
        Assert.Equal(lio.At, settled.People.Single(p => p.Name == "Bela").Base?.Site);
    }

    [Fact]
    public void FinnTakesRoanAndPiaPacksAnExistingPortionWithoutRenewingIt()
    {
        var world = new World(1422, rules: RuleSet.Branches);
        var settled = Through(world, 1847);
        var finn = settled.People.Single(p => p.Name == "Finn");
        var roan = settled.People.Single(p => p.Name == "Roan");
        Assert.Equal(new Cell(6, -30), finn.Base?.Site);
        Assert.Equal(finn.At, roan.At);
        Assert.Equal(finn.Id, roan.Caregiver?.PersonId ?? roan.ParentId);
        Assert.Equal(Act.InCare, roan.Goal.Code);
        Assert.Equal(new Cell(8, -2), settled.People.Single(p => p.Name == "Cora").Base?.Site);

        var source = new Cell(14, 26);
        var stock = Through(world, 3120).Camps!.Single(c => c.Site == source).Reserve!;
        Assert.Contains(stock, s => s.Food.PackedAt == 3120);
        var departure = Through(world, 3121);
        var packed = departure.People.Single(p => p.Name == "Pia").Trek!.Food!;
        Assert.Equal(3120, packed.PackedAt);
        Assert.Null(packed.StoredAt);
        Assert.Equal(3144, packed.SpoilsAt);
        var left = departure.Camps!.Single(c => c.Site == source).Reserve!;
        Assert.NotEmpty(left);
        Assert.DoesNotContain(left, s => s.Food.PackedAt == 3120);
    }

    [Fact]
    public void ANewSettlementCanSendOutItsOwnFounderWhileAllThreeStayInhabited()
    {
        var state = Through(new World(1423, rules: RuleSet.Branches), 9813);
        var first = new Cell(38, 7);
        var second = new Cell(51, 15);
        var third = new Cell(43, 10);
        var middle = state.Camps!.Single(c => c.Site == second);
        Assert.Equal(first, middle.Origin!.From);
        Assert.Equal(5455, middle.Origin.SettledAt);
        Assert.Equal(168, middle.DecayHours);
        var last = state.Camps!.Single(c => c.Site == third);
        Assert.Equal(second, last.Origin!.From);
        Assert.Equal(9793, last.Origin.DepartedAt);
        Assert.Equal(state.Tick, last.Origin.SettledAt);
        foreach (var site in new[] { first, second, third })
        {
            Assert.False(state.Camps!.Single(c => c.Site == site).IsRuin(state.Tick));
            Assert.Contains(state.People, p => p.Base?.Site == site);
        }
    }
}
