namespace Firmament.Core;

// The observer's input and its outcome, separate from anybody's memories.
public record NewAge(int ExtinctAt, int RequestedAt, int FoundedAt, Cell Bank, int FirstId);

public sealed partial class World
{
    private const int Interval = 1000 * Frontier.HoursPerYear;
    private readonly List<NewAge> newAges = [];
    private static readonly string[] NewNames = [
        "Aster", "Birch", "Clem", "Dove", "Elva", "Flint", "Greta", "Hollis", "Ines", "Joss",
        "Kestrel", "Laurel", "Milo", "Nia", "Otis", "Perrin", "Reed", "Sorrel", "Thora", "Uri",
        "Vera", "Willow", "Yves", "Zara", "Ash", "Bryn", "Cass", "Dale", "Eli", "Fern"
    ];

    // A stale click must not found another group, even if the next age has also ended.
    public string? BeginNewAge(int expectedAge)
    {
        if (!rules.HasAges || expectedAge != newAges.Count + 1 || people.Any(p => !p.Dead))
            return "This age has living inhabitants or a new age has already begun.";
        if (tick >= int.MaxValue - Interval) return "The clock cannot hold another 1,000 years.";
        var site = FindSettlement();
        if (site == null) return "No distant bank with enough food and cover was found. The world can keep aging.";

        var age = new NewAge(people.Max(p => p.Goal.Since), tick, tick + Interval, site.Bank, people.Length);
        AdvanceEmptyTo(age.FoundedAt);
        newAges.Add(age);
        var arrivals = new Person[NewNames.Length];
        for (int i = 0; i < arrivals.Length; i++)
        {
            // Spread the party across the walkable plots, nearest to farthest.
            var home = site.Homes[i * site.Homes.Count / arrivals.Length];
            string name = newAges.Count == 1 ? NewNames[i] : $"{NewNames[i]} {newAges.Count}";
            string detail = $"Made a home at ({home.X}, {home.Y}) near fresh water.";
            var p = new Person(age.FirstId + i, name, home, home, frontier!.Sample(home.X, home.Y, 36) % Hungry,
                0, 0, [], new(Act.Settled, detail, tick), i % 3 * 2)
            {
                BornAt = tick - (20 + frontier.Sample(home.X, home.Y, 37) % 20) * Frontier.HoursPerYear,
                Trail = site.PathToWater(home)
            };
            arrivals[i] = rules.HasAspirations ? GiveAspiration(p) : p;
            Record(p, Act.Settled, detail, null);
        }
        people = [.. people, .. arrivals];
        shelters = [.. shelters!, .. arrivals.Select(p => frontier!.Bed(p.Home))];
        return null;
    }

    private void AdvanceEmptyTo(int hour)
    {
        // Within one year every unattended roof has weathered, fires and stores
        // have expired, and even the slowest regrowing patch has filled.
        // Distant herds and disasters can still change after the final death.
        int end = rules.HasHusbandry ? hour : tick + Math.Min(hour - tick, Frontier.HoursPerYear);
        while (tick < end) Advance();
        tick = hour;
    }

    private sealed record Settlement(Cell Bank, List<Cell> Homes, Dictionary<Cell, Cell> TowardWater)
    {
        public Cell[] PathToWater(Cell home)
        {
            List<Cell> path = [home];
            while (home != Bank)
            {
                home = TowardWater[home];
                path.Add(home);
            }
            return [.. path];
        }
    }

    // Survey a bounded, seed-jittered grid. Only untouched regions qualify:
    // their fruit is still at its generated stock even with regrowth disabled.
    private Settlement? FindSettlement()
    {
        var land = frontier!;
        Settlement? best = null;
        (int Fruit, int Distance) score = default;
        const int spacing = 512;
        const int rows = Frontier.Radius / spacing;
        const int columns = Frontier.Circumference / (2 * spacing);
        for (int y = -rows; y < rows; y++)
            for (int x = -columns; x < columns; x++)
            {
                var water = new Cell(x * spacing + 2 * land.Sample(x, y, 38), y * spacing + 2 * land.Sample(x, y, 39));
                if (!Frontier.Fresh(land.Terrain(water))) continue;
                foreach (var bank in land.Neighbors(water))
                {
                    if (Frontier.Water(land.Terrain(bank))) continue;
                    int distance = people.Min(p => p.Home.Distance(bank, true));
                    foreach (var camp in camps) distance = Math.Min(distance, camp.Site.Distance(bank, true));
                    if (distance < 1024 || patches.Any(p => p.Site.Distance(bank, true) <= 8)) continue;
                    var site = new Settlement(bank, [], new() { [bank] = bank });
                    int fruit = 0;
                    var queue = new Queue<(Cell At, int Steps)>();
                    queue.Enqueue((bank, 0));
                    while (queue.TryDequeue(out var walk))
                    {
                        var (at, steps) = walk;
                        if (land.WildFruit(at, 0, false, true) != null) fruit++;
                        else if (land.Terrain(at) is 'f' or 'p') site.Homes.Add(at);
                        if (steps == 8) continue;
                        foreach (var next in land.Neighbors(at))
                            if (site.TowardWater.TryAdd(next, at) && !Frontier.Water(land.Terrain(next)))
                                queue.Enqueue((next, steps + 1));
                    }
                    if (fruit < 6 || site.Homes.Count < NewNames.Length || (fruit, distance).CompareTo(score) <= 0)
                        continue;
                    best = site;
                    score = (fruit, distance);
                }
            }
        return best;
    }
}
