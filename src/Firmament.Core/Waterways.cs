namespace Firmament.Core;

// Store short reaches of the drainage graph, never a planet-sized bitmap.
// A reach can cross several regions; they all consult the same endpoints.
internal sealed class Waterways
{
    // One bucket covers 64 x 64 tiles. The signed shift rounds west and north down.
    private const int Shift = 6;
    private readonly Frontier land;
    private readonly Dictionary<Cell, List<Reach>> reaches = [];

    public Waterways(Frontier land)
    {
        this.land = land;
    }

    public void Connect(Cell from, Cell to, int flow, bool spring)
    {
        int radius = flow switch
        {
            < 6 when spring => 0,
            < 12 => 1,
            < 24 => 2,
            < 48 => 3,
            _ => 4
        };
        Bend(from, to with { X = from.X + Frontier.Longitude(to.X - from.X) }, radius, spring);
    }

    // Displace the midpoint across the slope, then fill in finer bends.
    private void Bend(Cell from, Cell to, int radius, bool spring)
    {
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) > 20)
        {
            int x = from.X + dx / 2;
            int y = from.Y + dy / 2;
            int turn = land.Sample(Frontier.Longitude(x), y, 82) - 128;
            var middle = new Cell(x - dy * turn / 512, y + dx * turn / 512);
            Bend(from, middle, radius, spring);
            Bend(middle, to, radius, false);
            return;
        }

        var reach = new Reach(from, to, radius, spring);
        int right = (Math.Max(from.X, to.X) + radius) >> Shift;
        int bottom = (Math.Max(from.Y, to.Y) + radius) >> Shift;
        for (int y = (Math.Min(from.Y, to.Y) - radius) >> Shift; y <= bottom; y++)
            for (int x = (Math.Min(from.X, to.X) - radius) >> Shift; x <= right; x++)
            {
                var key = new Cell(Frontier.Longitude(x << Shift) >> Shift, y);
                if (!reaches.TryGetValue(key, out var list)) reaches.Add(key, list = []);
                list.Add(reach);
            }
    }

    public char? At(Cell p, int step = 1)
    {
        if (ReachAt(p, step) is not { } reach) return null;
        return reach.Spring && p == reach.From ? 'w' : '~';
    }

    internal Reach? ReachAt(Cell p, int step = 1)
    {
        if (!reaches.TryGetValue(new(p.X >> Shift, p.Y >> Shift), out var local)) return null;
        foreach (var reach in local)
            if (reach.Contains(p, step)) return reach;
        return null;
    }

    internal readonly record struct Reach(Cell From, Cell To, int Radius, bool Spring)
    {
        // Project onto the directed bend. From and To are already unwrapped.
        public int Along(Cell p) =>
            Frontier.Longitude(p.X - From.X) * (To.X - From.X) + (p.Y - From.Y) * (To.Y - From.Y);

        // Cover every tile touched by the line, including both sides of an
        // exact corner. Even a single-cell stream stays edge-connected.
        public bool Contains(Cell p, int step)
        {
            // Double the coordinates: even-sized survey squares are centred
            // half a tile northwest of their sample.
            int offset = step == 1 ? 0 : 1;
            int x = 2 * Frontier.Longitude(p.X - From.X) - offset;
            int y = 2 * (p.Y - From.Y) - offset;
            int dx = To.X - From.X;
            int dy = To.Y - From.Y;
            int extent = 2 * Radius + step;
            if (x < Math.Min(0, 2 * dx) - extent || x > Math.Max(0, 2 * dx) + extent ||
                y < Math.Min(0, 2 * dy) - extent || y > Math.Max(0, 2 * dy) + extent) return false;
            return Math.Abs(x * dy - y * dx) <= extent * (Math.Abs(dx) + Math.Abs(dy));
        }
    }
}
