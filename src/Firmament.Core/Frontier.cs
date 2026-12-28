namespace Firmament.Core;

internal enum Season { Spring, Summer, Autumn, Winter }

// Frontier-1: every sample depends only on the world seed and absolute cell.
// No allocated region, observation or discovery order participates in generation.
public sealed class Frontier
{
    private const int HoursPerSeason = 7 * 24;
    public const int HoursPerYear = 4 * HoursPerSeason;
    internal static int? TimberRegrowHours(RuleSet rules, bool regrowth) =>
        rules.HasTimberRegrowth && regrowth ? 5 * HoursPerYear : null;

    internal static Season? SeasonAt(RuleSet rules, int hour) =>
        rules.HasSeasons ? (Season)(hour / HoursPerSeason % 4) : null;

    public const int RegionSize = 32;
    private const int OverviewSize = 128;
    public const int Radius = 16_384;
    public const int Circumference = 4 * Radius;
    private readonly PlanetMap? planet;
    internal void SizeTerrainCache(int residents) => planet?.SizeTerrainCache(residents);
    internal IEnumerable<Cell> CoastalRivers => planet?.CoastalRivers ?? [];
    internal Waterways.Reach? RiverAt(Cell p) => planet?.RiverAt(p);
    public bool Wraps { get; }
    private readonly int seed;
    private readonly string[] home;

    public Frontier(int seed, bool planet = false, bool waterways = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        this.seed = seed;
        home = Valley.Landscape(seed);
        Wraps = planet;
        if (planet) this.planet = new PlanetMap(this, waterways);
    }

    public static bool Contains(Cell at, bool wraps = false)
    {
        int half = wraps ? Circumference / 2 : Radius;
        return at.X >= -half && at.X < half && at.Y is >= -Radius and < Radius;
    }

    public static int Longitude(int x) =>
        (unchecked(x + Circumference / 2) & (Circumference - 1)) - Circumference / 2;

    public static bool Fresh(char code) => code is '~' or 'l' or 'w';
    public static bool Water(char code) => Fresh(code) || code is 'o' or 'O';

    public IEnumerable<Cell> Neighbors(Cell at)
    {
        if (!Contains(at, Wraps)) throw new ArgumentOutOfRangeException(nameof(at));
        return Valley.Neighbors(at, Wraps).Where(c => Contains(c, Wraps));
    }

    internal int Neighbors(Cell at, Span<Cell> buffer)
    {
        if (!Contains(at, Wraps)) throw new ArgumentOutOfRangeException(nameof(at));
        Valley.FillNeighbors(at, Wraps, buffer);
        int count = 0;
        foreach (var cell in buffer[..4])
            if (Contains(cell, Wraps)) buffer[count++] = cell;
        return count;
    }

    // A fresh source takes precedence when a river meets the sea.
    internal (Cell Site, char Code)? Shore(Cell at)
    {
        (Cell, char)? salt = null;
        Span<Cell> neighbors = stackalloc Cell[4];
        int count = Neighbors(at, neighbors);
        foreach (var cell in neighbors[..count])
        {
            char code = Terrain(cell);
            if (Fresh(code)) return (cell, code);
            if (Water(code)) salt = (cell, code);
        }
        return salt;
    }

    public static bool InVale(Cell at) =>
        at.X is >= 0 and < Valley.Width && at.Y is >= 0 and < Valley.Height;

    public static bool HasRegion(int x, int y, int step = 1, bool wraps = false)
    {
        if (step is not (1 or 2 or 8 or 32 or 64)) return false;
        int limit = Radius / (step == 1 ? RegionSize : OverviewSize * step);
        int columns = wraps ? limit * 2 : limit;
        return x >= -columns && x < columns && y >= -limit && y < limit;
    }

    // Sample the middle cell. At regional scales also retain narrow waterways
    // crossing the sampled square, so tributaries don't turn into dotted lines.
    public string[] Region(int x, int y, int step = 1)
    {
        if (!HasRegion(x, y, step, Wraps))
            throw new ArgumentOutOfRangeException(nameof(x), "Region outside the frontier.");
        int size = step == 1 ? RegionSize : OverviewSize;
        int left = x * size * step + step / 2;
        int top = y * size * step + step / 2;
        var rows = new string[size];
        var row = new char[size];
        for (int j = 0; j < size; j++)
        {
            for (int i = 0; i < size; i++)
                row[i] = Survey(new Cell(left + i * step, top + j * step), step);
            rows[j] = new string(row);
        }
        return rows;
    }

    private char Survey(Cell at, int step)
    {
        char center = Terrain(at);
        if (step is not (2 or 8) || Water(center) || center == '=' || planet?.MayCross(at, step) != true)
            return center;
        for (int y = at.Y - step / 2; y < at.Y + step / 2; y++)
            for (int x = at.X - step / 2; x < at.X + step / 2; x++)
            {
                char code = Terrain(new(x, y));
                if (code is '~' or 'w' or '=') return code;
            }
        return center;
    }

