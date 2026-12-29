using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record RockSight(Cell Site, int SeenAt, int? SpentAt = null);
public sealed record RockLoad(int DiggerId, RockSight Sight, int DugAt, Cell Camp, int? DeliveredAt = null);
public sealed record Excavation(Cell Site, int Taken);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RockSight? Streak { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RockLoad? Rock { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<RockLoad> Ore { get; init; }
}

public partial record Snapshot
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Excavation[]? Excavations { get; init; }
}

public sealed partial class World
{
    // Workings survive a new age. Only the number of loads already removed
    // belongs in a snapshot. Neither a sighting nor a dig reports the grade.
    private readonly Dictionary<Cell, (int Taken, bool Rich)> workings = [];

    private bool GreenStreak(Cell site) =>
        frontier!.Sample(site.X, site.Y, 171) < 16 && !Frontier.Water(frontier.Terrain(site));

    private int RockLoads(Cell site) => 1 + frontier!.Sample(site.X, site.Y, 172) % 4;
    private bool RichRock(Cell site) => frontier!.Sample(site.X, site.Y, 173) < 128;

    private Decision? Prospect(Person p)
    {
        if (p.Base is not { } home || p.TimberFrom != null || !Adult(p, tick) || !HasSpareHour(p) ||
            ChildOf(p.Id, tick) != null) return null;

        if (p.Goal.Code == Act.SeekingRock && p.Streak is { SpentAt: null } target)
        {
            if (p.At == target.Site) return () => (DigRock(p, target, home.Site), null);
            if (Valley.Route(terrain, p, target.Site, 0, Wraps) is { } path)
                return () => (p with { At = path.Step }, null);
            return null;
        }

        if (p.At != home.Site)
        {
            if (CanExamineRock(p, home.Site) && p.At.Distance(home.Site, Wraps) <= 4 &&
                p.Streak?.Site != p.At && GreenStreak(p.At))
                return () => (Examine(p, p.At, home.Site), null);
            return null;
        }

        int index = LocalWorkCamp(p);
        if (index < 0 || camps[index] is not { Workshop: not null } camp ||
            RoofDue(camp.Shelter!) || !camp.Ore.IsDefaultOrEmpty) return null;
        if (CanExamineRock(p, home.Site))
        {
            foreach (var site in frontier!.Neighbors(p.At))
                if (site != p.Streak?.Site && GreenStreak(site)) return () => (Examine(p, site, home.Site), null);
            return null;
        }
        if (p.Streak is not { SpentAt: null } sight) return null;
        int distance = p.At.Distance(sight.Site, Wraps);
        if (distance is < 1 or > 4) return null;
        // An adjacent outcrop is visible. A longer trip must follow known ground.
        var walk = distance == 1 ? (Step: sight.Site, Distance: 1) : Valley.Route(terrain, p, sight.Site, 0, Wraps);
        if (walk is not { Distance: <= 4 } route) return null;
        int hours = 2 * route.Distance + 1;
        if (p.Hunger + hours >= Hungry || p.Thirst + 4 * hours >= Thirsty || p.Fatigue + hours >= Tired)
            return null;
        return () => (SetGoal(p with { At = route.Step }, Act.SeekingRock,
            $"Returning to the green streak at {BoatPoint(sight.Site)} I examined at hour {sight.SeenAt}.",
            campSite: home.Site), null);
    }

    // Moving to another settlement used to leave a distant streak in the
    // only spot in memory, even while the worker stood on a new outcrop.
    private bool CanExamineRock(Person p, Cell home) =>
        p.Streak == null || rules.HasKilns && p.Streak.Site.Distance(home, Wraps) is 0 or > 4;

    private Person Examine(Person p, Cell site, Cell camp) =>
        SetGoal(p with { Streak = new(site, tick) }, Act.ExaminedRock,
            $"Spent an hour examining a green streak at {BoatPoint(site)}. What would the fire do to it?", campSite: camp);

    private Person DigRock(Person p, RockSight sight, Cell camp)
    {
        // Decision order settles competing claims. Only a failed attempt
        // tells this particular digger the outcrop is spent.
        if (!workings.TryGetValue(p.At, out var rock)) rock = (0, RichRock(p.At));
        if (rock.Taken >= RockLoads(p.At))
            return SetGoal(p with { Streak = sight with { SpentAt = tick } }, Act.SpentOutcrop,
                $"Spent an hour at {BoatPoint(p.At)}. No loose rock left along the green streak.", campSite: camp);
        workings[p.At] = (rock.Taken + 1, rock.Rich);
        return SetGoal(p with { Rock = new(p.Id, sight, tick, camp) }, Act.DugRock,
            $"Broke one load loose at {BoatPoint(p.At)}. I first examined this streak at hour {sight.SeenAt}.",
            campSite: camp);
    }

    private Person BringRock(Person p, RockLoad rock)
    {
        if (p.At != rock.Camp)
        {
            var route = Valley.Route(terrain, p, rock.Camp, 0, Wraps)
                ?? throw new InvalidOperationException($"No route back to the firing pit for {p.Name}.");
            return SetGoal(p with { At = route.Step }, Act.HaulingRock,
                $"Carrying the rock I dug at hour {rock.DugAt} back to {BoatPoint(rock.Camp)} on foot.", campSite: rock.Camp);
        }
        int index = CampIndex(rock.Camp);
        var camp = camps[index];
        if (camp.Workshop == null || camp.IsRuin(tick))
            return SetGoal(p with { Rock = null }, Act.LostRock,
                $"The workshop is gone. Left the load from hour {rock.DugAt} in the ruins.", campSite: rock.Camp);
        var load = rock with { DeliveredAt = tick };
        camps[index] = camp.Use(tick) with { Ore = camp.Ore.IsDefault ? [load] : camp.Ore.Add(load) };
        return SetGoal(p with { Rock = null }, Act.DeliveredRock,
            $"Left the load I dug at {BoatPoint(rock.Sight.Site)} at hour {rock.DugAt} beside the pit at {BoatPoint(rock.Camp)}.",
            campSite: rock.Camp);
    }
}
