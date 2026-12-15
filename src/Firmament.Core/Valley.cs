namespace Firmament.Core;

public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
}

public record Patch(int Id, string Name, Cell Site, int Portions);
public record Sighting(int PatchId, int Portions, int Tick);
public record Goal(string Action, string Reason, int Since, int? PatchId = null);
public record Person(int Id, string Name, Cell Home, Cell At, int Hunger, Sighting[] Memory, Goal Goal);
public record Incident(int Tick, int PersonId, string Kind, string Detail, int? PatchId = null);
public record Snapshot(string Rules, int Seed, int Tick, string[] Terrain, Patch[] Patches,
    Person[] People, Incident[] Events);

// A disposable fixture. Seed variation is arithmetic, with no mutable random streams.
internal static class Valley
{
    public static string[] Landscape(int seed)
    {
        var rows = new string[18];
        int ford = 9 + seed % 3;
        for (int y = 0; y < rows.Length; y++)
        {
            var row = new string('.', 28).ToCharArray();
            int bank = y switch { < 3 => 11, < 5 => 12, < 12 => 13, < 14 => 14, _ => 15 };
            row[bank] = row[bank + 1] = y == ford ? '=' : '~';
            rows[y] = new string(row);
        }
        return rows;
    }

    public static Patch[] Food(int seed) =>
    [
        new(0, "Redcurrant bank", new(9, 6), 1),
        new(1, "Pear grove", new(18, 7), 40 + seed % 7)
    ];

    public static Person[] Founders(Patch[] patches)
    {
        // Prior experience of this strip of land, not a live feed of patch inventories.
        Person Founder(int id, string name, Cell home, int hunger)
        {
            var known = patches.Where(p => Familiar(home, p.Site))
                .Select(p => new Sighting(p.Id, p.Portions, 0)).ToArray();
            return new(id, name, home, home, hunger, known,
                new("At cover", "Resting where the trees give shelter.", 0));
        }

        return [
            Founder(0, "Ana", new(5, 11), 39),
            Founder(1, "Bram", new(5, 6), 39),
            Founder(2, "Cora", new(9, 2), 39),
            Founder(3, "Ivo", new(22, 10), 35)
        ];
    }

    // West-bank foragers know the crossing. Ivo has only explored the east bank.
    private static bool Familiar(Cell home, Cell cell) =>
        cell.Y is >= 2 and <= 14 && (home.X < 13 ? cell.X is >= 4 and <= 19 : cell.X is >= 16 and <= 24);

    // Shortest walk over familiar, static ground. Stop beside a bush or at home.
    public static (Cell Step, int Distance)? Route(string[] terrain, Person person, Cell target, int reach)
    {
        var frontier = new Queue<(Cell Step, Cell Here, int Distance)>();
        var visited = new HashSet<Cell> { person.At };
        frontier.Enqueue((person.At, person.At, 0));
        while (frontier.TryDequeue(out var path))
        {
            var (step, here, distance) = path;
            if (here.Distance(target) <= reach)
                return (step, distance);

            var (x, y) = here;
            Cell[] neighbors = [new(x + 1, y), new(x, y + 1), new(x - 1, y), new(x, y - 1)];
            foreach (var next in neighbors)
            {
                if (Familiar(person.Home, next) && terrain[next.Y][next.X] != '~' && visited.Add(next))
                    frontier.Enqueue((distance == 0 ? next : step, next, distance + 1));
            }
        }
        return null;
    }
}
