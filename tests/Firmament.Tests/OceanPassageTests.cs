using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class OceanPassageTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Cell Launch = new(-927, -9);

    [Fact]
    public void TwoFoundersReachTheSeaAndOpenAPortWithoutIntervention()
    {
        var world = new World(1430, rules: RuleSet.OceanPassages);
        for (int i = 0; i < 16010; i++) world.Advance();
        var state = world.Observe();
        var port = Assert.Single(state.Camps!, c => c.Site == new Cell(2157, 7));
        var origin = Assert.IsType<BranchOrigin>(port.Origin);
        Assert.Equal(new Cell(1048, 7), origin.From);
        Assert.Equal(15981, origin.SettledAt);
        Assert.True(port.Shelter!.Covered);
        Assert.NotNull(port.Well);
        Assert.Contains(state.Patches, patch => patch.Site == port.Site && patch.Orchard != null);
        Assert.Contains(state.Events, e => e.Code == Act.OrchardFruited && e.CampSite == port.Site);

        var afloat = World.Revisit(state, 15750, TestContext.Current.CancellationToken);
        foreach (int id in new[] { origin.LeaderId, origin.PartnerId!.Value })
        {
            Assert.Equal(port.Site, state.People[id].Base!.Site);
            Assert.True(afloat.People[id].Crossing!.OceanRig);
            Assert.Equal(origin.DepartedAt, afloat.People[id].Crossing!.Since);
            Assert.Contains(state.Events, e => e.Code == Act.SharedCatch && e.PersonId == id);
        }
        Assert.Equal(afloat.People[origin.LeaderId].At, afloat.People[origin.PartnerId.Value].At);
        Assert.DoesNotContain(afloat.Camps!, camp => camp.Site == port.Site);
    }

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, Private)!.GetValue(world)!;

    // Two adults share one bed and one orchard. The only water beside the
    // beach is salt, so the crew must fill up at the camp well.
    private static (World World, int Fruit) AtLaunch(RuleSet rules, int seamanship = 3)
    {
        var world = new World(1421, rules: rules);
        var patches = Field<Patch[]>(world, "patches");
        var fruit = new Patch(patches.Length, "Beach orchard", Launch, 4, 4, 12)
        {
            Orchard = new(0, 0, -24, 0)
        };
        typeof(World).GetField("patches", Private)!.SetValue(world, (Patch[])[.. patches, fruit]);
        Field<List<Camp>>(world, "camps").Add(new(Launch, 0, 0, 0, 1, 72)
        {
            Well = new(0, 0),
            Shelter = new(Launch, [], 3, false, [])
        });
        var people = Field<Person[]>(world, "people");
        for (int i = 0; i < 2; i++)
        {
            var home = new Cell(Launch.X + (i == 0 ? -1 : 1), Launch.Y);
            people[i] = people[i] with
            {
                At = Launch,
                Home = home,
                Trail = [home, Launch],
                BornAt = -25 * Frontier.HoursPerYear,
                Base = new(Launch, fruit.Id, 0),
                Memory = [new(fruit.Id, 4, 0)],
                KnownWells = [Launch],
                Hunger = 0,
                Fatigue = 0,
                Thirst = 0,
                Seamanship = i == 0 ? seamanship : 0,
                Pursuit = new(Ambition.Build, 0),
                Lesson = new(0, null)
            };
        }
        return (world, fruit.Id);
    }

    [Fact]
    public void TheOceanRigCostsASecondBeachAndHalfADayAtTheWell()
    {
        var (world, fruit) = AtLaunch(RuleSet.OceanPassages);
        world.Advance();
        var plan = world.Observe();
        var land = new Frontier(plan.Seed, planet: true, waterways: true);
        Assert.DoesNotContain(land.Neighbors(Launch), c => Frontier.Fresh(land.Terrain(c)));
        Assert.Equal(1, plan.Patches[fruit].Portions);
        var extra = Assert.Single(plan.Events, e => e.Code == Act.FittedCasks).RiverStep!.Value;
        Assert.Equal(1, Launch.Distance(extra, true));
        Assert.Equal('b', land.Terrain(extra));
        var wood = Field<Dictionary<Cell, int>>(world, "boatMaterialsTaken");
        Assert.Equal(plan.Tick, wood[Launch]);
        Assert.Equal(plan.Tick, wood[extra]);
        Assert.Equal(plan.Tick, world.CaptureBoatWithdrawals().Materials.ToDictionary()[extra]);

        for (int i = 0; i < 4; i++) world.Advance();
        Assert.Equal(Act.BuiltShip, world.Observe().People[0].Goal.Code);
        for (int hour = 1; hour <= 12; hour++)
        {
            world.Advance();
            foreach (var p in world.Observe().People.Take(2))
            {
                Assert.Equal(Launch, p.At);
                Assert.Equal(Act.FilledCasks, p.Goal.Code);
                Assert.True(p.Crossing!.OceanRig);
                Assert.Equal(Launch, p.Crossing.WaterFrom);
                Assert.Equal(8 * hour, p.Crossing.Drinks);
            }
        }
        world.Advance();
        Assert.All(world.Observe().People.Take(2), p =>
        {
            Assert.Equal(Act.BoardedShip, p.Goal.Code);
            Assert.Equal(96, p.Crossing!.Drinks);
        });
    }

    [Theory]
    [InlineData(RuleSet.Seafaring, 3)]
    [InlineData(RuleSet.OceanPassages, 2)]
    public void ACoastalRigTurnsBackShortOfTheFarShore(RuleSet rules, int seamanship)
    {
        var (world, _) = AtLaunch(rules, seamanship);
        for (int i = 0; i < 6; i++) world.Advance();
        var sailor = world.Observe().People[0];
        Assert.Equal(Act.BoardedShip, sailor.Goal.Code);
        Assert.False(sailor.Crossing!.OceanRig);
        Assert.Equal(4, sailor.Crossing.Drinks);

        for (int i = 0; i < 150 && sailor.Crossing != null; i++)
        {
            world.Advance();
            sailor = world.Observe().People[0];
        }
        Assert.Equal(Act.ReturnedShip, sailor.Goal.Code);
        Assert.Equal(Launch, sailor.At);
        var log = world.ReadJournal().Events.Where(e => e.PersonId < 2);
        Assert.DoesNotContain(log, e => e.Code is Act.FittedCasks or Act.FilledCasks or Act.SharedCatch or Act.MadeLandfall);
    }

    private static void CheckNorthwardStep(Frontier land, Cell from, Person captain)
    {
        Assert.Equal(Launch.X, captain.At.X);
        int distance = from.Y - captain.At.Y;
        if (captain.Goal.Code == Act.MadeLandfall)
        {
            Assert.Equal(1, distance);
            Assert.False(Frontier.Water(land.Terrain(captain.At)));
            return;
        }

        // A fast sail must not jump an island or a river mouth between hours.
        Assert.InRange(distance, 0, 4);
        for (int y = from.Y - 1; y >= captain.At.Y; y--)
            Assert.True(land.Terrain(new(Launch.X, y)) is 'o' or 'O');
    }

    [Fact]
    public void TheCrewSharesEachCatchAndPlantsTheLastPortionOnTheFirstLandAcrossTheOcean()
    {
        var (world, fruit) = AtLaunch(RuleSet.OceanPassages);
        var start = world.Observe();
        var land = new Frontier(start.Seed, planet: true, waterways: true);
        var state = start;
        var catches = new List<(int Tick, Cell Site)>();
        for (int i = 0; i < Frontier.HoursPerYear; i++)
        {
            var before = state;
            var from = before.People[0].At;
            world.Advance();
            state = world.Observe();
            var captain = state.People[0];
            Assert.Equal(captain.At, state.People[1].At);
            Assert.Equal(captain.Crossing, state.People[1].Crossing);
            if (captain.Crossing == null) break;
            foreach (var p in state.People.Take(2))
                Assert.Equal(start.People[p.Id].Trail, p.Trail);

            CheckNorthwardStep(land, from, captain);
            if (state.Tick == Frontier.HoursPerYear / 2)
                Assert.True(land.Terrain(captain.At) is 'o' or 'O');
            if (captain.Goal.Code == Act.SeaDrink)
                Assert.Equal(before.People[0].Crossing!.Drinks - 1, captain.Crossing.Drinks);
            if (captain.Goal.Code != Act.SharedCatch) continue;
            catches.Add((state.Tick, from));
            Assert.True(before.People[0].Crossing!.Ate);
            Assert.Equal(state.Tick, Field<Dictionary<Cell, int>>(world, "fishTaken")[from]);
            foreach (var p in state.People.Take(2))
            {
                Assert.Equal(Act.SharedCatch, p.Goal.Code);
                Assert.Equal(before.People[p.Id].Hunger + 1 - 15, p.Hunger);
            }
        }

        var port = state.People[0].At;
        Assert.True(Launch.Distance(port, true) > 100);
        var log = state.Events.Where(e => e.PersonId < 2).ToArray();
        Assert.Contains(log, e => e.Code == Act.SeaDrink);
        foreach (var code in new[] { Act.FittedCasks, Act.FilledCasks, Act.SharedCatch, Act.FurledSail })
            Assert.Contains(log, e => e.Code == code && World.IsBoatEvent(e));
        Assert.NotEmpty(catches);
        Assert.Equal(catches, log.Where(e => e.Code == Act.Fished).Select(e => (e.Tick, e.RiverStep!.Value)));
        Assert.Equal(2 * catches.Count, log.Count(e => e.Code == Act.SharedCatch));
        foreach (var p in state.People.Take(2))
        {
            Assert.Equal(fruit, Assert.Single(log, e => e.PersonId == p.Id && e.Code == Act.SeaMeal).PatchId);
            Assert.Null(p.Crossing);
            Assert.Equal([port, p.Home], p.Trail!);
            Assert.All(p.Trail!, cell => Assert.False(Frontier.Water(land.Terrain(cell))));
        }
        var planted = Assert.Single(state.Patches, p => p.Site == port);
        Assert.Equal(fruit, planted.Orchard!.SeedPatchId);
        Assert.Equal(port, Assert.Single(log, e => e.PersonId == 0 && e.Code == Act.MadeLandfall).RiverStep);
        Assert.Single(log, e => e.Code == Act.FoundedPort);
        Assert.True(state.Tick > Frontier.HoursPerYear / 2);
        var replay = World.Revisit(state, state.Tick, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(replay));
    }
}
