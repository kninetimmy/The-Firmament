using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class LocalIdentityTests
{
    private static Snapshot Next(Snapshot start)
    {
        var world = new World(start.Seed, rules: start.Level);
        World.ReplayIndex.Resume(world, start);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void ACaravanKeepsItsBearingsWhenTheRecordNumberAndHomeChange()
    {
        var world = new World(2326, rules: RuleSet.LocalIdentities);
        var heading = typeof(World).GetMethod("CaravanHeading",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .CreateDelegate<Func<Person, int>>(world);
        var founders = world.Observe().People;
        Assert.True(founders.Select(heading).Distinct().Count() > 1);
        foreach (var p in founders)
        {
            var moved = p with { Id = p.Id + 1, BirthHome = p.Home, Home = new(100, 100) };
            Assert.Equal(heading(p), heading(moved));
        }
    }

    [Fact]
    public void BramDrinksFromTheWellHeDugBesideSaltWater()
    {
        var world = DeepState.Control(1432, RuleSet.LocalIdentities, 3);
        var before = world.Observe();
        var bram = before.People[1];
        var land = new Frontier(before.Seed, planet: true, waterways: true);
        Assert.DoesNotContain(land.Neighbors(bram.At), c => Frontier.Fresh(land.Terrain(c)));
        Assert.Equal(new Well(bram.Id, 3), Assert.Single(before.Camps!, c => c.Site == bram.At).Well);
        Assert.Equal(Act.DugWell, bram.Goal.Code);
        Assert.True(bram.Thirst > 0);

        world.Advance();
        var after = world.Observe();
        var drink = after.Events.First(e => e.Code == Act.Drank);
        Assert.Equal((4, bram.Id), (drink.Tick, drink.PersonId));
        var drinker = after.People[bram.Id];
        Assert.Equal((bram.At, bram.Hunger + 1, 0), (drinker.At, drinker.Hunger, drinker.Thirst));
    }

    // Two births in the same hour. Only the first parent's hunger changes.
    [Theory]
    [InlineData(RuleSet.GrowerFirst, 18, 98)]
    [InlineData(RuleSet.LocalIdentities, 81, 108)]
    public void ARemoteBirthCanChangeTheRecordNumberWithoutNamingTheChild(RuleSet rules, int earlier, int later)
    {
        var start = DeepState.Control(2326, rules, 71).CaptureKeyframe();
        Assert.True(start.People[earlier].At.Distance(start.People[later].At, true) > 30);
        var both = Next(start);
        var people = start.People.ToArray();
        people[earlier] = people[earlier] with { Hunger = 99 };
        var alone = Next(start with { People = people });

        Person Child(Snapshot state) => Assert.Single(state.People, p => p.ParentId == later && p.BornAt == 72);
        var a = Child(both);
        var b = Child(alone);
        Assert.Contains(both.People, p => p.ParentId == earlier && p.BornAt == 72);
        Assert.DoesNotContain(alone.People, p => p.ParentId == earlier && p.BornAt == 72);
        Assert.Equal(b.Id + 1, a.Id);
        Assert.Equal(a.Home, b.Home);
        if (rules.HasLocalIdentities)
        {
            Assert.Equal(("Dev Briar", Ambition.Explore), (a.Name, a.Pursuit!.Aim));
            Assert.Equal((a.Name, a.Pursuit.Aim), (b.Name, b.Pursuit!.Aim));
        }
        else
        {
            Assert.Equal(("Roan", Ambition.Explore), (a.Name, a.Pursuit!.Aim));
            Assert.Equal(("Mina", Ambition.Build), (b.Name, b.Pursuit!.Aim));
        }
    }

    [Theory]
    [InlineData(RuleSet.GrowerFirst, false)]
    [InlineData(RuleSet.LocalIdentities, true)]
    public void ARemoteDiscoveryCannotMoveTheLastPear(RuleSet rules, bool sameWinner)
    {
        var start = new World(2326, rules: rules).Observe();
        var site = start.People[0].At;
        int Winner(int id)
        {
            var pear = new Patch(id, "Pear", site, 1, 1, 0);
            var state = Next(start with
            {
                People = [.. start.People.Take(2).Select(p => p with
                {
                    At = site, Hunger = 99, Thirst = 0, Detour = 0, Memory = [new(id, 1, 0)]
                })],
                Patches = id == 0 ? [pear] : [new(0, "Distant pear", new(100, 100), 1, 1, 0), pear],
                Events = []
            });
            Assert.Equal(0, state.Patches[id].Portions);
            return Assert.Single(state.People, p => p.Hunger < 100).Id;
        }
        Assert.Equal(sameWinner, Winner(0) == Winner(1));
    }

    [Theory]
    [InlineData(RuleSet.GrowerFirst, false)]
    [InlineData(RuleSet.LocalIdentities, true)]
    public void AnUnrelatedDeathDoesNotChangeWhoClaimsTheEmptyBed(RuleSet rules, bool sameWinner)
    {
        var start = new World(2325, rules: rules).Observe();
        var site = start.People[2].Home;
        var land = new Frontier(start.Seed, planet: true, waterways: true);
        var homes = land.Neighbors(site).Where(c => !Frontier.Water(land.Terrain(c))).Take(2).ToArray();
        var plots = start.Shelters!;
        for (int i = 0; i < 2; i++) plots[i] = land.Bed(homes[i]);
        plots[2] = plots[2] with { Parts = [new(PartKind.Beam, Corner.NW, Corner.NE, 2, -10)] };
        int Winner(int count)
        {
            var state = Next(start with
            {
                People = [.. start.People.Take(count).Select(p => p.Id < 2
                    ? p with
                    {
                        Home = homes[p.Id], At = site, Trail = [homes[p.Id], site],
                        Hunger = 0, Thirst = 0, Goal = new(Act.Rested, "Rested.", 0)
                    }
                    : p with { Goal = new(Act.Died, "Died.", 0) })],
                Events = []
            });
            return Assert.Single(state.People, p => p.Claim?.PlotId == 2).Id;
        }
        Assert.Equal(sameWinner, Winner(3) == Winner(4));
    }
}
