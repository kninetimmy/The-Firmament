#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

const int hours = 24;
const int coastalFounders = 127;
const string usage = "Usage: MeasureScale smoke | matrix REPEATS | (30|1000|1800|5000) REPEATS [--dense [--pottery]]";
bool smoke = args is ["smoke"];
bool matrix = args is ["matrix", _];
int repeats = 1;
if (!smoke && (args.Length < 2 || !int.TryParse(args[1], out repeats) || repeats < 1))
    throw new ArgumentException(usage);

if (smoke || matrix)
{
    Measure(30);
    int[] sizes = smoke ? [160] : [1000, 5000];
    foreach (int size in sizes)
    {
        Measure(size);
        Measure(size, dense: true);
    }
    if (matrix)
    {
        Measure(10000, dense: true);
        Measure(1800, dense: true, pottery: true);
        Measure(5000, dense: true, pottery: true);
    }

    // The same unmodified coastal village before and during Tavi's first pot.
    Measure(coastalFounders, pottery: true);
    Measure(coastalFounders, pottery: true, from: 78);
}
else
{
    bool pottery = args is [_, _, "--dense", "--pottery"];
    bool dense = pottery || args is [_, _, "--dense"];
    if (args.Length != 2 && !dense ||
        !int.TryParse(args[0], out int size) || size is not (30 or 1000 or 1800 or 5000) || dense && size == 30)
        throw new ArgumentException(usage);
    Measure(size, dense, pottery);
}

void Measure(int size, bool dense = false, bool pottery = false, int from = 0)
{
    bool synthetic = size > (pottery ? coastalFounders : 30);
    string layout = !synthetic ? "natural" : dense ? "synthetic dense" : "synthetic dispersed";
    string? expected = null;
    for (int repeat = -1; repeat < repeats; repeat++)
    {
        var world = pottery ? new World(2326, rules: RuleSet.Pottery) : new World(1422, rules: RuleSet.Boats);
        if (synthetic) AddResidents(world, size, dense);
        for (int hour = 0; hour < from; hour++) world.Advance();
        var startState = world.Observe();
        Check(startState, size, from);
        int adjacent = AdjacentHomes(startState);
        if (dense && adjacent < size)
            throw new InvalidDataException("Expected at least two neighboring homes per resident on average.");

        var steps = new double[hours];
        GC.Collect(2, GCCollectionMode.Forced, blocking: true);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int hour = 0; hour < hours; hour++)
        {
            long timestamp = Stopwatch.GetTimestamp();
            world.Advance();
            steps[hour] = Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;

        // The warm-up also supplies the reference snapshot, including the journal in emission order.
        var state = world.Observe();
        Check(state, size, from + hours);
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));
        if (repeat < 0)
        {
            expected = digest;
            continue;
        }
        if (digest != expected)
            throw new InvalidDataException($"Repeat {repeat + 1} disagrees with warm-up: {digest} vs {expected}.");

        Array.Sort(steps);
        double median = (steps[(hours - 1) / 2] + steps[hours / 2]) / 2;
        double p95 = steps[(int)Math.Ceiling(hours * 0.95) - 1];
        double elapsed = steps.Sum();
        if (smoke || matrix)
        {
            int sealedPots = pottery ? state.Events.Count(e => e.Tick > from && e.Code == Act.SealedPot) : 0;
            if (pottery && !synthetic && sealedPots != (from == 0 ? 0 : 1))
                throw new InvalidDataException($"Unexpected pottery activity after hour {from}: {sealedPots} pots sealed.");
            string work = pottery ? $"pots sealed {sealedPots}, " : "";
            Console.Write($"{layout} H{from + 1}-{from + hours}, {work}");
        }
        Console.WriteLine($"{state.Seed} {state.Rules} {state.People.Length} living, {adjacent} adjacent pairs, run {repeat + 1}: {hours} ticks in {elapsed:F1} ms, " +
            $"median {median:F3} ms, p95 {p95:F3} ms, {hours / 24d * 1000 / elapsed:F3} days/s, " +
            $"{allocated} B, {state.Patches.Length} patches, {state.Events.Count} events, SHA256 {digest}");
    }
}

static int AdjacentHomes(Snapshot state)
{
    var homes = state.People.Select(p => p.Home).ToHashSet();
    return homes.Sum(c => (homes.Contains(new(c.X + 1, c.Y)) ? 1 : 0) +
        (homes.Contains(new(c.X, c.Y + 1)) ? 1 : 0));
}

