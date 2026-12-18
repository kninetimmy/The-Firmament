using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TallyTests
{
    private static World Run(int seed, int hours, RuleSet rules = RuleSet.Tallies)
    {
        var world = new World(seed, rules: rules);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    [Fact]
    public void MarkingTheVoteCostsTheKeeperAnotherHour()
    {
        var world = Run(1406, 132);
        var meeting = world.Observe();
        var rae = meeting.People.Single(p => p.Name == "Rae");
        var camp = meeting.Camps!.Single(c => c.Site == rae.At);
        Assert.Equal(new Mandate(rae.Id, 132, 1, 1), camp.Mandate);
        world.Advance();
        var marked = world.Observe();
        var keeper = marked.People[rae.Id];
        Assert.Equal(rae.At, keeper.At);
        Assert.Equal(rae.Hunger + 1, keeper.Hunger);
        Assert.Equal(Act.MarkedTally, keeper.Goal.Code);
        Assert.Null(camp.Tally);
        var tally = marked.Camps!.Single(c => c.Site == rae.At).Tally;
        Assert.Equal(new CouncilTally(133, camp.Mandate!), tally);
        Assert.Single(marked.Events, e => e.Tick == 133 && e.PersonId == rae.Id &&
            e.Code == Act.MarkedTally && e.CampSite == rae.At);
    }

    [Fact]
    public void TheTallyOutlastsTheKeeperButNotTheCamp()
    {
        var world = Run(1425, 616);
        var site = new Cell(26, 18);
        var abandoned = world.Observe().Camps!.Single(c => c.Site == site);
        Assert.Null(abandoned.Mandate);
        Assert.Equal(386, abandoned.Tally!.MarkedAt);
        world.Advance();
        var ruins = world.Observe();
        var ring = ruins.Camps!.Single(c => c.Site == site);
        Assert.True(ring.IsRuin(617));
        Assert.Null(ring.Tally);
        for (int i = 617; i < 681; i++) world.Advance();
        var later = world.Observe();
        var reused = later.Camps!.Single(c => c.Site == site);
        Assert.Equal(633, reused.LastUsed);
        Assert.True(reused.IsRuin(681));
        Assert.Null(reused.Tally);
        Assert.Equal(617, Assert.Single(later.Events, e => e.Code == Act.LostTally && e.CampSite == site).Tick);
    }

    [Fact]
    public void TheNextCouncilReadsThePreviousKeepersCount()
    {
        var world = Run(1437, 1111);
        var site = new Cell(10, -14);
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var before = world.Observe();
        var ena = before.People.Single(p => p.Name == "Ena");
        var rae = before.People.Single(p => p.Name == "Rae");
        var old = new CouncilTally(893, new Mandate(ena.Id, 889, 1, 1));
        Assert.Equal(old, Bed(before).Tally);
        Assert.Null(Bed(before).Mandate);
        world.Advance();
        var vote = world.Observe();
        Assert.Equal(new Mandate(rae.Id, 1112, 0, 2), Bed(vote).Mandate);
        Assert.Equal(old, Bed(vote).Tally);
        foreach (var voter in new[] { ena, rae })
        {
            Assert.Null(voter.Custom);
            Assert.Equal(site, voter.At);
            var read = Assert.Single(vote.Events, e => e.Code == Act.ReadTally && e.Tick == 1112 &&
                e.PersonId == voter.Id && e.CampSite == site);
            Assert.Contains("Ena", read.Detail);
            Assert.Contains("893", read.Detail);
            Assert.Equal(Act.Voted, vote.People[voter.Id].Goal.Code);
        }
        world.Advance();
        Assert.Equal(new CouncilTally(1113, Bed(vote).Mandate!), Bed(world.Observe()).Tally);
    }

    [Fact]
    public void ATaughtCustomOverridesTheLocalTallyEvenWhenItCostsTheVoterAMeal()
    {
        var world = Run(1508, 963);
        var before = world.Observe();
        var una = before.People.Single(p => p.Name == "Una");
        var rae = before.People.Single(p => p.Name == "Rae");
        var site = new Cell(12, -17);
        Camp Bed(Snapshot state) => state.Camps!.Single(c => c.Site == site);
        Assert.True(Bed(before).Tally!.Vote.Open);
        var portion = Assert.Single(Bed(before).Reserve!);
        Assert.Equal(rae.Id, portion.GathererId);

        // Una normally eats at hour 970. Change only her lesson before the vote.
        Assert.Null(una.Custom);
        var other = before.Camps!.Single(c => c.Site == new Cell(10, -10));
        var rule = other.Mandate!;
        Assert.False(rule.Open);
        var people = (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        people[una.Id] = una with
        {
            Custom = new(rule.KeeperId, before.Tick, other.Site, rule.KeeperId, rule.Since, other.Site, rule.Open)
        };

        world.Advance();
        var vote = world.Observe();
        Assert.Equal(Act.Voted, vote.People[una.Id].Goal.Code);
        Assert.Equal(new Mandate(una.Id, 964, 1, 1), Bed(vote).Mandate);
        var reader = Assert.Single(vote.Events, e => e.Tick == 964 && e.CampSite == site && e.Code == Act.ReadTally);
        Assert.Equal(rae.Id, reader.PersonId);

        for (int i = 964; i < 970; i++) world.Advance();
        var after = world.Observe();
        Assert.Contains(after.Events, e => e.Tick == 970 && e.PersonId == una.Id &&
            e.Code == Act.Protected && e.CampSite == site);
        Assert.Equal(Act.Refused, after.People[una.Id].Goal.Code);
        Assert.Equal(portion, Assert.Single(Bed(after).Reserve!));
    }

    [Fact]
    public void TwoCampsReadDifferentTalliesAndAllocateTheirLastPortionsAccordingly()
    {
        var world = Run(1508, 970);
        var after = world.Observe();
        var control = Run(1508, 970, RuleSet.HarvestFirst).Observe();
        var sharing = new Cell(12, -17);
        var protectedSite = new Cell(10, -10);
        var una = after.People.Single(p => p.Name == "Una");
        var rae = after.People.Single(p => p.Name == "Rae");
        var jori = after.People.Single(p => p.Name == "Jori");

        Assert.All(control.Camps!, c => Assert.Null(c.Tally));
        Assert.Equal(Act.Refused, control.People[una.Id].Goal.Code);
        var kept = control.Camps!.Single(c => c.Site == sharing);
        Assert.Equal(new Mandate(rae.Id, 964, 1, 1), kept.Mandate);
        Assert.Equal(961, Assert.Single(kept.Reserve!).Food.PackedAt);

        var shared = after.Camps!.Single(c => c.Site == sharing);
        Assert.Equal(new Mandate(rae.Id, 964, 2, 0), shared.Mandate);
        Assert.Null(shared.Reserve);
        Assert.Contains(after.Events, e => e.Tick == 970 && e.Code == Act.Released &&
            e.PersonId == rae.Id && e.CampSite == sharing);
        Assert.Equal(Act.CampShare, una.Goal.Code);
        Assert.Equal(0, una.Hunger);
        world.Advance();
        Assert.Equal(Act.Fed, world.Observe().People.Single(p => p.Name == "Iris").Goal.Code);

        Assert.Contains(after.Events, e => e.Tick == 943 && e.Code == Act.ReadTally &&
            e.PersonId == jori.Id && e.CampSite == protectedSite);
        Assert.Contains(after.Events, e => e.Tick == 959 && e.Code == Act.Protected && e.CampSite == protectedSite);
        Assert.Contains(after.Events, e => e.Tick == 959 && e.Code == Act.Refused &&
            e.PersonId == jori.Id && e.CampSite == protectedSite);
    }
}
