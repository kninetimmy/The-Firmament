namespace Firmament.Core;

// A small drainage grid, not one allocation per tile. Longitude is periodic
// in the relief, drainage graph and the finer fields that bend its shores.
internal sealed class PlanetMap
{
    private const int Spacing = 128;
    private const int Columns = Frontier.Circumference / Spacing;
    private const int Rows = 2 * Frontier.Radius / Spacing + 1;
    private const int Sea = 0;
    private readonly Frontier land;
    private readonly Cell headwater;
    private readonly Waterways? channels;
    internal List<Cell> CoastalRivers { get; } = [];
    internal Waterways.Reach? RiverAt(Cell p) => channels?.ReachAt(p);
    private readonly int[] heights = new int[Rows * Columns];
    private readonly bool[] ocean = new bool[Rows * Columns];
    private readonly byte[] lakes = new byte[Rows * Columns];
    private readonly byte[] east = new byte[Rows * Columns];
    private readonly byte[] south = new byte[Rows * Columns];
    private const int LargeTerrainSlots = 262_144;
    private long[] terrainCache = new long[8192];

    // Keep small worlds and map requests at 64 KiB. Grow once, before
    // surveying the larger population and starting the decision workers.
    internal void SizeTerrainCache(int residents)
    {
        if (residents >= 2048 && terrainCache.Length < LargeTerrainSlots)
            terrainCache = new long[LargeTerrainSlots];
    }

    public PlanetMap(Frontier land, bool waterways)
    {
        this.land = land;
        if (waterways) channels = new Waterways(land);
        headwater = new(30 + land.Sample(0, 0, 26) % 7, 3 + land.Sample(0, 0, 27) % 11);
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
                heights[Index(x, y)] = Relief(new(x * Spacing - Frontier.Circumference / 2,
                    y * Spacing - Frontier.Radius));
        FindSeas();
        Drain();
    }

    private static int Index(int x, int y) => y * Columns + (x & (Columns - 1));

    private int Relief(Cell p)
    {
        int continents = (land.Field(p, 8192, 10) - 136) * 2 +
            land.Field(p, 4096, 11) - 128 + land.Field(p, 2048, 12) - 128;
        int hills = (land.Field(p, 1024, 13) - 128) / 2 + (land.Field(p, 256, 14) - 128) / 4;
        int ridge = Math.Max(0, 68 - Math.Abs(land.Field(p, 2048, 15) - 128) * 2);
        int relief = continents + hills + ridge - 18;
        // The starting valley drains into a small inland basin, even on a
        // seed that would otherwise put the founding party out at sea.
        int distance = Math.Abs(p.X) + Math.Abs(p.Y);
        if (distance == 0) return 22;
        relief = Math.Max(relief, 84 + hills / 3 - distance / 14);
        return Math.Min(relief, (Frontier.Radius - Math.Abs(p.Y)) / 3 - 160);
    }

    private static IEnumerable<int> Adjacent(int i)
    {
        int x = i % Columns;
        int y = i / Columns;
        yield return Index(x + 1, y);
        if (y + 1 < Rows) yield return i + Columns;
        yield return Index(x - 1, y);
        if (y > 0) yield return i - Columns;
    }

    // Only water connected to a polar ocean is saline. An inland depression
    // below sea level can still be a freshwater lake.
    private void FindSeas()
    {
        var queue = new Queue<int>();
        void Flood(int i)
        {
            if (ocean[i] || heights[i] > Sea) return;
            ocean[i] = true;
            queue.Enqueue(i);
        }
        for (int x = 0; x < Columns; x++)
        {
            Flood(Index(x, 0));
            Flood(Index(x, Rows - 1));
        }
        while (queue.TryDequeue(out int i))
            foreach (int next in Adjacent(i)) Flood(next);
    }

    private int Downhill(int i)
    {
        int down = i;
        foreach (int next in Adjacent(i))
            if (heights[next] < heights[down]) down = next;
        return down;
    }