    public char Terrain(Cell at)
    {
        if (!Contains(at, Wraps)) throw new ArgumentOutOfRangeException(nameof(at));
        if (InVale(at)) return home[at.Y][at.X];
        if (planet != null) return planet.Terrain(at);

        // Continue the two-cell river from either end of the existing valley.
        int edge = Math.Clamp(at.Y, 0, Valley.Height - 1);
        int bank = Valley.Bank(edge) + (Field(new(0, at.Y), 32, 3) - Field(new(0, edge), 32, 3)) / 16;
        if (at.X == bank || at.X == bank + 1) return '~';

        int heat = (Field(at, 48, 1) * 2 + Field(at, 12, 4)) / 3;
        int rain = (Field(at, 36, 2) * 2 + Field(at, 9, 5)) / 3;
        if (Math.Abs(at.X - bank) < 4) return 'm';
        if (heat >= 155) return rain < 120 ? 'd' : 's';
        if (heat < 97) return rain < 105 ? 'r' : 'p';
        return rain >= 137 ? 'f' : 'g';
    }

    public static int ThirstCost(char terrain) => terrain is 'd' or 's' ? 4 : 2;

    internal static string Name(char terrain) => terrain switch
    {
        'd' => "hot badlands",
        's' => "hot scrub",
        'r' => "cold uplands",
        'p' => "pine forest",
        'm' => "river marsh",
        'h' => "mountain ridge",
        'i' => "polar tundra",
        'b' => "sandy coast",
        'l' => "lake",
        'w' => "spring",
        '~' => "river",
        'o' or 'O' => "salt sea",
        'f' => "woodland",
        'g' => "grassland",
        _ => "Alder Vale"
    };

    internal ShelterPlot Bed(Cell site)
    {
        int trees = Sample(site.X, site.Y, 7);
        var corner = (Corner)(trees % 4);
        Corner[] forks = (trees / 4 % 3) switch
        {
            0 => [],
            1 => [corner],
            _ => [corner, (Corner)((trees + 1) % 4)]
        };
        return new(site, forks, 2 + Sample(site.X, site.Y, 8) % 3, false, []);
    }

    // Only straight young stems yield a building pole. The established forks
    // over a bed and the trees bearing wild fruit are separate resources.
    internal bool HasTimber(Cell site)
    {
        if (InVale(site) || !Contains(site, Wraps)) return false;
        int density = Terrain(site) switch
        {
            'f' or 'p' => 44,
            'g' or 'm' => 24,
            's' => 10,
            _ => 0
        };
        return Sample(site.X, site.Y, 31) < density && WildFruit(site, 0, false, true) == null;
    }

    // Immutable local survey. The selected hour's fellings belong to the
    // snapshot, so revisiting an earlier hour can put the tree back.
    public int[] TimberSites(int x, int y)
    {
        if (!HasRegion(x, y, 1, Wraps)) throw new ArgumentOutOfRangeException(nameof(x));
        var sites = new List<int>();
        for (int i = 0; i < RegionSize * RegionSize; i++)
            if (HasTimber(new(x * RegionSize + i % RegionSize, y * RegionSize + i / RegionSize))) sites.Add(i);
        return [.. sites];
    }

    internal Patch? WildFruit(Cell site, int id, bool regrowth, bool riverbanks, bool blackberries = false)
    {
        if (!Contains(site, Wraps) || InVale(site)) return null;
        char biome = Terrain(site);
        // A wet root zone changes fruit odds, not the heat of the walk.
        if (riverbanks && biome is 'd' or 's' && Shore(site) is { } shore && Fresh(shore.Code))
            biome = 'm';
        int abundance = biome switch
        {
            'f' => 24,
            'g' or 'm' or 'p' => 14,
            's' => 7,
            _ => 0
        };
        int roll = Sample(site.X, site.Y, 6);
        if (roll >= abundance) return null;
        // Divide the existing woodland sites without moving fruit or timber.
        bool bush = blackberries && biome == 'f' && roll < abundance / 4;
        string fruit = bush ? "Blackberry bush" : "Wild pears";
        int capacity = biome == 'f' ? 4 : 2;
        return new(id, $"{fruit} ({site.X}, {site.Y})", site, capacity, capacity, regrowth ? 24 : 0)
        {
            IsBlackberry = bush
        };
    }

    // Integer interpolation across the same lattice on both sides of zero.
    internal int Field(Cell at, int spacing, int layer)
    {
        int u = ((at.X % spacing) + spacing) % spacing;
        int v = ((at.Y % spacing) + spacing) % spacing;
        int x = (at.X - u) / spacing;
        int y = (at.Y - v) / spacing;
        // Planet fields use power-of-two spacings. The last interval
        // interpolates back to the first lattice point at the date line.
        int Column(int i) => Wraps ? i & (Circumference / spacing - 1) : i;
        int Row(int j) => Sample(Column(x), j, layer) * (spacing - u) + Sample(Column(x + 1), j, layer) * u;
        return (int)(((long)Row(y) * (spacing - v) + (long)Row(y + 1) * v) / (spacing * spacing));
    }

    internal int Sample(int x, int y, int layer) => Sample(seed, x, y, layer);

    internal static int Sample(int seed, int x, int y, int layer) => SampleNumber(seed, x, y, layer) & 255;

    internal static int SampleNumber(int seed, int x, int y, int layer)
    {
        unchecked
        {
            uint n = (uint)seed ^ (uint)x * 0x9e3779b1u ^ (uint)y * 0x85ebca77u ^ (uint)layer * 0xc2b2ae3du;
            n = (n ^ (n >> 16)) * 0x7feb352du;
            n = (n ^ (n >> 15)) * 0x846ca68bu;
            return (int)((n ^ (n >> 16)) & int.MaxValue);
        }
    }
}
