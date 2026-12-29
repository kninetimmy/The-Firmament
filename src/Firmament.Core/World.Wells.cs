using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed partial record Well(int DiggerId, int DugAt);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Well? Well { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<Cell> KnownWells { get; init; }
}

public sealed partial class World
{
    private bool Arable(Cell site) => Arable(frontier!, site);

    private static bool Arable(Frontier land, Cell site) => !Frontier.InVale(site) && Frontier.Contains(site, land.Wraps) &&
        land.Terrain(site) is 'f' or 'g' or 'm' or 's' or 'p' or 'b';

    private bool CanSinkWell(Cell site) => rules.HasOutposts && Arable(site) &&
        frontier!.Sample(site.X, site.Y, 91) < 208 && !(rules.HasTownCenters && IsFarmland(site));

    private bool WellAt(Cell site)
    {
        if (!rules.HasOutposts || camps.Count == 0) return false;
        IndexCamps();
        return campIndexes.TryGetValue(site, out int index) && camps[index].Well is { Stage: not Well.Silted };
    }

    private (Cell Step, int Distance)? WaterRoute(Person p, List<Cell>? course = null)
    {
        var here = people[p.Id].At;
        if (rules.HasOutposts && p.At == here && WellAt(here)) return (here, 0);
        if (rules.HasWellLifecycle) p = ForgetDryWells(p, here);
        return Valley.ToWater(terrain, p, frontier, course, rules.HasOutposts ? p.KnownWells : default);
    }

    private bool CanTryDig(Person p) => rules.HasWellLifecycle
        ? !IsFarmland(p.At) && (p.DryDigs.IsDefault || !p.DryDigs.Contains(p.At) ||
            FindCamp(p.At)?.Well?.Stage == Well.Silted)
        : p.Goal.Code != Act.DryWell;

    private bool RemembersWell(Person p, Cell site)
    {
        if (rules.HasWellLifecycle && p.At.Distance(site, Wraps) <= 1) return WellAt(site);
        return !p.KnownWells.IsDefault && p.KnownWells.Contains(site) &&
            (!rules.HasWellLifecycle || p.WaterHoles.IsDefault || !p.WaterHoles.Any(h => h.Site == site && tick >= h.Until));
    }

    private Person DigWell(Person p)
    {
        if (!rules.HasOutposts) throw new InvalidOperationException("These rules do not support wells.");
        var site = p.At;
        string place = $"({site.X}, {site.Y})";
        Act action;
        string detail;
        if (rules.HasWellLifecycle && FindCamp(site)?.Well is { Stage: Well.Silted } silted)
            return ReclaimWell(p, CampIndex(site), silted);
        if (WellAt(site))
        {
            action = rules.HasWellLifecycle ? Act.FoundWater : Act.TendedWell;
            detail = rules.HasWellLifecycle
                ? $"Came to dig at {place}, but there is drinking water here already."
                : $"Spent an hour clearing silt from the well at {place}.";
        }
        else if (CanSinkWell(site))
        {
            UseCamp(site, p.Id, tick, new(p.Id, tick) { Stage = rules.HasWellLifecycle ? Well.Hole : null });
            action = Act.DugWell;
            detail = $"Spent an hour digging at {place}. Fresh water seeped into the hole.";
        }
        else
        {
            action = Act.DryWell;
            detail = $"Dug for an hour at {place}. The hole stayed dry.";
            if (rules.HasWellLifecycle && Frontier.Contains(site, Wraps) && !Frontier.InVale(site) && !IsFarmland(site))
            {
                if (p.DryDigs.IsDefault) p = p with { DryDigs = [site] };
                else if (!p.DryDigs.Contains(site)) p = p with { DryDigs = p.DryDigs.Add(site) };
            }
        }
        Record(p, action, detail, null, site);
        return p with { Fatigue = Math.Min(100, p.Fatigue + 1), Goal = new(action, detail, tick) };
    }
}