    private void Drain()
    {
        // Higher cells deposit runoff first. Only strictly lower neighbours
        // receive flow, so a tributary cannot form a cycle or run uphill.
        var runoff = new int[heights.Length];
        var fed = channels == null ? null : new bool[heights.Length];
        int vale = Index(Columns / 2, Rows / 2);
        var fork = new Cell(-21 + land.Sample(0, 0, 83) % 9, 27 + land.Sample(0, 0, 84) % 9);
        int collected = 0;
        foreach (int i in Enumerable.Range(0, heights.Length).OrderByDescending(i => heights[i]))
        {
            if (heights[i] <= Sea) continue;
            int flow = ++runoff[i];
            int down = Downhill(i);
            if (down == i)
            {
                // The founding lake already has a shore below the ford.
                if (channels != null && i == vale) continue;
                if (flow >= 6 || fed?[i] == true) lakes[i] = (byte)Math.Min(54, 6 + flow / 2);
                continue;
            }
            runoff[down] += flow;
            if (channels != null)
            {
                if (flow < 3 && down != vale) continue;
                Cell mouth;
                // Resolve the founding basin below the grid spacing. The two
                // existing springs meet the north and east slopes. Streams
                // from the west and south share a collector above the lake.
                if (down != vale) mouth = Junction(down);
                else if (i == vale - Columns) mouth = new(Valley.Bank(0), -16);
                else if (i == vale + 1) mouth = new(headwater.X + 1, headwater.Y);
                else
                {
                    mouth = fork;
                    collected += flow;
                }
                var source = Junction(i);
                if (ocean[down]) CoastalRivers.Add(source);
                channels.Connect(source, mouth, flow, !fed![i]);
                fed[down] = true;
                continue;
            }
            if (flow < 10) continue;
            byte width = (byte)Math.Min(9, 2 + flow / 28);
            if (i / Columns == down / Columns)
                east[(i + 1) % Columns == down % Columns ? i : down] = width;
            else south[Math.Min(i, down)] = width;
        }

        if (channels != null && collected > 0)
        {
            var spring = new Cell(-45 + land.Sample(0, 0, 85) % 20, -16 + land.Sample(0, 0, 86) % 18);
            channels.Connect(spring, fork, 1, true);
            channels.Connect(fork, new(15, 34), collected + 1, false);
        }

        Cell Junction(int i)
        {
            int x = i % Columns * Spacing - Frontier.Circumference / 2;
            int y = i / Columns * Spacing - Frontier.Radius;
            // Pin mouths to the sea or lake. Confluences can move within the catchment.
            if (heights[i] <= Sea || Downhill(i) == i)
                return new(x + 15, y + 34);
            return new(Frontier.Longitude(x + 15 + land.Sample(x, y, 80) / 4 - 32),
                y + 34 + land.Sample(x, y, 81) / 4 - 32);
        }
    }

    private int Warp(Cell p, int layer) =>
        (land.Field(p, 512, layer) - 128) / 2 + (land.Field(p, 128, layer + 1) - 128) / 6 +
        (land.Field(p, 32, layer + 2) - 128) / 22;

    // Include the two original channels, which aren't in the drainage index.
    public bool MayCross(Cell p, int step) => channels != null &&
        (p.X is >= 0 and <= 40 && p.Y is >= -20 and <= 40 || channels.At(p, step) != null);

    public char Terrain(Cell p)
    {
        // Terrain is immutable. Pack the coordinates and terrain into one
        // atomic entry so concurrent readers can only cause cache misses.
        long key = ((long)p.X << 32) | ((long)(ushort)p.Y << 16);
        var cache = terrainCache;
        int slot = unchecked(p.X * 73856093 ^ p.Y * 19349663) & (cache.Length - 1);
        long entry = Volatile.Read(ref cache[slot]);
        if (entry != 0 && (entry & ~0xffffL) == key) return (char)entry;

        char terrain = SampleTerrain(p);
        Volatile.Write(ref cache[slot], key | terrain);
        return terrain;
    }

