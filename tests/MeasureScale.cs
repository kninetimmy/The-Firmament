#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

if (args is not [string population, string count] ||
    !int.TryParse(population, out int size) || size is not (30 or 1000 or 5000) ||
    !int.TryParse(count, out int repeats) || repeats < 1)
    throw new ArgumentException("Expected a population (30, 1000 or 5000) and a positive repeat count.");

const int hours = 24;
string? expected = null;
for (int repeat = -1; repeat < repeats; repeat++)
{
    var world = new World(1422, rules: RuleSet.Boats);
    if (size > 30) AddResidents(world, size);
    Check(world.Observe(), size, 0);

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
    Check(state, size, hours);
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
    Console.WriteLine($"{state.Seed} {state.Rules} {size} living, run {repeat + 1}: {hours} ticks in {elapsed:F1} ms, " +
        $"median {median:F3} ms, p95 {p95:F3} ms, {hours / 24d * 1000 / elapsed:F3} days/s, " +
        $"{allocated} B, {state.Patches.Length} patches, {state.Events.Count} events, SHA256 {digest}");
}

static void AddResidents(World world, int size)
{
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    FieldInfo Field(string name) => typeof(World).GetField(name, flags)!;
    var land = (Frontier)Field("frontier").GetValue(world)!;
    var bed = typeof(Frontier).GetMethod("Bed", flags)!.CreateDelegate<Func<Cell, ShelterPlot>>(land);
    var fruit = typeof(Frontier).GetMethod("WildFruit", flags)!
        .CreateDelegate<Func<Cell, int, bool, bool, bool, Patch?>>(land);
    var aspire = typeof(World).GetMethod("GiveAspiration", flags)!.CreateDelegate<Func<Person, Person>>(world);
    var founders = world.Observe();
    if (founders.People.Length != 30) throw new InvalidDataException("Expected 30 founders.");
    var people = founders.People.ToList();
    var shelters = founders.Shelters!.ToList();

    // A single known cell suffices for a drink when home is on the bank.
    foreach (var home in Banks(land).Distinct())
    {
        if (fruit(home, 0, true, true, true) != null) continue;
        int id = people.Count;
        people.Add(aspire(new(id, $"Resident {id}", home, home, id % World.Hungry, 0, 0, [], people[0].Goal, id % 3 * 2)
        {
            BornAt = -(20 + id % 20) * Frontier.HoursPerYear,
            Trail = [home]
        }));
        shelters.Add(bed(home));
        if (people.Count == size) break;
    }
    Field("people").SetValue(world, people.ToArray());
    Field("shelters").SetValue(world, shelters.ToArray());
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
            e.Code is Act.Died or Act.Starved or Act.Born)
            throw new InvalidDataException($"Unexpected {e.Code} for person {e.PersonId} at hour {e.Tick}.");
        previous = e.Tick;
    }
}
