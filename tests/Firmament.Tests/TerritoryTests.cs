using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class TerritoryTests
{
    private static Snapshot Meeting(RuleSet rules = RuleSet.Territories, int residents = 2)
    {
        var state = TownHallTests.MeetingPlace(count: residents, rules: rules) with { Tick = 33 };
        var camp = state.Camps![0];
        state.Camps[0] = camp with { LastUsed = state.Tick, Woodpile = null };
        return state;
    }

    private static World Resume(Snapshot state, int workers = 1)
    {
        var world = new World(state.Seed, rules: state.Level) { DecisionWorkers = workers };
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Snapshot Advance(Snapshot state)
    {
        var world = Resume(state);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TwoResidentsNameTheSeatAndBothSpendTheHour()
    {
        var before = Meeting();
        var after = Advance(before);
        var camp = after.Camps![0];
        var territory = Assert.IsType<Territory>(camp.Territory);
        Assert.Equal(new BoundaryMark(camp.Site, 34, 0, 1), Assert.Single(territory.Claims));
        Assert.All(after.People, p => Assert.Equal(new Allegiance(camp.Site, 34), p.Allegiance));
        Assert.Equal(Act.NamedTerritory, after.People[0].Goal.Code);
        Assert.Equal(Act.BackedBoundary, after.People[1].Goal.Code);
        var decision = Assert.Single(after.Events, e => e.Code == Act.NamedTerritory);
        Assert.Equal(camp.Site, decision.CampSite);
        Assert.Contains(territory.Name, decision.Detail);
        Assert.Null(before.Camps![0].Territory);
        Assert.All(before.People, p => Assert.Null(p.Allegiance));
    }

    [Fact]
    public void LiveMapSendsTheClaimAndBothPledgesWithoutReplacingTheEarlierView()
    {
        var world = Resume(Meeting());
        var feed = new MapFeed();
        var before = feed.Read(world.Observe(), "before", null, 0);
        world.Advance();
        var change = feed.Read(world.Observe(), "after", "before", 0);
        Assert.Equal("before", change.From);
        var seat = change.Camps!.Edits[0];
        Assert.Equal(seat.Site, Assert.Single(seat.Territory!.Claims).Site);
        Assert.Equal(seat.Site, change.Detail.Allegiance!.Seat);
        Assert.Equal(seat.Site, change.People.Edits[1].Allegiance!.Seat);
        Assert.Null(before.Camps!.Added[0].Territory);
        Assert.Null(before.People.Added[1].Allegiance);
    }

    [Fact]
    public void OneFreeAdultCannotSpeakForBoth()
    {
        var before = Meeting();
        before.People[1] = before.People[1] with { Hunger = World.Hungry };
        var after = Advance(before);
        Assert.Null(after.Camps![0].Territory);
        Assert.All(after.People, p => Assert.Null(p.Allegiance));
    }

    [Fact]
    public void OnlyGroundBothVotersKnowCanBeMarkedThenWithdrawn()
    {
        var named = Advance(Meeting()) with { Tick = 39 };
        var camp = named.Camps![0];
        var next = camp.MainRoad!.Course[1];
        named.People[0] = named.People[0] with { Trail = [camp.Site, next] };
        Assert.Single(Advance(named).Camps![0].Territory!.Claims);

        named.People[1] = named.People[1] with { Trail = [camp.Site, next] };
        var extended = Advance(named);
        var marks = extended.Camps![0].Territory!.Claims;
        Assert.Equal(new BoundaryMark(next, 40, 0, 1), marks[1]);
        Assert.Contains(extended.Events, e => e.Code == Act.ExtendedBoundary && e.CampSite == camp.Site);
        Assert.Single(camp.Territory!.Claims);

        var later = Meeting() with { Tick = 207 };
        later.Camps![0] = later.Camps[0] with { Territory = extended.Camps[0].Territory, LastUsed = later.Tick };
        for (int id = 0; id < 2; id++)
            later.People[id] = later.People[id] with { Allegiance = named.People[id].Allegiance };
        var withdrawn = Advance(later);
        Assert.Equal(marks[0], Assert.Single(withdrawn.Camps![0].Territory!.Claims));
        Assert.Contains(withdrawn.Events, e => e.Code == Act.WithdrewBoundary);
    }

    [Fact]
    public void ASharedTrailAloneNoLongerJustifiesExtendingTheBoundary()
    {
        var named = Advance(Meeting(RuleSet.CommonGround)) with { Tick = 39 };
        var home = named.Camps![0];
        var next = home.MainRoad!.Course[1];
        for (int i = 0; i < 2; i++)
            named.People[i] = named.People[i] with { Trail = [home.Site, next] };

        var old = Advance(named with { Rules = RuleSet.FreightDemand.Label() });
        Assert.Contains(old.Events, e => e.Code == Act.ExtendedBoundary);
        Assert.Single(Advance(named).Camps![0].Territory!.Claims);

        var fruit = named.Patches[0] with { Id = 1, Site = next };
        named.People[0] = named.People[0] with { Memory = [.. named.People[0].Memory, new(1, 4, 38)] };
        var orchard = named with { Patches = [named.Patches[0], fruit] };
        Assert.Single(Advance(orchard).Camps![0].Territory!.Claims);
        named.People[1] = named.People[1] with { Memory = [.. named.People[1].Memory, new(1, 4, 39)] };
        var extended = Advance(orchard);
        Assert.Equal(next, extended.Camps![0].Territory!.Claims.Last().Site);
        Assert.Contains(extended.Events, e => e.Code == Act.ExtendedBoundary && e.Detail.Contains("fruit"));
    }

    [Fact]
    public void PledgedResidentsCanStockTheShelfFromAClaimedTreeBesideTheSeat()
    {
        var named = Advance(Meeting(RuleSet.CommonGround));
        var home = named.Camps![0];
        var site = home.MainRoad!.Course[1];
        var marks = home.Territory!.Claims.Add(new(site, 40, 0, 1));
        var camp = home with { Reserve = null, Territory = home.Territory with { Claims = marks } };
        var bare = named.Patches[0] with { Portions = 0, RegrowHours = 0 };
        var other = bare with { Id = 1, Site = site, Name = "Bank fruit", Portions = 2 };
        var state = named with { Tick = 40, Camps = [camp], Patches = [bare, other] };
        var old = Advance(state with { Rules = RuleSet.FreightDemand.Label() });
        Assert.DoesNotContain(old.Events, e => e.Code == Act.StockedCamp && e.Tick == 41);

        var stocked = Advance(state);
        var entry = Assert.Single(stocked.Events, e => e.Code == Act.StockedCamp && e.Tick == 41);
        Assert.Equal(1, entry.PatchId);
        Assert.Contains(home.Territory.Name, entry.Detail);
        Assert.Contains("40", entry.Detail);
        Assert.Equal(1, stocked.Patches[1].Portions);
        Assert.Equal(1, Assert.Single(stocked.Camps![0].Reserve!).Food.PatchId);
        Assert.All(stocked.People, p => Assert.Equal(0, p.Base!.PatchId));

        var parallel = Resume(state, workers: 4);
        parallel.Advance();
        Assert.Equal(stocked.Events.ToArray(), parallel.Observe().Events.ToArray());
        var usual = Advance(state with { Patches = [bare with { Portions = 2 }, other] });
        Assert.Equal(0, Assert.Single(usual.Camps![0].Reserve!).Food.PatchId);

        var noClaim = Advance(state with { Camps = [camp with { Territory = home.Territory }] });
        Assert.Null(noClaim.Camps![0].Reserve);
        var noPledge = Advance(state with { People = [.. state.People.Select(p => p with { Allegiance = null })] });
        Assert.Null(noPledge.Camps![0].Reserve);
        var last = Advance(state with { Patches = [bare, other with { Portions = 1 }] });
        Assert.Null(last.Camps![0].Reserve);
    }

    [Fact]
    public void ANewMemberCanCarryThePledgeAwayOrLeaveOverTheLocalVote()
    {
        var named = Advance(Meeting(residents: 3)) with { Tick = 39 };
        var seat = named.Camps![0].Site;
        Assert.Null(named.People[2].Allegiance);
        var joined = Advance(named);
        var pledge = new Allegiance(seat, 40);
        Assert.Equal(pledge, joined.People[2].Allegiance);
        Assert.Equal(Act.JoinedTerritory, joined.People[2].Goal.Code);

        var local = joined.People[2];
        joined.People[2] = local with { At = named.Camps[0].MainRoad!.Course[1], Base = null };
        Assert.Equal(pledge, Advance(joined).People[2].Allegiance);

        joined.People[2] = local with { Custom = new(1, 41, seat, 1, 8, seat, false) };
        var left = Advance(joined with { Tick = 45 });
        Assert.Null(left.People[2].Allegiance);
        Assert.Contains(left.Events, e => e.Code == Act.LeftTerritory && e.PersonId == 2);
    }

    [Fact]
    public void RuinEndsTheClaimButKeepsTheNameAndTheResidentsHistory()
    {
        var named = Advance(Meeting());
        var camp = named.Camps![0];
        named.Camps[0] = camp with { DecayHours = 1 };
        var after = Advance(named);
        var old = after.Camps![0].Territory!;
        Assert.Empty(old.Claims);
        Assert.Equal(camp.Territory!.Name, old.Name);
        Assert.All(after.People, p => Assert.Equal(camp.Site, p.Allegiance!.Seat));
        Assert.Contains(after.Events, e => e.Code == Act.LapsedTerritory);
    }

    [Fact]
    public void ANameOnAnOldMapIsStillReservedAfterReopening()
    {
        var before = Meeting();
        var taken = Advance(before).Camps![0].Territory!.Name;
        var home = before.Camps![0];
        var site = home.MainRoad!.Course[0];
        var old = new Camp(site, 0, 1, 15, 3, 12)
        {
            Shelter = new Frontier(before.Seed, true, true).Bed(site),
            Territory = new(taken, 12, 0, 1, [])
        };
        var state = before with { Camps = [home, old] };
        var after = Advance(state);
        var distinct = after.Camps![0].Territory!.Name;
        Assert.NotEqual(taken, distinct);
        Assert.Equal(distinct, Advance(state).Camps![0].Territory!.Name);
        after.Camps[0] = after.Camps[0] with { Territory = after.Camps[0].Territory! with { Name = taken } };
        Assert.Throws<InvalidDataException>(() => Resume(after));
    }

    [Fact]
    public void RejectForgedMarksAndMissingSeatsOnReopening()
    {
        var named = Advance(Meeting());
        var camp = named.Camps![0];
        var territory = camp.Territory!;
        var mark = territory.Claims[0];
        named.Camps[0] = camp with { Territory = territory with { Claims = [mark with { SecondId = mark.PersonId }] } };
        Assert.Throws<InvalidDataException>(() => Resume(named));
        named.Camps[0] = camp with { Territory = territory with { Claims = [mark with { Site = new(15, 15) }] } };
        Assert.Throws<InvalidDataException>(() => Resume(named));
        named.Camps[0] = camp with { Territory = null };
        Assert.Throws<InvalidDataException>(() => Resume(named));
    }

    [Fact]
    public void PreviousRulesHaveNoTerritorialStateOrActions()
    {
        var before = Advance(Meeting(RuleSet.Wagonways));
        Assert.DoesNotContain("\"Territory\"", JsonSerializer.Serialize(before.Camps![0]));
        Assert.DoesNotContain("\"Allegiance\"", JsonSerializer.Serialize(before.People[0]));
        Assert.DoesNotContain(before.Events, e => e.Code >= Act.NamedTerritory);
        before.Camps[0] = before.Camps[0] with { Territory = Advance(Meeting()).Camps![0].Territory };
        Assert.Throws<InvalidDataException>(() => Resume(before));
    }
}