    private char SampleTerrain(Cell p)
    {
        // The vale's existing river runs from a spring into the central lake.
        // Keep the landing points fixed while bending distant grid lines.
        int x = p.X - 15;
        int y = p.Y - 34;
        if (Math.Abs(x) <= 8 && Math.Abs(y) <= 8 && x * x + y * y <= 64) return 'l';
        if (p.Y is >= -16 and < 34)
        {
            int bank = p.Y < 0 ? Valley.Bank(0) : Valley.Bank(Valley.Height - 1);
            if (p.X == bank || p.X == bank + 1) return p.Y == -16 ? 'w' : '~';
            // A second spring drains the eastern slope. Two cells across keeps
            // the channel connected where it bends towards the same lake.
            if (p.Y >= headwater.Y)
            {
                const int rim = Valley.Height - 1;
                int bend = Math.Max(Valley.Width, headwater.X - (rim - headwater.Y));
                int stream = p.Y <= rim ? Math.Max(bend, headwater.X - (p.Y - headwater.Y)) :
                    15 + (bend - 15) * -y / (34 - rim);
                int offset = p.X - stream;
                if (offset is 0 or 1) return p.Y == headwater.Y ? 'w' : '~';
                if (offset is >= -2 and <= 3) return channels?.At(p) ?? 'm';
            }
        }

        int blend = Math.Clamp(Math.Max(Math.Abs(x), Math.Abs(y)) - 48, 0, 256);
        if (channels != null)
        {
            // Hold the coastline and lake centres still at drainage outlets.
            static int Distance(int n) => Math.Abs(((n + Spacing / 2) & (Spacing - 1)) - Spacing / 2);
            blend = Math.Min(blend, Math.Max(Distance(x), Distance(y)) * 2);
        }
        int u = x + Frontier.Circumference / 2 + Warp(p, 16) * blend / 256;
        int v = Math.Clamp(y + Frontier.Radius + Warp(p, 19) * blend / 256, 0, (Rows - 1) * Spacing - 1);
        int gx = (u & (Frontier.Circumference - 1)) / Spacing;
        int gy = v / Spacing;
        int dx = u & (Spacing - 1);
        int dy = v % Spacing;
        int a = Index(gx, gy);
        int b = Index(gx + 1, gy);
        int near = (dx < Spacing / 2 ? a : b) + (dy < Spacing / 2 ? 0 : Columns);
        int Lerp(int left, int right) => heights[left] * (Spacing - dx) + heights[right] * dx;
        int elevation = (Lerp(a, b) * (Spacing - dy) + Lerp(a + Columns, b + Columns) * dy) /
            (Spacing * Spacing);
        if (elevation <= Sea)
        {
            bool salt = ocean[a] || ocean[b] || ocean[a + Columns] || ocean[b + Columns];
            return !salt ? 'l' : elevation < -30 ? 'O' : 'o';
        }
        int rx = Math.Min(dx, Spacing - dx);
        int ry = Math.Min(dy, Spacing - dy);
        if (lakes[near] > 0 && rx * rx + ry * ry <= lakes[near] * lakes[near]) return 'l';
        if (channels != null)
        {
            if (channels.At(p) is { } water) return water;
        }
        else if (dy < east[a] || Spacing - dy < east[a + Columns] ||
            dx < south[a] || Spacing - dx < south[b]) return '~';

        int latitude = Math.Abs(p.Y);
        int heat = 202 - latitude / 110 - elevation / 4 + (land.Field(p, 512, 22) - 128) / 5;
        int rain = land.Field(p, 1024, 23) + (land.Field(p, 128, 24) - 128) / 2 +
            Math.Max(0, 52 - elevation);
        if (heat < 52) return 'i';
        if (elevation > 160) return 'h';
        if (elevation < 7) return 'b';
        if (channels == null && rain > 84 && land.Sample(p.X, p.Y, 25) == 0) return 'w';
        if (heat < 98) return rain < 110 ? 'r' : 'p';
        if (heat > 155 && rain < 124) return rain < 80 ? 'd' : 's';
        return rain >= 133 ? 'f' : 'g';
    }
}
