namespace Firmament.Core;

internal enum Season { Spring, Summer, Autumn, Winter }

// Frontier-1: every sample depends only on the world seed and absolute cell.
// No allocated region, observation or discovery order participates in generation.
public sealed class Frontier
{
    public const string FirstExpedition = "frontier-1";
    public const string Watching = "frontier-2";
    public const string Rules = "frontier-3";
    public const string Seasonal = "frontier-4";
    public const string Shelters = "frontier-5";
    public static bool IsFrontier(string rules) => rules is FirstExpedition or Watching or Rules or Seasonal or Shelters;

    internal static Season? SeasonAt(string rules, int hour) =>
        rules is Seasonal or Shelters ? (Season)(hour / (7 * 24) % 4) : null;

    public const int RegionSize = 32;
    private const int OverviewSize = 128;
    public const int Radius = 16_384;
    private readonly int seed;
    private readonly string[] home;

    public Frontier(int seed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        this.seed = seed;
        home = Valley.Landscape(seed);
    }

    public static bool Contains(Cell at) =>
        at.X is >= -Radius and < Radius && at.Y is >= -Radius and < Radius;

    public static bool InVale(Cell at) =>
        at.X is >= 0 and < Valley.Width && at.Y is >= 0 and < Valley.Height;

    public static bool HasRegion(int x, int y, int step = 1)
    {
        if (step is not (1 or 2 or 8 or 32 or 64)) return false;
        int limit = Radius / (step == 1 ? RegionSize : OverviewSize * step);
        return x >= -limit && x < limit && y >= -limit && y < limit;
    }

    // At a distance sample the middle cell of each square, never a second terrain generator.
    public string[] Region(int x, int y, int step = 1)
    {
        if (!HasRegion(x, y, step))
            throw new ArgumentOutOfRangeException(nameof(x), "Region outside the frontier.");
        int size = step == 1 ? RegionSize : OverviewSize;
        int left = x * size * step + step / 2;
        int top = y * size * step + step / 2;
        var rows = new string[size];
        var row = new char[size];
        for (int j = 0; j < size; j++)
        {
            for (int i = 0; i < size; i++)
                row[i] = Terrain(new Cell(left + i * step, top + j * step));
            rows[j] = new string(row);
        }
        return rows;
    }

    public char Terrain(Cell at)
    {
        if (!Contains(at)) throw new ArgumentOutOfRangeException(nameof(at));
        if (InVale(at)) return home[at.Y][at.X];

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

    internal Patch? WildFruit(Cell site, int id, bool regrowth)
    {
        if (!Contains(site) || InVale(site)) return null;
        char biome = Terrain(site);
        int abundance = biome switch
        {
            'f' => 24,
            'g' or 'm' or 'p' => 14,
            's' => 7,
            _ => 0
        };
        if (Sample(site.X, site.Y, 6) >= abundance) return null;
        int capacity = biome == 'f' ? 4 : 2;
        return new(id, $"Wild pears ({site.X}, {site.Y})", site, capacity, capacity, regrowth ? 24 : 0);
    }

    // Integer interpolation across the same lattice on both sides of zero.
    private int Field(Cell at, int spacing, int layer)
    {
        int u = ((at.X % spacing) + spacing) % spacing;
        int v = ((at.Y % spacing) + spacing) % spacing;
        int x = (at.X - u) / spacing;
        int y = (at.Y - v) / spacing;
        int Row(int j) => Sample(x, j, layer) * (spacing - u) + Sample(x + 1, j, layer) * u;
        return (Row(y) * (spacing - v) + Row(y + 1) * v) / (spacing * spacing);
    }

    private int Sample(int x, int y, int layer)
    {
        unchecked
        {
            uint n = (uint)seed ^ (uint)x * 0x9e3779b1u ^ (uint)y * 0x85ebca77u ^ (uint)layer * 0xc2b2ae3du;
            n = (n ^ (n >> 16)) * 0x7feb352du;
            n = (n ^ (n >> 15)) * 0x846ca68bu;
            return (int)((n ^ (n >> 16)) & 255);
        }
    }
}
