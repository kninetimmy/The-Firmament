using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class ReclamationTests
{
    private static readonly Cell Site = new(-30921, -5692);
    private static Snapshot At(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == Site);

    private static T State<T>(World w, string field) =>
        (T)typeof(World).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;

    [Fact]
    public void QuinAndUnaRecoverThreeTimbersOnceAndBuildAtTheOriginalAddress()
    {
        var world = new World(2339, rules: RuleSet.Reclamation);
        var before = Bed(At(world, 169));
        Assert.Equal([118, 120, 122], before.Shelter!.Parts.Select(p => p.Tick));
        var collapse = At(world, 170);
        var ruin = Bed(collapse);
        Assert.True(ruin.IsRuin(170));
        Assert.Empty(ruin.Shelter!.Parts);
        Assert.Equal(new FallenTimber(170, 3, before.Shelter.Parts[^1]), ruin.Debris);
        Assert.Equal(1, ruin.Shelter.Branches);
        var replay = World.Restore(collapse);
        var waiting = At(world, 202);
        Assert.Equal(ruin.Debris, Bed(waiting).Debris);
        var cleared = At(world, 203);
        var plot = Bed(cleared);
        Assert.Null(plot.Debris);
        Assert.Equal(new Clearance(76, 203, ruin.Debris!), plot.LastClearance);
        Assert.Equal(Bed(waiting).Uses + 1, plot.Uses);
        Assert.Equal(4, plot.Shelter!.Branches);
        Assert.Equal(Act.ClearedRuin, cleared.People[76].Goal.Code);
        Assert.Equal(waiting.People[76].Fatigue + 2, cleared.People[76].Fatigue);

        var built = At(world, 211);
        var home = Bed(built);
        Assert.Equal((before.BuilderId, before.Founded), (home.BuilderId, home.Founded));
        Assert.True(home.Shelter!.Covered);
        Assert.Equal(0, home.Shelter.Branches);
        Assert.Equal([(80, 205), (80, 207), (76, 209), (76, 211)],
            home.Shelter.Parts.Select(p => (p.BuilderId, p.Tick)));
        var log = ValleyClock.CampEvents(built, Site, 211).ToArray();
        Assert.Single(log, e => e.Code == Act.FallenFrame && e.Tick == 170);
        Assert.Single(log, e => e.Code == Act.ClearedRuin && e.Tick == 203);
        Assert.Equal(JsonSerializer.Serialize(built), JsonSerializer.Serialize(At(replay, 211)));
        Assert.Equal(ruin.Debris, Bed(World.Revisit(built, 170, TestContext.Current.CancellationToken)).Debris);
        var forged = built.Camps!.Select(c => c.Site == Site ? c with { Debris = ruin.Debris } : c).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(built with { Camps = forged }));

        var earlier = At(new World(2339, rules: RuleSet.Livestock), 211);
        Assert.False(Bed(earlier).Shelter!.Covered);
        Assert.Null(Bed(earlier).Debris);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.ClearedRuin);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("wood")]
    [InlineData("claim")]
    public void ANewResidentNeedsEnoughWoodAndAnUnclaimedSite(string obstacle)
    {
        var world = new World(2339, rules: RuleSet.Reclamation);
        var site = new Cell(-30926, -5693);
        var before = At(world, 89);
        var camps = State<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == site);
        var camp = camps[index];
        Assert.True(camp.IsRuin(89));
        Assert.Null(before.People[83].Base);
        if (obstacle == "wood") camps[index] = camp with { Shelter = camp.Shelter! with { Branches = 0 } };
        if (obstacle == "claim")
        {
            var people = State<Person[]>(world, "people");
            people[85] = people[85] with { Base = new(site, 19, 89) };
        }
        var after = At(world, 90);
        var plot = after.Camps!.Single(c => c.Site == site);
        if (obstacle == "none")
        {
            Assert.Equal(site, after.People[83].Base!.Site);
            Assert.Equal(Act.ClearedRuin, after.People[83].Goal.Code);
            Assert.Equal(0, plot.LastClearance!.Ruin.Pieces);
            Assert.Equal(camp.Shelter!.Branches, plot.Shelter!.Branches);
        }
        else
        {
            Assert.Null(plot.LastClearance);
            Assert.Null(after.People[83].Base);
        }
    }

    [Fact]
    public void AnaDismantlesAnOldFrameAndRunsOutOfTimberBeforeSheCanRoofIt()
    {
        var world = new World(2339, rules: RuleSet.Reclamation);
        var claim = At(world, 1986);
        Assert.Equal(new HomeClaim(1, 1, 1986), claim.People[0].Claim);
        Assert.Equal(733, claim.People[1].Goal.Since);
        var bed = claim.Shelters![1];
        Assert.Equal([144, 146], bed.Parts.Select(p => p.Tick));
        Assert.Equal(0, bed.Branches);
        var cleared = At(world, 1987);
        Assert.Equal(Act.Dismantled, cleared.People[0].Goal.Code);
        Assert.Empty(cleared.Shelters![1].Parts);
        Assert.Equal(2, cleared.Shelters[1].Branches);
        var rebuilt = At(world, 1991).Shelters![1];
        Assert.Equal(bed.Site, rebuilt.Site);
        Assert.Equal([(PartKind.Post, 1989), (PartKind.Beam, 1991)], rebuilt.Parts.Select(p => (p.Kind, p.Tick)));
        Assert.All(rebuilt.Parts, p => Assert.Equal(0, p.BuilderId));
        Assert.False(rebuilt.Covered);
        Assert.Equal(0, rebuilt.Branches);
    }

    [Fact]
    public void ASettledFounderCanMoveIntoAVacantHutWhileAnotherRuinRemains()
    {
        var world = new World(2339, rules: RuleSet.Reclamation);
        var before = At(world, 269);
        Assert.Equal(Act.Starved, before.People[19].Goal.Code);
        var roof = before.Shelters![19];
        Assert.True(roof.Covered);
        var after = At(world, 270);
        Assert.Equal(new HomeClaim(19, 19, 270), after.People[22].Claim);
        Assert.Equal(roof.Site, after.People[22].At);
        Assert.Equal(roof.Parts, after.Shelters![19].Parts);
        var unused = At(world, 505).Camps!.Single(c => c.Site == new Cell(-30949, -5710));
        Assert.True(unused.IsRuin(505));
        Assert.Equal(158, unused.Debris!.Tick);
        Assert.Equal(2, unused.Debris.Pieces);
    }
}
