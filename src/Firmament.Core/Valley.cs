using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other, bool wraps = false)
    {
        int dx = Math.Abs(X - other.X);
        return (wraps ? Math.Min(dx, Frontier.Circumference - dx) : dx) + Math.Abs(Y - other.Y);
    }
}

public record Patch(int Id, string Name, Cell Site, int Portions, int Capacity, int RegrowHours)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsBlackberry { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Orchard? Orchard { get; init; }

    internal Patch Grow(int hour, Season? season) =>
        Portions < Capacity && RegrowHours > 0 && (!IsBlackberry || season == Season.Summer) &&
        (Orchard == null || hour > Orchard.RipeAt) &&
        (hour - (Orchard?.RipeAt ?? 0)) % (RegrowHours * (season == Season.Winter ? 2 : 1)) == 0
            ? this with { Portions = Portions + 1 }
            : this;
}
public record Sighting(int PatchId, int Portions, int Tick);
public record Lead(int PersonId, int Tick, Cell From, Cell To);
public record Goal(Act Code, string Reason, int Since, int? PatchId = null)
{
    public Act Code { get; } = Code;
    public string Action { get; init; } = Code.Label();

    // Seal in effect when this sleep began. A fresh roof can disturb it before the sleeper wakes.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? GlazedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MealPartnerId { get; init; }
}
public partial record Person(int Id, string Name, Cell Home, Cell At, int Hunger, int Thirst, int Fatigue,
    Sighting[] Memory, Goal Goal, int Detour)
{
    private Lazy<Sighting[]>? MemoryCopy { get; init; }

    public Sighting[] Memory
    {
        get => MemoryCopy?.Value ?? field;
        init
        {
            field = value;
            MemoryCopy = null;
        }
    } = Memory;

    // Keep the positional fields in their original checkpoint order.
    public Goal Goal { get; init; } = Goal;
    public int Detour { get; init; } = Detour;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Encounter[]? Encounters { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampCustom? Custom { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BornAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WedgeAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? TimberFrom { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TimberExpedition? Expedition { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Provision? Provision { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SawFireAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Ember? Ember { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RiverTrip? Trip { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RouteLesson? Directions { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HomeClaim? Claim { get; init; }

    internal int PlotId => Claim?.PlotId ?? Id;

    internal bool Dead => Goal.Code is Act.Died or Act.Starved;

    // Lazy releases the source array after making the reader's private copy.
    private sealed class ObservedTrail(Cell[] steps)
    {
        internal int Length { get; } = steps.Length;
        internal Lazy<Cell[]> Cells { get; } = new(steps.ToArray);
    }

    private ObservedTrail? TrailCopy { get; init; }
    internal int? TrailLength => TrailCopy?.Length ?? Trail?.Length;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell[]? Trail
    {
        get => field ?? TrailCopy?.Cells.Value;
        init
        {
            field = value;
            TrailCopy = null;
        }
    }

    // Discoveries replace the live arrays. Readers get their own editable
    // copies on demand. Restores detach immediately from caller-owned input.
    internal Person Copy(bool forSnapshot)
    {
        // For short lists the lazy wrapper costs more than the copy.
        bool deferMemory = forSnapshot && Memory.Length > 16;
        return this with
        {
            Memory = deferMemory ? [] : [.. Memory],
            MemoryCopy = deferMemory ? new(Memory.ToArray) : null,
            Encounters = Encounters?.ToArray(),
            Trail = forSnapshot ? null : Trail?.ToArray(),
            TrailCopy = forSnapshot && Trail is { } cells ? new(cells) : null,
            Sites = Sites?.ToArray(),
            Trip = Trip?.Copy(),
            Directions = Directions?.Copy()
        };
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Lead? Lead { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ParentId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Caregiver? Caregiver { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampSight[]? Sites { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShelterLesson? Lesson { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampBase? Base { get; init; }
}
public partial record Incident(int Tick, int PersonId, Act Code, string Detail, int? PatchId = null)
{
    public Act Code { get; } = Code;
    public string Kind { get; init; } = Code.Label();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Exchange? Exchange { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DryingJob? DryingJob { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClayPot? Pot { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MealChoice? MealChoice { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MealPartnerId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? CampSite { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? Tree { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? RiverStep { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FireId { get; init; }
}
public partial record Snapshot(string Rules, int Seed, int Tick, string[] Terrain, Patch[] Patches,
    Person[] People, IReadOnlyList<Incident> Events)
{
    // Simulation updates replace rows. Keep this hour's references until a
    // caller needs its own editable roster, even if the world has moved on.
    private readonly Lazy<Person[]>? peopleCopy;
    internal Person[] PersonRows
    {
        get => peopleCopy is { IsValueCreated: false } ? field : People;
        init
        {
            field = value;
            peopleCopy = new(() => World.CapturePeople(value));
        }
    } = [];

    public Person[] People
    {
        get => peopleCopy?.Value ?? field;
        init
        {
            field = value;
            peopleCopy = null;
        }
    } = People;

    // Keep the positional properties in their original serialization order.
    public IReadOnlyList<Incident> Events { get; init; } = Events;

    [JsonIgnore]
    public RuleSet Level => RuleSets.Parse(Rules);
    public bool Wraps => Level.Wraps;
    public bool HasCouncils => Level.HasCouncils;
    public bool HasEmbers => Level.HasEmbers;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PopulationLimit { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CoastalFounders => Level.HasCoastalFounders ? CoastalVillage.Population(Seed) : null;

    // Private to this run. Never serialized into a save or observer response.
    internal World.ReplayIndex? History { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Ecology? Ecology { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AnimalSite[]? Wildlife => Ecology?.Encounters(PersonRows, Tick, Seed).ToArray();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NewAge[]? NewAges { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ReserveCapacity => Level.HasReserves ? World.ReserveCapacity : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WoodpileCapacity => Level.HasSettlements ? World.WoodpileCapacity : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TimberRegrowHours => Frontier.TimberRegrowHours(Level, Patches[0].RegrowHours != 0);

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExtinctAt => Level.HasAges && PersonRows.All(p => p.Dead)
        ? PersonRows.Max(p => p.Goal.Since) : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? HoursPerYear => Level.HasLifetimes ? Frontier.HoursPerYear : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CareHours => Level.HasFamilies ? World.IndependentAge : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Felling[]? Fellings { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Hearth? Fire { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Hearth[]? Kindled { get; init; }

    // The world replaces camps and their nested arrays on change. The map
    // can compare the captured rows, but must copy any row it sends out.
    private readonly Lazy<Camp[]>? campCopy;
    internal Camp[]? CampRows
    {
        get => campCopy is { IsValueCreated: false } ? field : Camps;
        init
        {
            field = value;
            campCopy = value == null ? null : new(() => Array.ConvertAll(value, c => c.Copy()));
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Camp[]? Camps
    {
        get => campCopy?.Value ?? field;
        init
        {
            field = value;
            CampRows = null;
        }
    }

    private readonly Lazy<ShelterPlot[]>? shelterCopy;
    internal ShelterPlot[]? ShelterRows
    {
        get => shelterCopy is { IsValueCreated: false } ? field : Shelters;
        init
        {
            field = value;
            shelterCopy = value == null ? null : new(() => Array.ConvertAll(value, plot => plot.Copy()));
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShelterPlot[]? Shelters
    {
        get => shelterCopy?.Value ?? field;
        init
        {
            field = value;
            ShelterRows = null;
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Season => Frontier.SeasonAt(Level, Tick)?.ToString();
}

// A disposable fixture. Seed variation is arithmetic, with no mutable random streams.
internal static class Valley
{
    internal const int Width = 28;
    internal const int Height = 18;
    internal static int Bank(int y) => y switch { < 3 => 11, < 5 => 12, < 12 => 13, < 14 => 14, _ => 15 };

    public static string[] Landscape(int seed)
    {
        var rows = new string[Height];
        int ford = 9 + seed % 3;
        for (int y = 0; y < rows.Length; y++)
        {
            var row = new string('.', Width).ToCharArray();
            int bank = Bank(y);
            row[bank] = row[bank + 1] = y == ford ? '=' : '~';
            rows[y] = new string(row);
        }
        return rows;
    }

    public static Patch[] Food(int seed, bool regrowth, bool firstWeek, bool explore)
    {
        Patch Fruit(int id, string name, Cell site, int capacity, int hours) =>
            new(id, name, site, capacity, capacity, regrowth ? hours : 0);

        if (firstWeek)
            return [
                Fruit(0, "Redcurrant bank", new(9, 6), 1, 24),
                Fruit(1, "Pear grove", new(18, 7), 40 + seed % 7, 12)
            ];

        return [
            Fruit(0, "Redcurrant bank", new(9, 6), 1, 12),
            Fruit(1, "Pear grove", new(18, 7), 6 + seed % 3, 5),
            Fruit(2, "Hill pears", new(5, 3), 5, 5),
            Fruit(3, "Low orchard", new(8, 12), 6, 5),
            Fruit(4, "Bend pears", new(22, 12), 6, explore ? 12 : 5)
        ];
    }

    public static Person[] Founders(Patch[] patches, bool firstWeek)
    {
        // Prior experience of this strip of land, not a live feed of patch inventories.
        Person Founder(int id, string name, Cell home, int hunger, int thirst, int detour)
        {
            var known = patches.Where(p => Familiar(home, p.Site))
                .Select(p => new Sighting(p.Id, p.Portions, 0)).ToArray();
            return new(id, name, home, home, hunger, thirst, 0, known,
                new(Act.AtCover, "Resting where the trees give shelter.", 0), detour);
        }

        Person[] original = [
            Founder(0, "Ana", new(5, 11), 39, 4, 0),
            Founder(1, "Bram", new(5, 6), 39, 8, 0),
            Founder(2, "Cora", new(9, 2), 39, 34, firstWeek ? 0 : 2),
            Founder(3, "Ivo", new(22, 10), 35, 22, firstWeek ? 0 : 4)
        ];
        if (firstWeek) return original;

        return [
            .. original,
            Founder(4, "Dara", new(4, 4), 17, 27, 2),
            Founder(5, "Ena", new(7, 4), 6, 9, 4),
            Founder(6, "Finn", new(10, 3), 39, 34, 0),
            Founder(7, "Gwen", new(8, 7), 28, 2, 2),
            Founder(8, "Hale", new(11, 7), 34, 14, 0),
            Founder(9, "Jori", new(4, 8), 13, 31, 4),
            Founder(10, "Kira", new(6, 9), 30, 12, 2),
            Founder(11, "Lio", new(9, 10), 20, 22, 0),
            Founder(12, "Mara", new(12, 10), 7, 8, 4),
            Founder(13, "Nell", new(4, 13), 11, 40, 0),
            Founder(14, "Oren", new(6, 14), 22, 6, 2),
            Founder(15, "Pia", new(11, 13), 3, 18, 4),
            Founder(16, "Quin", new(15, 3), 37, 16, 0),
            Founder(17, "Rae", new(18, 3), 31, 4, 4),
            Founder(18, "Sela", new(21, 3), 16, 32, 2),
            Founder(19, "Tavi", new(24, 4), 4, 19, 0),
            Founder(20, "Una", new(16, 6), 9, 43, 2),
            Founder(21, "Vale", new(21, 6), 35, 21, 4),
            Founder(22, "Wren", new(23, 7), 24, 3, 0),
            Founder(23, "Yara", new(16, 9), 13, 26, 4),
            Founder(24, "Zev", new(19, 9), 32, 38, 0),
            Founder(25, "Ari", new(24, 10), 25, 12, 2),
            Founder(26, "Bela", new(18, 12), 20, 41, 4),
            Founder(27, "Cai", new(20, 13), 2, 30, 0),
            Founder(28, "Dina", new(23, 14), 27, 7, 2),
            Founder(29, "Esme", new(17, 14), 10, 17, 0)
        ];
    }

    // Two adult generations in the same founding party. Kin start on the same
    // bank, but every sighting and route still belongs to just one person.
    internal static void LinkFamilies(Person[] founders)
    {
        foreach (var bank in founders.GroupBy(p => p.Home.X < 13))
        {
            var family = bank.ToArray();
            for (int i = 1; i < family.Length; i += 2)
            {
                var child = family[i];
                founders[child.Id] = child with { ParentId = family[i - 1].Id };
            }
        }
    }

    // West-bank foragers know the crossing. East-bank foragers stay on their side.
    internal static bool Familiar(Cell home, Cell cell) =>
        Frontier.InVale(home) && cell.Y is >= 2 and <= 14 && (home.X < 13 ? cell.X is >= 4 and <= 19 : cell.X is >= 14 and <= 24);

    internal static Cell[] Neighbors(Cell cell, bool wraps = false)
    {
        var result = new Cell[4];
        FillNeighbors(cell, wraps, result);
        return result;
    }

    internal static void FillNeighbors(Cell cell, bool wraps, Span<Cell> neighbors)
    {
        neighbors[0] = new(wraps ? Frontier.Longitude(cell.X + 1) : cell.X + 1, cell.Y);
        neighbors[1] = new(cell.X, cell.Y + 1);
        neighbors[2] = new(wraps ? Frontier.Longitude(cell.X - 1) : cell.X - 1, cell.Y);
        neighbors[3] = new(cell.X, cell.Y - 1);
    }

    public static (Cell Step, int Distance)? ToWater(string[] terrain, Person person, Frontier? frontier,
        List<Cell>? course = null, ImmutableArray<Cell> wells = default)
    {
        bool wraps = frontier?.Wraps == true;
        bool Arrived(Cell here) =>
            !wells.IsDefault && wells.Contains(here) ||
            ByFamiliarRiver(terrain, person.Home, here, wraps) ||
            (OnTrail(person, here) && frontier?.Shore(here) is { } source && Frontier.Fresh(source.Code));
        if (course != null || person.Trail is not { Length: > 32 } trail || Frontier.InVale(person.Home))
            return Walk(terrain, person, wraps, Arrived, course: course, wells: wells);

        // River journeys omit wells even when the traveller knows of one.
        var map = WalkMap.Of(person);
        if (WaterPaths.TryGetValue(trail, out var route) && route.Frontier == frontier &&
            route.Wells == wells && route.Map == map)
        {
            int index = route.Steps.IndexOf(person.At);
            if (index >= 0)
            {
                int distance = route.Steps.Count - index - 1;
                return (distance == 0 ? person.At : route.Steps[index + 1], distance);
            }
        }
        List<Cell> steps = [];
        var result = Walk(terrain, person, wraps, Arrived, course: steps, wells: wells);
        if (result != null)
        {
            steps.Insert(0, person.At);
            WaterPaths.AddOrUpdate(trail, new(frontier, wells, map, steps));
        }
        return result;
    }

    private sealed record WaterPath(Frontier? Frontier, ImmutableArray<Cell> Wells, WalkMap Map, List<Cell> Steps);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cell[], WaterPath> WaterPaths = new();

    private static bool ByFamiliarRiver(string[] terrain, Cell home, Cell here, bool wraps)
    {
        if (!Frontier.InVale(home)) return false;
        Span<Cell> neighbors = stackalloc Cell[4];
        FillNeighbors(here, wraps, neighbors);
        foreach (var cell in neighbors)
            if (Familiar(home, cell) && terrain[cell.Y][cell.X] == '~') return true;
        return false;
    }

    // Shortest walk over familiar, static ground. Stop beside a bush or at home.
    public static (Cell Step, int Distance)? Route(string[] terrain, Person person, Cell target, int reach, bool wraps)
    {
        int distance = person.At.Distance(target, wraps);
        if (distance <= reach) return (person.At, 0);

        var trail = person.Trail;
        bool remember = distance >= 8 && trail is { Length: > 32 } && !Frontier.InVale(person.Home) &&
            (reach == 1 || reach == 0 && (target == person.Home || target == person.Base?.Site));
        var paths = reach == 1 ? Approaches : Homeward;
        var map = remember ? WalkMap.Of(person) : default;

        // With the same edge costs, the remaining steps also win the same
        // effort, distance, path and neighbour-order ties from each stop.
        if (remember && paths.TryGetValue(trail!, out var route) && route.Target == target &&
            route.Wraps == wraps && route.Map == map)
        {
            int index = route.Steps.IndexOf(person.At);
            if (index >= 0) return (route.Steps[index + 1], route.Steps.Count - index - 1);
        }
        var lookup = new TrailLookup(trail, buildIndex: true);
        // Even a nearby unknown destination can exhaust the walker's entire trail.
        // Arrival at the starting cell was checked above. Bridges can only remove edges.
        if (lookup.IsIndexed && reach is 0 or 1 &&
            Frontier.Contains(target, wraps) && Frontier.Contains(person.At, wraps) &&
            !HasKnownApproach(person.Home, lookup, target, reach, wraps)) return null;

        List<Cell>? steps = remember ? [] : null;
        var result = Search(terrain, person, wraps, here => here.Distance(target, wraps) <= reach, lookup, steps, default);
        if (result != null && steps != null)
        {
            steps.Insert(0, person.At);
            paths.AddOrUpdate(trail!, new(target, wraps, map, steps));
        }
        return result;
    }

    private static bool HasKnownApproach(Cell home, TrailLookup trail, Cell target, int reach, bool wraps)
    {
        if (Familiar(home, target) || trail.Contains(target)) return true;
        if (reach == 0) return false;
        Span<Cell> neighbors = stackalloc Cell[4];
        FillNeighbors(target, wraps, neighbors);
        foreach (var next in neighbors)
            if (Familiar(home, next) || trail.Contains(next)) return true;
        return false;
    }

    private sealed record ReturnPath(Cell Target, bool Wraps, WalkMap Map, List<Cell> Steps);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cell[], ReturnPath> Homeward = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cell[], ReturnPath> Approaches = new();

    // Terrain at the edge of a trail is visible from that trail. A distant
    // tree, its suitability and whether it is still standing are not.
    public static Cell? Explore(string[] terrain, Person person, Frontier land)
    {
        // A shortest walk keeps its tie order until a discovery changes the trail or its edges.
        var trail = !Frontier.InVale(person.Home) ? person.Trail : null;
        var map = trail is { Length: > 32 } ? WalkMap.Of(person) : default;
        if (trail is { Length: > 32 } && Outward.TryGetValue(trail, out var route) &&
            route.Land == land && route.Map == map)
        {
            int index = route.Steps.IndexOf(person.At);
            if (index >= 0 && index + 1 < route.Steps.Count) return route.Steps[index + 1];
        }

        Cell? exit = null;
        bool AtEdge(Cell here)
        {
            Span<Cell> neighbors = stackalloc Cell[4];
            FillNeighbors(here, land.Wraps, neighbors);
            foreach (var next in neighbors)
            {
                if (!Frontier.Contains(next, land.Wraps) || Familiar(person.Home, next) ||
                    OnTrail(person, next) || Frontier.Water(land.Terrain(next)) ||
                    !person.AllowsBridgeStep(here, next)) continue;
                exit = next;
                return true;
            }
            return false;
        }
        List<Cell>? steps = trail is { Length: > 32 } ? [] : null;
        var path = Walk(terrain, person, land.Wraps, AtEdge, course: steps);
        if (path?.Distance == 0) return exit;
        if (path != null && steps != null)
        {
            steps.Insert(0, person.At);
            Outward.AddOrUpdate(trail!, new(land, map, steps));
        }
        return path?.Step;
    }

    private sealed record ExplorationPath(Frontier Land, WalkMap Map, List<Cell> Steps);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cell[], ExplorationPath> Outward = new();

    internal static (Cell Step, int Distance)? Walk(string[] terrain, Person person, bool wraps, Func<Cell, bool> arrived,
        List<Cell>? course = null, ImmutableArray<Cell> wells = default)
    {
        if (arrived(person.At)) return (person.At, 0);
        return Search(terrain, person, wraps, arrived, new(person.Trail, buildIndex: true), course, wells);
    }

    private static (Cell Step, int Distance)? Search(string[] terrain, Person person, bool wraps, Func<Cell, bool> arrived,
        TrailLookup trail, List<Cell>? course, ImmutableArray<Cell> wells)
    {
        using var buffers = WalkBuffers.Rent();
        var frontier = buffers.Frontier;
        var previous = buffers.Previous;
        var streets = person.Streets.IsDefault ? null : buffers.Streets ??= new();
        HashSet<Cell>? visited = null;
        if (streets == null)
        {
            if (course == null)
            {
                visited = buffers.Visited ??= [];
                visited.Add(person.At);
            }
            else previous.Add(person.At, person.At);
            frontier.Enqueue((person.At, person.At, 0));
        }
        else streets.Start(person);
        Span<Cell> neighbors = stackalloc Cell[4];
        (Cell Step, Cell Here, int Distance) path;
        while (streets == null ? frontier.TryDequeue(out path) : streets.Take(out path))
        {
            var (step, here, distance) = path;
            if (distance > 0 && arrived(here))
            {
                if (course != null)
                {
                    for (var at = here; at != person.At; at = previous[at]) course.Add(at);
                    course.Reverse();
                }
                return (step, distance);
            }

            FillNeighbors(here, wraps, neighbors);
            foreach (var next in neighbors)
            {
                // A well seen from the trail permits the last step, not a map beyond it.
                bool known = Familiar(person.Home, next) && terrain[next.Y][next.X] != '~' ||
                    trail.Contains(next) ||
                    !wells.IsDefault && wells.Contains(next);
                if (!known || !person.AllowsBridgeStep(here, next)) continue;
                var first = distance == 0 ? next : step;
                if (streets != null)
                {
                    if (streets.Offer(person, first, here, next, distance + 1) && course != null) previous[next] = here;
                }
                else if (visited != null ? visited.Add(next) : previous.TryAdd(next, here))
                    frontier.Enqueue((first, next, distance + 1));
            }
        }
        return null;
    }

    // A walk has usually indexed this trail already. Avoid building a set just to take one step.
    internal static bool OnTrail(Person person, Cell site) =>
        new TrailLookup(person.Trail, buildIndex: false).Contains(site);
}
