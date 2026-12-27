using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomePieceTests
{
    private const int Ana = 180, Cai = 177;

    [Fact]
    public void AnaSpendsOneHourOnEachPartWithoutUsingTheRoofTimber()
    {
        var world = DeepState.Control(2339, RuleSet.ModularHomes, 63);
        var before = world.Observe();
        var plot = before.Shelters![Ana];
        var plan = Assert.IsType<HomePlan>(plot.Plan);
        Assert.Null(plan.Foundation);
        Assert.Null(plan.Wall);
        Assert.Null(plan.Opening);

        void Fit(Act action, HomePlan expected)
        {
            world.Advance();
            var after = world.Observe();
            var builder = after.People[Ana];
            Assert.Equal(action, builder.Goal.Code);
            Assert.Equal(after.Tick, builder.Goal.Since);
            Assert.Equal(plot.Site, builder.At);
            Assert.Equal(before.People[Ana].Fatigue + 2, builder.Fatigue);
            Assert.Equal(expected, after.Shelters![Ana].Plan);
            Assert.True(plot.Matches(after.Shelters[Ana] with { Plan = plan }));
            before = after;
        }

        var footing = plan with { Foundation = new(Corner.SE, Corner.SW, Ana, 64, "Tamped earth", 1) };
        Fit(Act.LaidFooting, footing);
        var wall = footing with { Wall = new(Corner.SE, Corner.SW, Ana, 65, "Rammed earth", 1) };
        Fit(Act.RaisedWall, wall);
        Fit(Act.OpenedDoor, wall with { Opening = new(Corner.NE, Corner.SE, Ana, 66, "Open passage", 1) });
    }

    [Fact]
    public void AnaNeedsOneMorePoleForTheRoofAndSharingHerWallGivesCaiNoTimber()
    {
        var world = DeepState.Control(2339, RuleSet.ModularHomes, 78);
        var frame = world.Observe().Shelters![Ana];
        Assert.Equal([PartKind.Post, PartKind.Post, PartKind.Beam], frame.Parts.Select(p => p.Kind));
        Assert.Equal(0, frame.Branches);
        Assert.False(frame.Gathered);
        Assert.False(frame.Covered);

        for (int hour = 79; hour <= 92; hour++) world.Advance();
        var delivery = world.Observe();
        Assert.Equal(Act.Supply, delivery.People[Ana].Goal.Code);
        Assert.True(delivery.Shelters![Ana].Gathered);
        Assert.False(delivery.Shelters[Ana].Covered);
        world.Advance();
        var roofed = world.Observe().Shelters![Ana];
        Assert.True(roofed.Covered);
        Assert.False(roofed.Gathered);
        Assert.Equal(new ShelterPart(PartKind.Roof, Corner.NW, Corner.NE, Ana, 93), roofed.Parts[^1]);

        world.Advance();
        var agreed = world.Observe().Shelters![Cai];
        Assert.Equal(2, agreed.Branches);
        Assert.Empty(agreed.Parts);
        for (int hour = 95; hour <= 104; hour++) world.Advance();
        var extension = world.Observe().Shelters![Cai];
        Assert.Equal(0, extension.Branches);
        Assert.False(extension.Gathered);
        Assert.Equal([PartKind.Post, PartKind.Post], extension.Parts.Select(p => p.Kind));
        Assert.True(extension.Plan!.Enclosed);
        Assert.Equal(agreed.Plan!.Wall, extension.Plan.Wall);
        Assert.Equal(65, extension.Plan.Wall!.Tick);
        Assert.False(extension.Covered);
    }

    [Fact]
    public void OnlyACompleteEnclosureUnderASupportedRoofImprovesRest()
    {
        var before = DeepState.Control(2339, RuleSet.ModularHomes, 95).Observe();
        var bed = before.Shelters![Ana];
        var plan = bed.Plan!;

        int Recovered(ShelterPlot plot)
        {
            var world = new World(2339, rules: RuleSet.ModularHomes);
            before.Shelters[Ana] = plot;
            World.ReplayIndex.Resume(world, before);
            world.Advance();
            var sleeper = world.Observe().People[Ana];
            Assert.Equal(Act.Resting, sleeper.Goal.Code);
            return before.People[Ana].Fatigue - sleeper.Fatigue;
        }

        Assert.Equal(14, Recovered(bed));
        Assert.Equal(12, Recovered(bed with { Plan = plan with { Foundation = null } }));
        Assert.Equal(12, Recovered(bed with { Plan = plan with { Wall = null } }));
        Assert.Equal(12, Recovered(bed with { Plan = plan with { Opening = null } }));
        Assert.Equal(8, Recovered(bed with { Parts = bed.Parts[..^1] }));
        Assert.Equal(8, Recovered(bed with { Parts = [.. bed.Parts.Where(p => p.Kind != PartKind.Beam)] }));
    }

    [Fact]
    public void AYearAfterRoofingOnlyTheCoveringAndItsRestBenefitAreLost()
    {
        var before = DeepState.Control(2339, RuleSet.ModularHomes, 95).Observe();
        var bed = before.Shelters![Ana];
        var world = new World(2339, rules: RuleSet.ModularHomes);
        World.ReplayIndex.Resume(world, before with { Tick = bed.Parts[^1].Tick + Frontier.HoursPerYear - 2 });
        world.Advance();
        var last = world.Observe();
        Assert.True(bed.Matches(last.Shelters![Ana]));
        Assert.Equal(14, before.People[Ana].Fatigue - last.People[Ana].Fatigue);
        world.Advance();
        var weathered = world.Observe();
        var open = bed with { Parts = bed.Parts[..^1] };
        Assert.True(open.Matches(weathered.Shelters![Ana]));
        Assert.Equal(8, last.People[Ana].Fatigue - weathered.People[Ana].Fatigue);
    }
}