static void AddResidents(World world, int size, bool dense)
{
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    FieldInfo Field(string name) => typeof(World).GetField(name, flags)!;
    var land = (Frontier)Field("frontier").GetValue(world)!;
    var bed = typeof(Frontier).GetMethod("Bed", flags)!.CreateDelegate<Func<Cell, ShelterPlot>>(land);
    var fruit = typeof(Frontier).GetMethod("WildFruit", flags)!
        .CreateDelegate<Func<Cell, int, bool, bool, bool, Patch?>>(land);
    var aspire = typeof(World).GetMethod("GiveAspiration", flags)!.CreateDelegate<Func<Person, Person>>(world);
    var founders = world.Observe();
    if (founders.People.Length != (founders.CoastalFounders ?? 30) || founders.People.Length >= size)
        throw new InvalidDataException("Unexpected founding population.");
    var people = founders.People.ToList();
    var shelters = founders.Shelters!.ToList();

    foreach (var trail in Plots(land, dense))
    {
        var home = trail[0];
        if (fruit(home, 0, true, true, true) != null) continue;
        int id = people.Count;
        people.Add(aspire(new(id, $"Resident {id}", home, home, id % World.Hungry, 0, 0, [], people[0].Goal, id % 3 * 2)
        {
            BornAt = -(20 + id % 20) * Frontier.HoursPerYear,
            Trail = trail
        }));
        shelters.Add(bed(home));
        if (people.Count == size) break;
    }
    Field("people").SetValue(world, people.ToArray());
    Field("shelters").SetValue(world, shelters.ToArray());
}

// Fill the blocks around each bank in walking order. Every resident knows
// the route from their own plot to water, even several rows inland.
static IEnumerable<Cell[]> Plots(Frontier land, bool dense)
{
    var visited = new HashSet<Cell>();
    var plots = new Queue<Cell[]>();
    foreach (var bank in Banks(land))
    {
        if (!visited.Add(bank)) continue;
        plots.Enqueue([bank]);
        while (plots.TryDequeue(out var path))
        {
            yield return path;
            if (!dense || path.Length == 5) continue;
            foreach (var next in land.Neighbors(path[0]))
                if (!Frontier.InVale(next) && !Frontier.Water(land.Terrain(next)) && visited.Add(next))
                    plots.Enqueue([next, .. path]);
        }
    }
}

static IEnumerable<Cell> Banks(Frontier land)
{
    for (int y = -512; y < 512; y++)
        for (int x = -512; x < 512; x++)
        {
            var water = new Cell(x, y);
            if (!Frontier.Fresh(land.Terrain(water))) continue;
            foreach (var home in land.Neighbors(water))
                if (!Frontier.InVale(home) && !Frontier.Water(land.Terrain(home)) &&
                    land.Neighbors(home).Any(c => !Frontier.Water(land.Terrain(c))))
                    yield return home;
        }
}

static void Check(Snapshot state, int size, int hour)
{
    // The coastal village can welcome children after the first day.
    if (hour > hours) size += state.Events.Count(e => e.Code == Act.Born);
    if (state.Tick != hour || state.People.Length != size || state.Shelters?.Length != size ||
        state.People.Select(p => p.Home).Distinct().Count() != size)
        throw new InvalidDataException($"Expected {size} people with distinct homes and plots at hour {hour}.");
    for (int i = 0; i < size; i++)
    {
        var p = state.People[i];
        if (p.Id != i || p.Home != state.Shelters[i].Site || p.Goal.Code is Act.Died or Act.Starved ||
            p.Hunger is < 0 or > 100 || p.Thirst is < 0 or > 100 || p.Fatigue is < 0 or > 100)
            throw new InvalidDataException($"Invalid or dead person {i} at hour {hour}.");
    }
    foreach (var (i, patch) in state.Patches.Index())
        if (patch.Id != i || patch.Portions < 0 || patch.Portions > patch.Capacity)
            throw new InvalidDataException($"Invalid patch {i} at hour {hour}.");
    int previous = 0;
    foreach (var e in state.Events)
    {
        if (e.Tick < previous || e.Tick > hour || e.PersonId < 0 || e.PersonId >= size ||
            e.Code is Act.Died or Act.Starved || e.Code == Act.Born && e.Tick <= hours)
            throw new InvalidDataException($"Unexpected {e.Code} for person {e.PersonId} at hour {e.Tick}.");
        previous = e.Tick;
    }
}
