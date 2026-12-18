using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CouncilTests
{
    private static World Run(int seed, int hours, bool councils = true)
    {
        var world = new World(seed, rules: councils ? RuleSet.Councils : RuleSet.Reserves);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    [Fact]
    public void VotingCostsBothResidentsAnHourAndChangesWhoEats()
    {
        var site = new Cell(10, -9);
        Camp Bed(Snapshot state) => state.Camps!.Single(c => c.Site == site);
        var world = Run(1427, 232);
        var before = world.Observe();
        Assert.Null(Bed(before).Mandate);
        var gwen = before.People.Single(p => p.Name == "Gwen");
        var jori = before.People.Single(p => p.Name == "Jori");
        world.Advance();
        var vote = world.Observe();
        Assert.Equal(new Mandate(gwen.Id, 233, 2, 0), Bed(vote).Mandate);
        Assert.Single(Bed(vote).Reserve!);
        foreach (var voter in new[] { gwen, jori })
        {
            var after = vote.People[voter.Id];
            Assert.Equal("Voted for keeper", after.Goal.Action);
            Assert.Equal(voter.Hunger + 1, after.Hunger);
            Assert.Equal(site, after.At);
            Assert.Contains("Gwen", after.Goal.Reason);
        }

        var resumed = World.Restore(vote);
        for (int i = 233; i < 276; i++) resumed.Advance();
        var granted = resumed.Observe();
        var entry = Assert.Single(granted.Events, e => e.Kind == "Released portion" && e.CampSite == site);
        Assert.Equal(gwen.Id, entry.PersonId);
        Assert.Equal(276, entry.Tick);
        Assert.Contains("Jori", entry.Detail);
        Assert.Null(Bed(granted).Reserve);
        Assert.Equal("Ate from camp", granted.People[jori.Id].Goal.Action);
        Assert.Equal(0, granted.People[jori.Id].Hunger);
        var privateClaim = Run(1427, 276, councils: false).Observe();
        Assert.Equal(40, privateClaim.People[jori.Id].Hunger);
        Assert.Equal(264, Assert.Single(Bed(privateClaim).Reserve!).Food.PackedAt);
        Assert.Equal(JsonSerializer.Serialize(vote), JsonSerializer.Serialize(
            World.Revisit(granted, 233, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void ADeadlockProtectsTheContributorAndTheJournalCannotInventAMajority()
    {
        var world = Run(1406, 320);
        var s = world.Observe();
        var camp = s.Camps!.Single(c => c.Site == new Cell(10, -10));
        var cora = s.People.Single(p => p.Name == "Cora");
        var dara = s.People.Single(p => p.Name == "Dara");
        Assert.Equal(new Mandate(cora.Id, 313, 1, 1), camp.Mandate);
        var vote = Assert.Single(s.Events, e => e.Tick == 313 && e.Kind == "Elected keeper");
        Assert.Contains("For: Dara. Against: Cora.", vote.Detail);
        Assert.Equal("Claim refused", dara.Goal.Action);
        Assert.Equal(312, Assert.Single(camp.Reserve!).Food.PackedAt);
        Assert.Contains(s.Events, e => e.Tick == 320 && e.PersonId == cora.Id && e.Kind == "Protected portion");
        Assert.Throws<InvalidDataException>(() => World.Restore(s with { Events = [.. s.Events.Except([vote])] }));
        s.Camps![Array.IndexOf(s.Camps!, camp)] = camp with { Mandate = new(cora.Id, 313, 2, 0) };
        Assert.Throws<InvalidDataException>(() => World.Restore(s));
    }

    [Fact]
    public void LosingTheRoofEndsTheOfficeAndTheNextCouncilCanChooseAnotherKeeper()
    {
        var world = Run(1422, 816);
        var state = world.Observe();
        var site = new Cell(10, -6);
        var events = state.Events.Where(e => e.CampSite == site && e.Kind is "Elected keeper" or "Office ended");
        Assert.Equal([486, 794, 816], events.Select(e => e.Tick));
        Assert.Equal(["Dara", "Dara", "Jori"], events.Select(e => state.People[e.PersonId].Name));
        var interim = World.Revisit(state, 794, TestContext.Current.CancellationToken);
        Assert.Null(interim.Camps!.Single(c => c.Site == site).Mandate);
        var successor = state.Camps!.Single(c => c.Site == site).Mandate;
        Assert.Equal("Jori", state.People[successor!.KeeperId].Name);
    }
}
