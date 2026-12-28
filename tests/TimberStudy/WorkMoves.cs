namespace Firmament.Core;

public sealed partial class World
{
    private sealed class WorkMoves(Cell start)
    {
        private readonly Dictionary<int, (int Since, Cell Site)> employed = [];
        private readonly HashSet<(int Id, int Since)> repeat = [];
        private readonly List<int> distances = [];
        private readonly Queue<(int Id, int Since)> anniversaries = [];
        private int outward, pottery, heldYear;

        public void Observe(World world, Incident e, Cell site)
        {
            var p = world.people[e.PersonId];
            if (e.Code == Act.MovedForWork)
            {
                var old = world.events.FirstOrDefault(a => a.PersonId == p.Id && a.Code == Act.Leave)?.CampSite
                    ?? world.Residence(p);
                distances.Add(old.Distance(site, world.Wraps));
                if (site.Distance(start, world.Wraps) > old.Distance(start, world.Wraps)) outward++;
                if (world.RequiredCamp(site).Pot?.ShapedAt == world.tick) pottery++;
                anniversaries.Enqueue((p.Id, world.tick));
                if (p.Wage == null || p.Base?.Site != site || p.Base.Since != world.tick)
                    throw new InvalidDataException($"Unpaid move at H{world.tick}.");
                employed[p.Id] = (world.tick, site);
            }
            if (e.Code is Act.PreservedStock or Act.ShapedPot && p.Wage != null &&
                employed.TryGetValue(p.Id, out var move) && move.Since < world.tick &&
                move.Site == site && p.Base?.Since == move.Since)
                repeat.Add((p.Id, move.Since));
        }

        public void Anniversary(World world)
        {
            while (anniversaries.TryPeek(out var move) && move.Since + Year == world.tick)
            {
                anniversaries.Dequeue();
                var p = world.people[move.Id];
                if (!p.Dead && p.Base?.Since == move.Since) heldYear++;
            }
        }

        public object Summary(World world, Person[] living)
        {
            var distancesFromStart = living.Select(p =>
            {
                if (Dependent(p, world.tick) && world.people[CarerId(p)] is { Dead: false } carer) p = carer;
                return (p.Base?.Site ?? world.Residence(p)).Distance(start, world.Wraps);
            }).Order().ToArray();
            return new
            {
                moves = distances.Count,
                workers = employed.Count,
                pottery,
                outward,
                beyond24 = distances.Count(d => d > 24),
                farthestMove = distances.DefaultIfEmpty().Max(),
                paidAgain = repeat.Count,
                observedYear = distances.Count - anniversaries.Count,
                heldYear,
                homeP90 = living.Length == 0 ? 0 : distancesFromStart[(living.Length * 9 - 1) / 10],
                past100 = distancesFromStart.Count(d => d > 100)
            };
        }
    }
}
