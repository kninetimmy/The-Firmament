using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public enum Footing { Open, Ring, Frame, Rubble, Roof }

// Edge bits run east, south, west, north, like FillNeighbors. A plot includes
// an outside margin: a closed edge never gives access through the building.
public readonly record struct StreetSight(Cell Site, Footing Ground, int Closed, int Roads, int Gates,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PlotId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Paths = 0)
{
    internal static int Side(Cell from, Cell to) => from.Y != to.Y ? (to.Y > from.Y ? 2 : 8) :
        Frontier.Longitude(to.X - from.X) > 0 ? 1 : 4;

    internal static int Edge(Corner from) => 1 << (((int)from + 3) % 4);
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<StreetSight> Streets { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Outside { get; init; }
}

internal readonly record struct Passage(bool Road, bool Wall, Footing Ground, bool Path = false)
{
    // A walker budgets one hour plus the effort of that step. The distance
    // handed to the hunger, thirst and spoilage checks is still elapsed hours.
    internal int Extra => Wall ? 9 : Road ? 0 : Ground switch
    {
        Footing.Roof => 5,
        Footing.Rubble => 3,
        Footing.Frame => 2,
        Footing.Ring => 1,
        _ => 0
    };

    internal int Cost => 2 + Extra - (Road && !Wall ? 1 : 0);

    internal static Passage Between(Dictionary<Cell, StreetSight> map, Person p, Cell from, Cell to)
    {
        bool known = map.TryGetValue(from, out var a);
        if (!map.TryGetValue(to, out var b) && !known) return default;
        int exit = StreetSight.Side(from, to);
        int entry = StreetSight.Side(to, from);
        bool gate = ((a.Gates & exit) | (b.Gates & entry)) != 0;
        // A passing walker has already paid to go round this building. Only
        // someone starting inside needs to find the way out through its door.
        bool outside = a.Ground == Footing.Roof && (p.At != from || p.Outside);
        bool wall = !gate && ((!outside && (a.Closed & exit) != 0) || (b.Closed & entry) != 0);
        bool road = ((a.Roads & exit) | (b.Roads & entry)) != 0;
        bool path = !wall && ((a.Paths & exit) | (b.Paths & entry)) != 0;
        // The resident may go inside at their own threshold. Others skirt
        // the structure, unless there is a public right of way.
        bool home = p.Base != null ? to == p.Base.Site :
            p.Claim != null ? b.PlotId == p.Claim.PlotId : to == p.Home;
        return new(road, wall, home || gate ? Footing.Open : b.Ground, path);
    }
}

public sealed partial class World
{
    private const int StreetMemory = 24;
    private readonly Dictionary<Cell, StreetSight> streets = [];

    // One survey before anybody acts. Workers share this read-only map for
    // this hour. No planner looks up a remote plot in it.
    private void SurveyStreets()
    {
        streets.Clear();
        for (int i = 0; i < shelters!.Length; i++)
        {
            if (Dependent(people[i], people[i].Dead ? people[i].Goal.Since : tick)) continue;
            var bed = shelters[i];
            // A younger household can reuse the same address.
            streets.Remove(bed.Site);
            AddStructure(bed, i);
        }
        foreach (var camp in camps)
        {
            if (camp.Uses == 0) continue;
            var site = camp.Site;
            bool ruined = camp.IsRuin(tick);
            AddGround(site, camp.Debris != null ? Footing.Rubble : Footing.Ring);
            if (ruined) continue;
            if (camp.Shelter != null) AddStructure(camp.Shelter);
            if (camp.Street is { PavedAt: not null, GateAt: not null } lane)
                Join(site, lane.Approach, gate: true);
            if (rules.HasSettlementStreets && camp.Street is { PavedAt: int laid, RunoffAt: null } clear &&
                laid < tick && BlockingWall(site, clear) == null)
                SurveyRoad(site, clear.Approach);
            if (camp.MainRoad is not { OpenedAt: int opened } road || opened >= tick) continue;
            SurveyRoad(road.Course[0], road.Course[1]);
            SurveyRoad(road.Course[1], site);
        }
        if (rules.HasSettlementStreets) SurveyFootpaths();
        for (int i = 0; i < people.Length; i++)
        {
            var person = people[i];
            if (person.Dead) continue;
            var known = ObserveStreet(person.At, person.Streets);
            if (known != person.Streets) people[i] = person with { Streets = known };
        }
    }

    private void AddStructure(ShelterPlot bed, int? plotId = null)
    {
        bool roof = bed.Covered;
        if (!roof && bed.Parts.Length == 0 && bed.Plan?.Wall == null) return;
        int closed = roof && bed.Plan is { Enclosed: true, Opening: { } door }
            ? 15 ^ StreetSight.Edge(door.From)
            : bed.Plan?.Wall is { } wall ? StreetSight.Edge(wall.From) : 0;
        AddGround(bed.Site, roof ? Footing.Roof : Footing.Frame, closed, plotId);
    }

    private void AddGround(Cell site, Footing ground, int closed = 0, int? plotId = null)
    {
        var old = streets.GetValueOrDefault(site);
        streets[site] = new(site, ground > old.Ground ? ground : old.Ground, old.Closed | closed,
            old.Roads, old.Gates, plotId ?? old.PlotId);
    }

    private void Join(Cell a, Cell b, bool gate, bool path = false)
    {
        Mark(a, b);
        Mark(b, a);

        void Mark(Cell site, Cell next)
        {
            ref var sight = ref CollectionsMarshal.GetValueRefOrAddDefault(streets, site, out _);
            int side = StreetSight.Side(site, next);
            sight = gate ? sight with { Site = site, Gates = sight.Gates | side } :
                path ? sight with { Site = site, Paths = sight.Paths | side } :
                sight with { Site = site, Roads = sight.Roads | side };
        }
    }

    private ImmutableArray<StreetSight> ObserveStreet(Cell at, ImmutableArray<StreetSight> memory)
    {
        Span<Cell> visible = stackalloc Cell[5];
        Valley.FillNeighbors(at, true, visible);
        visible[4] = at;
        Span<StreetSight> known = stackalloc StreetSight[StreetMemory];
        int count = 0;
        foreach (var site in visible)
            if (streets.TryGetValue(site, out var sight)) known[count++] = sight;
        int matches = 0;
        if (!memory.IsDefault)
            foreach (var old in memory)
            {
                if (old.Site.Distance(at, true) > 1) continue;
                if (!known[..count].Contains(old)) { matches = -1; break; }
                matches++;
            }
        if (matches == count) return memory;

        // Keep a small set of observed plots. Remove a vanished obstacle
        // only when the walker sees the cleared ground for themselves.
        if (!memory.IsDefault)
            foreach (var old in memory)
            {
                if (count == StreetMemory) break;
                if (old.Site.Distance(at, true) > 1) known[count++] = old;
            }
        return count == 0 ? default : ImmutableArray.Create(known[..count]);
    }

    private Person TracePassage(Person before, Person next)
    {
        if (next.Outside) next = next with { Outside = false };
        if (before.At.Distance(next.At, true) != 1 || before.Voyage != null || next.Voyage != null ||
            before.Crossing != null || next.Crossing != null || Dependent(next, tick)) return next;

        var passage = Passage.Between(streets, before, before.At, next.At);
        if (passage.Ground == Footing.Roof) next = next with { Outside = true };
        if (passage.Extra == 0) return next;
        string reason = passage.Wall ? "I went around the wall along the outside edge" : passage.Ground switch
        {
            Footing.Roof => "I skirted the house along the edge of the plot",
            Footing.Frame => "I picked a way around the standing frame",
            Footing.Rubble => "I stepped over fallen timbers",
            _ => "I crossed the low ring of stones"
        };
        Record(next, Act.SkirtedPlot, $"{reason} from {BoatPoint(before.At)} to {BoatPoint(next.At)}. " +
            $"Extra fatigue: {passage.Extra}.", null, next.At);
        return next with { Fatigue = Math.Min(100, next.Fatigue + passage.Extra) };
    }
}
