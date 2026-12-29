using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Well(int DiggerId, int DugAt);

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
        return campIndexes.TryGetValue(site, out int index) && camps[index].Well != null;
    }

    private (Cell Step, int Distance)? WaterRoute(Person p, List<Cell>? course = null) =>
        rules.HasOutposts && p.At == people[p.Id].At && WellAt(p.At) ? (p.At, 0) :
            Valley.ToWater(terrain, p, frontier, course, rules.HasOutposts ? p.KnownWells : default);

    private Person DigWell(Person p)
    {
        if (!rules.HasOutposts) throw new InvalidOperationException("These rules do not support wells.");
        var site = p.At;
        string place = $"({site.X}, {site.Y})";
        Act action;
        string detail;
        if (WellAt(site))
        {
            action = Act.TendedWell;
            detail = $"Spent an hour clearing silt from the well at {place}.";
        }
        else if (CanSinkWell(site))
        {
            UseCamp(site, p.Id, tick, new(p.Id, tick));
            action = Act.DugWell;
            detail = $"Spent an hour digging at {place}. Fresh water seeped into the hole.";
        }
        else
        {
            action = Act.DryWell;
            detail = $"Dug for an hour at {place}. The hole stayed dry.";
        }
        Record(p, action, detail, null, site);
        return p with { Fatigue = Math.Min(100, p.Fatigue + 1), Goal = new(action, detail, tick) };
    }
}
