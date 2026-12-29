using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Firmament.Core;

internal sealed class WalkBuffers : IDisposable
{
    [ThreadStatic] private static WalkBuffers? spare;

    internal readonly Queue<(Cell Step, Cell Here, int Distance)> Frontier = new();
    internal readonly Dictionary<Cell, Cell> Previous = [];

    internal HashSet<Cell>? Visited;
    internal StreetSearch? Streets;

    // Keep the ordinary FIFO walk for older rules and travellers with no observations.
    // Priority includes discovery order so equal walks retain the cardinal tie order.
    internal sealed class StreetSearch
    {
        private readonly PriorityQueue<(Cell Step, Cell Here, int Distance), (int Cost, int Distance, int OffPath, int Order)> queue = new();
        private readonly Dictionary<Cell, (int Cost, int Distance, int OffPath)> costs = [];
        private readonly Dictionary<Cell, StreetSight> seen = [];
        private ImmutableArray<StreetSight> indexed;
        private (int Cost, int Distance, int OffPath, int Order) current;
        private int order;

        internal int Capacity => costs.Capacity;

        internal void Start(Person p)
        {
            // Only the immutable observations carry over, never the walker's costs or choices.
            if (indexed != p.Streets)
            {
                indexed = default;
                seen.Clear();
                foreach (var sight in p.Streets) seen.Add(sight.Site, sight);
                indexed = p.Streets;
            }
            order = 0;
            costs.Clear();
            costs.Add(p.At, (0, 0, 0));
            queue.Clear();
            queue.Enqueue((p.At, p.At, 0), (0, 0, 0, 0));
        }

        internal bool Take(out (Cell Step, Cell Here, int Distance) path)
        {
            while (queue.TryDequeue(out path, out current))
                if (costs[path.Here] == (current.Cost, path.Distance, current.OffPath)) return true;
            return false;
        }

        internal bool Offer(Person p, Cell step, Cell from, Cell to, int distance)
        {
            ref var best = ref CollectionsMarshal.GetValueRefOrAddDefault(costs, to, out bool known);
            // Even a paved step costs at least one. No tie is possible in this case.
            if (known && best.Cost <= current.Cost) return false;
            var passage = Passage.Between(seen, p, from, to);
            int cost = current.Cost + passage.Cost;
            int offPath = current.OffPath + (passage.Path ? 0 : 1);
            if (known && best.CompareTo((cost, distance, offPath)) <= 0) return false;
            best = (cost, distance, offPath);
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
        if (Previous.Capacity > 4096 || Visited?.Capacity > 4096 || Streets?.Capacity > 4096) return;
        Frontier.Clear();
        Previous.Clear();
        Visited?.Clear();
        spare = this;
    }
}
