namespace Firmament.Core;

internal sealed class WalkBuffers : IDisposable
{
    [ThreadStatic] private static WalkBuffers? spare;

    internal readonly Queue<(Cell Step, Cell Here, int Distance)> Frontier = new();
    internal readonly Dictionary<Cell, Cell> Previous = [];

    internal StreetSearch? Streets;

    // Keep the ordinary FIFO walk for older rules and travellers with no observations.
    // Priority includes discovery order so equal walks retain the cardinal tie order.
    internal sealed class StreetSearch
    {
        private readonly PriorityQueue<(Cell Step, Cell Here, int Distance), (int Cost, int Distance, int OffPath, int Order)> queue = new();
        private readonly Dictionary<Cell, (int Cost, int Distance, int OffPath)> costs = [];
        private readonly Dictionary<Cell, StreetSight> seen = [];
        private int order;

        internal void Start(Person p)
        {
            seen.Clear();
            foreach (var sight in p.Streets) seen.Add(sight.Site, sight);
            order = 0;
            costs.Clear();
            costs.Add(p.At, (0, 0, 0));
            queue.Clear();
            queue.Enqueue((p.At, p.At, 0), (0, 0, 0, 0));
        }

        internal bool Take(out (Cell Step, Cell Here, int Distance) path)
        {
            while (queue.TryDequeue(out path, out var priority))
                if (costs[path.Here] == (priority.Cost, path.Distance, priority.OffPath)) return true;
            return false;
        }

        internal bool Offer(Person p, Cell step, Cell from, Cell to, int distance)
        {
            // When time and effort tie, favor the ground others have worn smooth.
            var prior = costs[from];
            var passage = Passage.Between(seen, p, from, to);
            int cost = prior.Cost + passage.Cost;
            int offPath = prior.OffPath + (passage.Path ? 0 : 1);
            if (costs.TryGetValue(to, out var old) && old.CompareTo((cost, distance, offPath)) <= 0) return false;
            costs[to] = (cost, distance, offPath);
            queue.Enqueue((step, to, distance), (cost, distance, offPath, ++order));
            return true;
        }
    }

    private WalkBuffers() { }

    internal static WalkBuffers Rent()
    {
        var buffers = spare ?? new WalkBuffers();
        spare = null;
        return buffers;
    }

    public void Dispose()
    {
        // One queue entry per discovered cell at most. Discard unusually large searches.
        if (Previous.Capacity > 4096) return;
        Frontier.Clear();
        Previous.Clear();
        spare = this;
    }
}
