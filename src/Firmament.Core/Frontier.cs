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
    public const string Planet = "frontier-6";
    public const string Migration = "frontier-7";
    public const string Riverbanks = "frontier-8";
    public const string SharedCamps = "frontier-9";
    public const string Teaching = "frontier-10";
    public const string Lifetimes = "frontier-11";
    public const string Timber = "frontier-12";
    public const string Families = "frontier-13";
    public const string SharedCare = "frontier-14";
    public const string FoodSharing = "frontier-15";
    public const string FoodStorage = "frontier-16";
    public const string FirstFire = "frontier-17";
    public const string RiverJourneys = "frontier-18";
    public const string RouteTeaching = "frontier-19";
    public const string Embers = "frontier-20";
    public const string CampStores = "frontier-21";
    public const string Ages = "frontier-22";
    public const string Reserves = "frontier-23";
    public const string Councils = "frontier-24";
    public const string CampFamilies = "frontier-25";
    public const string Inheritance = "frontier-26";
    public const string Expeditions = "frontier-27";
    public const string Settlements = "frontier-28";
    public const string TimberRegrowth = "frontier-29";
    public const string PoleSharing = "frontier-30";
    public const string FoodAndWater = "frontier-31";
    public const string Trust = "frontier-32";
    public const string Trade = "frontier-33";
    public const string Traditions = "frontier-34";
    public static bool HasTrade(string rules) => rules is Trade or Traditions;
    public static bool HasTrust(string rules) => rules == Trust || HasTrade(rules);
    public static bool HasFoodAndWater(string rules) => rules == FoodAndWater || HasTrust(rules);
    public static bool HasPoleSharing(string rules) => rules == PoleSharing || HasFoodAndWater(rules);
    private static bool HasTimberRegrowth(string rules) => rules == TimberRegrowth || HasPoleSharing(rules);
    public static bool HasSettlements(string rules) => rules == Settlements || HasTimberRegrowth(rules);
    public static bool HasExpeditions(string rules) => rules == Expeditions || HasSettlements(rules);
    public static bool HasInheritance(string rules) => rules == Inheritance || HasExpeditions(rules);
    public static bool HasCampFamilies(string rules) => rules == CampFamilies || HasInheritance(rules);
    public static bool HasCouncils(string rules) => rules == Councils || HasCampFamilies(rules);
    public static bool HasReserves(string rules) => rules == Reserves || HasCouncils(rules);
    public static bool HasAges(string rules) => rules == Ages || HasReserves(rules);
    public static bool HasCampStores(string rules) => rules == CampStores || HasAges(rules);
    public static bool HasEmbers(string rules) => rules == Embers || HasCampStores(rules);
    public static bool HasRouteTeaching(string rules) => rules == RouteTeaching || HasEmbers(rules);
    public static bool HasJourneys(string rules) => rules == RiverJourneys || HasRouteTeaching(rules);
    public static bool HasFire(string rules) => rules == FirstFire || HasJourneys(rules);
    public static bool HasFoodStorage(string rules) => rules == FoodStorage || HasFire(rules);
    public static bool HasFoodSharing(string rules) => rules == FoodSharing || HasFoodStorage(rules);
    public static bool HasSharedCare(string rules) => rules == SharedCare || HasFoodSharing(rules);
    public static bool HasFamilies(string rules) => rules == Families || HasSharedCare(rules);
    public static bool HasTimberRules(string rules) => rules == Timber || HasFamilies(rules);
    public static bool HasLifetimes(string rules) => rules == Lifetimes || HasTimberRules(rules);
    public static bool IsPlanet(string rules) => rules is Planet or Migration or Riverbanks or SharedCamps or Teaching || HasLifetimes(rules);
    public static bool IsFrontier(string rules) => rules is FirstExpedition or Watching or Rules or Seasonal or Shelters || IsPlanet(rules);

    private const int HoursPerSeason = 7 * 24;
    public const int HoursPerYear = 4 * HoursPerSeason;
    internal static int? TimberRegrowHours(string rules, bool regrowth) =>
        HasTimberRegrowth(rules) && regrowth ? 5 * HoursPerYear : null;

    internal static Season? SeasonAt(string rules, int hour) =>
        rules is Seasonal or Shelters || IsPlanet(rules) ? (Season)(hour / HoursPerSeason % 4) : null;

    public const int RegionSize = 32;
    private const int OverviewSize = 128;
    public const int Radius = 16_384;
    public const int Circumference = 4 * Radius;
    private readonly PlanetMap? planet;
    public bool Wraps { get; }
    private readonly int seed;
    private readonly string[] home;

    public Frontier(int seed, bool planet = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        this.seed = seed;
        home = Valley.Landscape(seed);
        Wraps = planet;
        if (planet) this.planet = new PlanetMap(this);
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

    // A fresh source takes precedence when a river meets the sea.
    internal (Cell Site, char Code)? Shore(Cell at)
    {
        (Cell, char)? salt = null;
        foreach (var cell in Neighbors(at))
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

    // At a distance sample the middle cell of each square, never a second terrain generator.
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
                row[i] = Terrain(new Cell(left + i * step, top + j * step));
            rows[j] = new string(row);
        }
        return rows;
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

    internal Patch? WildFruit(Cell site, int id, bool regrowth, bool riverbanks)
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
        if (Sample(site.X, site.Y, 6) >= abundance) return null;
        int capacity = biome == 'f' ? 4 : 2;
        return new(id, $"Wild pears ({site.X}, {site.Y})", site, capacity, capacity, regrowth ? 24 : 0);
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

    internal int Sample(int x, int y, int layer)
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
