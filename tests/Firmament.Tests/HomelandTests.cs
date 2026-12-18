using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomelandTests
{
    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static Snapshot Through(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void BelaCarriesArisTallyAndTeachesUmaUnderADifferentRoof()
    {
        var world = new World(1421, rules: RuleSet.Homelands);
        var before = Through(world, 864);
        var bela = before.People.Single(p => p.Name == "Bela");
        var first = before.Camps!.Single(c => c.Site == bela.At);
        var vote = first.Tally!.Vote;
        Assert.Equal("Ari", before.People[vote.KeeperId].Name);
        Assert.False(vote.Open);
        Assert.Null(bela.Custom);

        var away = Through(world, 865);
        var custom = new CampCustom(vote.KeeperId, 865, first.Site, vote.KeeperId, vote.Since, first.Site, false);
        Assert.Equal(custom, away.People[bela.Id].Custom);
        Assert.Contains(away.Events, e => e.Tick == 865 && e.Code == Act.ReadTally && e.PersonId == bela.Id);
        var resumed = World.Restore(away);
        var next = Through(resumed, 882);
        var site = next.People[bela.Id].Base!.Site;
        Assert.Equal(10, first.Site.Distance(site, true));
        Assert.Contains(next.Events, e => e.Tick == 882 && e.Code == Act.CarriedCustom &&
            e.PersonId == bela.Id && e.CampSite == site);
        Assert.Equal(Through(world, 882).Events, next.Events);

        var lesson = Through(resumed, 3579);
        var uma = lesson.People.Single(p => p.Name == "Uma");
        Assert.Equal(bela.Id, uma.ParentId);
        Assert.Equal(site, uma.At);
        Assert.True(lesson.Camps!.Single(c => c.Site == site).Shelter!.Covered);
        Assert.Equal(Act.TaughtCustom, lesson.People[bela.Id].Goal.Code);
        Assert.Equal(Act.LearnedCustom, uma.Goal.Code);
        Assert.Equal(custom with { TeacherId = bela.Id, LearnedAt = 3579, Site = site }, uma.Custom);
        Assert.Single(lesson.Events, e => e.Code == Act.TaughtHeritage && e.PersonId == bela.Id && e.CampSite == site);
        var previous = World.Revisit(lesson, 3578, TestContext.Current.CancellationToken);
        Assert.Null(previous.People[uma.Id].Custom);
        Assert.Null(Through(new World(1421, rules: RuleSet.Seafaring), 865).People[bela.Id].Custom);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AContraryVoteProtectsTheLastPortionButOnlyAShortagePressuresTheKeeper(bool shortage)
    {
        var world = new World(1430, rules: RuleSet.Homelands);
        var before = Through(world, 674);
        var dara = before.People.Single(p => p.Name == "Dara");
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var stock = Assert.Single(before.Camps!.Single(c => c.Site == dara.At).Reserve!);
        Assert.Equal(dara.Id, stock.GathererId);
        Assert.True(gwen.Custom!.ShareLast);
        Assert.Null(dara.Pressure);

        // Bring a real carrier of the sharing vote to Dara's stocked bed
        // just before hunger forces a request. Neither ballot is prescribed.
        var people = Field<Person[]>(world, "people");
        people[gwen.Id] = gwen with
        {
            At = dara.At,
            Base = dara.Base! with { Since = before.Tick },
            Trail = dara.Trail,
            Hunger = World.Hungry - 2
        };
        var meeting = Through(world, 675);
        var local = meeting.Camps!.Single(c => c.Site == dara.At);
        Assert.Equal(new Mandate(dara.Id, 675, 1, 1), local.Mandate);
        Assert.Contains(meeting.Events, e => e.Code == Act.KeptCustom && e.PersonId == gwen.Id && e.CampSite == dara.At);
        Assert.True(meeting.Camps!.Single(c => c.Site == gwen.Custom.Origin).Mandate!.Open);

        var patches = Field<Patch[]>(world, "patches");
        int tree = dara.Base!.PatchId;
        Assert.Equal(1, patches[tree].Portions);
        if (shortage) patches[tree] = patches[tree] with { Portions = 0 };
        var denied = Through(world, 676);
        Assert.Equal(Act.Refused, denied.People[gwen.Id].Goal.Code);
        Assert.Equal(stock, Assert.Single(denied.Camps!.Single(c => c.Site == dara.At).Reserve!));
        Assert.Equal(shortage ? new Crowding(dara.At, 676, 1, 1) : null, denied.People[dara.Id].Pressure);
        Assert.Equal(shortage, denied.Events.Any(e => e.Code == Act.DisputedClaim &&
            e.PersonId == dara.Id && e.Tick == 676 && e.CampSite == dara.At));
    }
}
