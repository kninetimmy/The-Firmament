using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class ConstructionTests
{
    private static readonly Cell Site = new(15088, -7628);

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Bed(Snapshot state) => state.Camps!.Single(c => c.Site == Site);

    private static void ChangeCamp(World world, Cell site, Func<Camp, Camp> change)
    {
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(world)!;
        int index = camps.FindIndex(c => c.Site == site);
        camps[index] = change(camps[index]);
    }

    [Fact]
    public void PublishedWorkBelongsToTheSettlementAndNotToOlderHistories()
    {
        Act[] actions =
        [
            Act.MouldedBricks, Act.FiredBricks, Act.GroundCement, Act.PouredConcrete, Act.RaisedWindbreak,
            Act.GatheredSand, Act.CastGlass, Act.FittedGlass, Act.RefittedGlass, Act.ShatteredGlass, Act.LostWindbreak
        ];
        Assert.Equal(Enumerable.Range(302, 11), actions.Select(a => (int)a));
        var old = new World().Observe();
        foreach (var code in actions)
        {
            var incident = new Incident(0, 0, code, "Worked on a windbreak.");
            Assert.True(World.IsSettlementEvent(incident));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, incident] }));
        }

        var prior = new World(2326, rules: RuleSet.Textiles);
        var world = new World(2326, rules: RuleSet.Construction);
        Assert.Equal(Reach(prior, 437).Events, Reach(world, 437).Events);
        var before = Bed(Reach(prior, 438));
        Assert.False(JsonSerializer.SerializeToElement(before).TryGetProperty(nameof(Camp.Windbreak), out _));
        var start = Reach(world, 438);
        Assert.Equal(Act.MouldedBricks, start.People[49].Goal.Code);
        Assert.Equal(new BankClayLoad(49, new(15089, -7628), 438), Bed(start).Windbreak!.Clay);
    }

    [Fact]
    public void ThePitUsesTwoDifferentSparePolesAndNeverBurnsTheRoofReserve()
    {
        var world = new World(2326, rules: RuleSet.Construction);
        var waiting = Reach(world, 555);
        var pile = Bed(waiting).Woodpile!;
        Assert.Equal(436, waiting.People[49].LastPotFiredAt);
        Assert.Equal([81, 545], pile.Select(p => p.StoredAt));
        var shortOfFuel = World.Restore(waiting);
        ChangeCamp(shortOfFuel, Site, c => c with { Woodpile = [pile[0]] });
        var stalled = Bed(Reach(shortOfFuel, 558));
        Assert.Null(stalled.Windbreak!.Bricks);
        Assert.Equal(pile[0], Assert.Single(stalled.Woodpile!));

        var poured = Reach(world, 558);
        var job = Bed(poured).Windbreak!;
        Assert.Equal(new KilnBatch(49, 556, 436, pile[1]), job.Bricks);
        Assert.Equal(new MasonryWork(49, 557), job.Cement);
        Assert.Equal(new MasonryWork(49, 558), job.Footing);
        Assert.Equal(new Cell(15090, -7628), job.Water);
        Assert.Equal(pile[0], Assert.Single(Bed(poured).Woodpile!));
        Assert.Null(Bed(Reach(world, 581)).Windbreak!.Wall);
        var built = Reach(world, 582);
        Assert.Equal(Act.RaisedWindbreak, built.People[89].Goal.Code);
        Assert.Equal(82, built.People[89].Lesson!.Tick);
        var ready = Bed(Reach(world, 693));
        Assert.Equal(new MasonryWork(89, 582), ready.Windbreak!.Wall);
        Assert.Equal(new MasonryWork(49, 658), ready.Windbreak.Sand);
        var cooling = Reach(world, 694);
        Assert.Equal(new KilnBatch(49, 694, 436, ready.Woodpile![1]), Bed(cooling).Windbreak!.Glass);
        Assert.Equal(pile[0], Assert.Single(Bed(cooling).Woodpile!));
        var firings = ValleyClock.CampEvents(cooling, Site, 694)
            .Where(e => e.Code is Act.FiredBricks or Act.CastGlass);
        Assert.Equal([pile[1].Tree, ready.Woodpile[1].Tree], firings.Select(e => e.Tree!.Value));
        Assert.Null(Bed(Reach(world, 705)).Windbreak!.Fitted);
    }

    [Fact]
    public void ASealedWindowChangesSleepAndTheNewRoofNeedsTheSamePaneResealed()
    {
        var world = new World(2326, rules: RuleSet.Construction);
        var sealedBed = Reach(world, 706);
        var fit = Bed(sealedBed).Windbreak!;
        Assert.Equal(new MasonryWork(89, 706), fit.Fitted);
        Assert.Equal(23, sealedBed.People[89].Fatigue);

        // Only the seal differs. The same resident sleeps under the same roof.
        var draught = World.Restore(sealedBed);
        ChangeCamp(draught, Site, c => c with { Windbreak = fit with { Fitted = null } });
        var exposed = Reach(draught, 707).People[89];
        var sheltered = Reach(world, 707).People[89];
        Assert.Equal((Act.SleepUnderRoof, 11), (exposed.Goal.Code, exposed.Fatigue));
        Assert.Equal((Act.SleepUnderRoof, 7), (sheltered.Goal.Code, sheltered.Fatigue));
        Assert.Contains("glazed at hour 706", sheltered.Goal.Reason);

        var renewed = Bed(Reach(world, 715));
        Assert.Equal(715, renewed.Shelter!.Parts[^1].Tick);
        Assert.Equal(fit, renewed.Windbreak);
        var repaired = Reach(world, 716);
        Assert.Equal(Act.RefittedGlass, repaired.People[42].Goal.Code);
        Assert.Equal(fit with { Fitted = new(42, 716) }, Bed(repaired).Windbreak);
        Assert.Null(Bed(repaired).Woodpile);
    }

    [Fact]
    public void RewordingSleepDoesNotCreateAnotherCampVisit()
    {
        var world = new World(2326, rules: RuleSet.Construction);
        var before = Reach(world, 713);
        var people = (Person[])typeof(World).GetField("people", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(world)!;
        var sleeper = people[42];
        Assert.Equal(Act.SleepUnderRoof, sleeper.Goal.Code);
        Assert.Equal(706, sleeper.Goal.GlazedAt);
        people[42] = sleeper with { Fatigue = 65, Goal = sleeper.Goal with { Reason = "Sleeping behind glass." } };
        var after = Reach(world, 714);
        Assert.Equal(sleeper.Goal.Since, after.People[42].Goal.Since);
        Assert.DoesNotContain(after.IncidentsFrom(before.IncidentCount), e => e.PersonId == 42 && e.Code == Act.SleepUnderRoof);
        var changed = Reach(world, 717);
        Assert.Equal(717, changed.People[42].Goal.Since);
        Assert.Null(changed.People[42].Goal.GlazedAt);
        Assert.Equal(5, changed.People[42].Fatigue);
    }

    [Fact]
    public void AChangedSealUpdatesTheRateDuringOneLongSleep()
    {
        var world = new World(2326, rules: RuleSet.Construction);
        Reach(world, 713);
        var people = (Person[])typeof(World).GetField("people", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(world)!;
        people[42] = people[42] with { Fatigue = 65 };
        var warm = Reach(world, 716).People[42];
        Assert.Equal(17, warm.Fatigue);
        Assert.Contains("sixteen fatigue", warm.Goal.Reason);
        var draught = Reach(world, 717).People[42];
        Assert.Equal(5, draught.Fatigue);
        Assert.Equal(Act.SleepUnderRoof, draught.Goal.Code);
        Assert.Contains("twelve fatigue", draught.Goal.Reason);
    }

    [Fact]
    public void ReplayFromTheCoolingPaneKeepsTheWallWhenTheRoofAndFoodAreLost()
    {
        var world = new World(2326, rules: RuleSet.Construction);
        var replay = World.Restore(Reach(world, 694));
        var supplied = Reach(world, 1362);
        Assert.Equal(784, Assert.Single(Bed(supplied).Woodpile!).StoredAt);
        var control = World.Restore(supplied);
        var renewed = Bed(Reach(control, 1387));
        Assert.Equal(1363, renewed.Shelter!.Parts[^1].Tick);
        Assert.Equal(1364, renewed.Windbreak!.Fitted!.Tick);
        Assert.Equal(694, renewed.Windbreak.Glass!.Tick);
        Assert.Equal(3, renewed.Reserve!.Length);
        var past = World.Revisit(control.Observe(), 716, TestContext.Current.CancellationToken);
        Assert.Equal(new MasonryWork(42, 716), Bed(past).Windbreak!.Fitted);

        // Withhold only the last pole before the renewal decision in both runs.
        Reach(replay, 1362);
        ChangeCamp(world, Site, c => c with { Woodpile = null });
        ChangeCamp(replay, Site, c => c with { Woodpile = null });
        var before = Bed(Reach(world, 1386));
        Assert.Equal(3, before.Reserve!.Length);
        var state = Reach(world, 1387);
        var after = Bed(state);
        Assert.False(after.Shelter!.Covered);
        Assert.Equal(before.Shelter!.Parts[..^1], after.Shelter.Parts);
        Assert.Null(after.Reserve);
        Assert.Equal(before.Workshop, after.Workshop);
        Assert.Equal(before.Windbreak! with
        {
            Glass = null,
            Fitted = null,
            Sand = null,
            LastBreak = new(49, 1387)
        }, after.Windbreak);
        var loss = ValleyClock.CampEvents(state, Site, 1387).Where(e => e.Tick == 1387).ToArray();
        Assert.Single(loss, e => e.Code == Act.ShatteredGlass && e.Detail.Contains("hour 694"));
        Assert.Equal(3, loss.Count(e => e.Code == Act.CampLoss));
        var resumed = Reach(replay, 1387);
        Assert.Equal(state.Events, resumed.Events);
        Assert.Equal(JsonSerializer.Serialize(state with { Events = [] }), JsonSerializer.Serialize(resumed with { Events = [] }));

        // A failed covering is not abandonment. Let the same site reach its ruin deadline.
        ChangeCamp(world, Site, c => c with { LastUsed = state.Tick + 1 - c.DecayHours });
        var ruins = Reach(world, 1388);
        Assert.Null(Bed(ruins).Windbreak);
        Assert.Null(Bed(ruins).Workshop);
        Assert.Single(ruins.Events, e => e.CampSite == Site && e.Code == Act.LostWindbreak && e.Tick == 1388);
    }
}
