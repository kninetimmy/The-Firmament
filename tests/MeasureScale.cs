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
const string usage = "Usage: MeasureScale smoke | matrix REPEATS | copper REPEATS | blade REPEATS | " +
    "synthetic REPEATS POPULATION [--rules RULES] [--dense] [--deceased COUNT] | work REPEATS RULES SEED FROM ACT COUNT [FOUNDERS] | " +
    "(30|1000|1800|5000) REPEATS [--dense [--pottery]]";
bool smoke = args is ["smoke"];
bool matrix = args is ["matrix", _];
int repeats = 1;
if (!smoke && (args.Length < 2 || !int.TryParse(args[1], out repeats) || repeats < 1))
    throw new ArgumentException(usage);

if (args is ["work", _, var label, var seedText, var hourText, var action, var countText, ..])
{
    var level = RuleSets.Parse(label);
    if (!level.HasCoastalFounders || !int.TryParse(seedText, out int seed) || seed < 0 ||
        !int.TryParse(hourText, out int from) || from < 0 || from > int.MaxValue - hours ||
        !Enum.TryParse<Act>(action, out var act) || Enum.GetName(act) != action ||
        !int.TryParse(countText, out int count) || count < 0 || args.Length > 8)
        throw new ArgumentException(usage);
    int founders = new World(seed, rules: level).Observe().People.Length;
    int size = founders;
    if (args.Length == 8 && (!int.TryParse(args[7], out size) || size <= founders))
        throw new ArgumentException("The synthetic population must exceed the founding population.");
    Measure(size, from: from, trial: new(level, seed, founders, (act, count)));
}
else if (args is ["synthetic", _, var population, ..])
{
    if (!int.TryParse(population, out int size) || size <= coastalFounders)
        throw new ArgumentException($"Expected a population above {coastalFounders}. {usage}");
    var options = args.AsSpan(3);
    var level = RuleSet.GrowerFirst;
    if (options is ["--rules", var rules, ..])
    {
        level = RuleSets.Parse(rules);
        if (!level.HasCoastalFounders) throw new ArgumentException("Synthetic populations need coastal founders.");
        options = options[2..];
    }
    bool dense = options is ["--dense", ..];
    if (dense) options = options[1..];
    int deceased = 0;
    if (!options.IsEmpty && (options is not ["--deceased", var count] ||
        !int.TryParse(count, out deceased) || deceased < 0 || deceased > int.MaxValue - size))
        throw new ArgumentException($"Expected a nonnegative count of former residents that fits alongside the living. {usage}");
    Measure(size, dense, trial: new(level, 2326, coastalFounders), deceased: deceased);
}
else if (args is ["blade", _])
{
    Measure(coastalFounders, from: 1443, blade: false);
    Measure(coastalFounders, from: 1443, blade: true);
}
else if (args is ["copper", _])
{
    for (int pits = 0; pits <= 2; pits++)
        Measure(coastalFounders, from: 1342, pits: pits);
}
else if (smoke || matrix)
{
    Measure(30);
    int size = smoke ? 160 : 1000;
    foreach (bool dense in new[] { false, true })
    {
        double baseline = Measure(size, dense);
        double doubled = Measure(size * 2, dense);
        Console.WriteLine($"Doubling {size} to {size * 2} {(dense ? "dense" : "dispersed")} residents: " +
            $"{doubled / baseline:F2}x median time for 24 simulated hours.");
    }
    if (matrix)
    {
        Measure(5000);
        Measure(5000, dense: true);
        Measure(10000, dense: true);
        Measure(1800, dense: true, pottery: true);
        Measure(5000, dense: true, pottery: true);
        // This day extends past the original bank search and has three births at H23.
        Measure(25_000, trial: new(RuleSet.GrowerFirst, 2326, coastalFounders, (Act.Born, 3)));
    }

    // With no births, both versions of the day use the same IDs.
    var sample = new Workload(RuleSet.GrowerFirst, 2326, coastalFounders, (Act.Born, 0));
    Measure(1000, trial: sample, deceased: 10_000);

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

double Measure(int size, bool dense = false, bool pottery = false, int from = 0, int? pits = null, bool? blade = null,
    Workload? trial = null, int deceased = 0)
{
    bool synthetic = size > (trial?.Founders ?? (pottery || pits != null || blade != null ? coastalFounders : 30));
    string layout = pits != null ? $"synthetic {pits} pits" :
        !synthetic ? "natural" : dense ? "synthetic dense" : "synthetic dispersed";
    string? expected = null;
    var totals = new double[repeats];
    for (int repeat = -1; repeat < repeats; repeat++)
    {
        var world = trial != null ? new World(trial.Seed, rules: trial.Level) :
            blade != null ? new World(2326, rules: RuleSet.DurableTools) :
            pits != null ? new World(2326, rules: RuleSet.Copper) :
            pottery ? new World(2326, rules: RuleSet.Pottery) : new World(1422, rules: RuleSet.Boats);
        if (synthetic) AddResidents(world, size, dense, deceased);
        for (int hour = 0; hour < from; hour++) world.Advance();
        if (pits != null) StagePits(world, pits.Value);
        if (blade == false)
        {
            // Same newly sown field. Remove only the loose beads from the bench.
            var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
            int bench = camps.FindIndex(c => c.Site == new Cell(15086, -7618));
            if (bench < 0 || camps[bench].Beads != 2) throw new InvalidDataException("Expected two beads.");
            camps[bench] = camps[bench] with { Beads = 0 };
        }
        var startState = world.Observe();
        Check(startState, size, from, trial != null, deceased);
        int adjacent = AdjacentHomes(startState.People.Take(startState.People.Length - deceased));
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
        Check(state, size, from + hours, trial != null, deceased);
        if (trial?.Expected is { } check)
        {
            int actual = state.Events.Skip(startState.Events.Count).Count(e => e.Code == check.Action);
            if (actual != check.Count)
                throw new InvalidDataException($"Expected {check.Count} {check.Action} after H{from}, observed {actual}.");
        }
        string digest = Digest(state);
        if (repeat < 0)
        {
            if (deceased > 0 && (smoke || matrix)) CheckControlDay(startState, state, size, dense);
            if (trial is { Expected: null })
            {
                Console.WriteLine($"Starting state without former residents: {Digest(WithoutFormer(startState, size))}");
                if (deceased > 0 && state.People.Length == size + deceased)
                    Console.WriteLine($"Final state without former residents: {Digest(WithoutFormer(state, size))}");
            }
            expected = digest;
            continue;
        }
        if (digest != expected)
            throw new InvalidDataException($"Repeat {repeat + 1} disagrees with warm-up: {digest} vs {expected}.");

        Array.Sort(steps);
        double median = (steps[(hours - 1) / 2] + steps[hours / 2]) / 2;
        double p95 = steps[(int)Math.Ceiling(hours * 0.95) - 1];
        double elapsed = steps.Sum();
        totals[repeat] = elapsed;
        if (trial != null)
        {
            int plots = state.People.Select(p => p.Home).Distinct().Count();
            string activity = trial.Expected is { } work ? $"{work.Count} {work.Action}" :
                $"{state.People.Length - size - deceased} births";
            string history = deceased == 0 ? "" : $"{deceased} already deceased, ";
            Console.Write($"{layout} {size} founders, {history}H{from + 1}-{from + hours}, {activity}, " +
                $"{plots} home sites, {state.People.Length - plots} reused, ");
        }
        else if (blade != null)
        {
            var bench = state.Camps!.Single(c => c.Site == new Cell(15086, -7618));
            if (bench.Field?.Portions != (blade.Value ? 3 : 2) || (bench.Blade?.Uses ?? 0) != (blade.Value ? 1 : 0))
                throw new InvalidDataException("Unexpected work on the matched field.");
            Console.Write($"{(blade.Value ? "natural blade" : "synthetic hand tending")} H{from + 1}-{from + hours}, " +
                $"{bench.Field.Portions} ripe portions, ");
        }
        else if (pits != null)
        {
            var work = state.Events.Skip(startState.Events.Count).ToArray();
            int deliveries = work.Count(e => e.Code == Act.DeliveredRock);
            var smelts = work.Where(e => e.Smelt != null).ToArray();
            if (deliveries != pits || smelts.Length != pits || smelts.Select(e => e.CampSite).Distinct().Count() != pits)
                throw new InvalidDataException("Unexpected copper activity in the matched day.");
            Console.Write($"{layout} H{from + 1}-{from + hours}, {startState.Camps!.Length} camps, " +
                $"{deliveries} deliveries, {smelts.Length} smelts, ");
        }
        else if (smoke || matrix)
        {
            int sealedPots = pottery ? state.Events.Count(e => e.Tick > from && e.Code == Act.SealedPot) : 0;
            if (pottery && !synthetic && sealedPots != (from == 0 ? 0 : 1))
                throw new InvalidDataException($"Unexpected pottery activity after hour {from}: {sealedPots} pots sealed.");
            string work = pottery ? $"pots sealed {sealedPots}, " : "";
            Console.Write($"{layout} H{from + 1}-{from + hours}, {work}");
        }
        int living = state.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
        Console.WriteLine($"{state.Seed} {state.Rules} {living} living, {adjacent} adjacent pairs, run {repeat + 1}: {hours} ticks in {elapsed:F1} ms, " +
            $"median {median:F3} ms, p95 {p95:F3} ms, max {steps[^1]:F3} ms, {hours / 24d * 1000 / elapsed:F3} days/s, " +
            $"{allocated} B, {state.Patches.Length} patches, {state.Events.Count} events, SHA256 {digest}");
    }
    Array.Sort(totals);
    return (totals[(repeats - 1) / 2] + totals[repeats / 2]) / 2;
}

// Disposable workload only. Both workshops have two poles. Give the first
// roof the same maintenance date as the second in all three cases; otherwise
// its repair would take the fuel. Vary only the loads ready for delivery.
static void StagePits(World world, int pits)
{
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    var people = (Person[])typeof(World).GetField("people", flags)!.GetValue(world)!;
    var camps = (List<Camp>)typeof(World).GetField("camps", flags)!.GetValue(world)!;
    var quin = people[76];
    var mara = people[42];
    var first = camps.Single(c => c.Site == quin.At);
    var second = camps.Single(c => c.Site == mara.At);
    if (first.Workshop == null || second.Workshop == null || first.Site == second.Site ||
        first.Woodpile?.Length != 2 || second.Woodpile?.Length != 2 || mara.Rock == null || quin.Rock != null)
        throw new InvalidDataException("Expected two supplied workshops and one returning carrier.");
    var roof = first.Shelter!.Parts;
    roof[^1] = roof[^1] with { Tick = second.Shelter!.Parts[^1].Tick };
    if (pits == 0) people[mara.Id] = mara with { Rock = null };
    if (pits == 2)
        people[quin.Id] = quin with { Rock = first.LastSmelt!.Load with { DugAt = 1341, DeliveredAt = null } };
}

static string Digest(Snapshot state) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));

// Only compare before the first birth. Newborn IDs follow all retained people.
static Snapshot WithoutFormer(Snapshot state, int living) =>
    state with { People = state.People[..living], Shelters = state.Shelters![..living] };

static void CheckControlDay(Snapshot start, Snapshot end, int living, bool dense)
{
    var control = new World(start.Seed, rules: start.Level);
    AddResidents(control, living, dense, 0);
    if (Digest(control.Observe()) != Digest(WithoutFormer(start, living)))
        throw new InvalidDataException("Adding former residents changed the starting world for the living.");
    for (int i = 0; i < hours; i++) control.Advance();
    if (Digest(control.Observe()) != Digest(WithoutFormer(end, living)))
        throw new InvalidDataException("Adding former residents changed the control day or its ordered incidents.");
}

static int AdjacentHomes(IEnumerable<Person> residents)
{
    var homes = residents.Select(p => p.Home).ToHashSet();
    return homes.Sum(c => (homes.Contains(new(c.X + 1, c.Y)) ? 1 : 0) +
        (homes.Contains(new(c.X, c.Y + 1)) ? 1 : 0));
}

static void AddResidents(World world, int size, bool dense, int deceased)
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
    var occupied = people.Select(p => p.Home).Concat(founders.Patches.Select(p => p.Site)).ToHashSet();

    foreach (var trail in Plots(land, dense))
    {
        var home = trail[0];
        if (occupied.Contains(home) || fruit(home, 0, true, true, true) != null) continue;
        int id = people.Count;
        // Append past residents after the living. Their bare plots have no beams
        // to inherit and their deaths predate the measured journal.
        if (id >= size)
        {
            people.Add(new(id, $"Former resident {id}", home, home, 0, 0, 0, [],
                new(Act.Died, "Died before the study.", -1), 0)
            {
                BornAt = -80 * Frontier.HoursPerYear,
                // Keep an ambition without emitting a new ChoseAim incident.
                Pursuit = new(people[id % founders.People.Length].Pursuit!.Aim, -Frontier.HoursPerYear)
            });
        }
        else
        {
            people.Add(aspire(new(id, $"Resident {id}", home, home, id % World.Hungry, 0, 0, [], people[0].Goal, id % 3 * 2)
            {
                BornAt = -(20 + id % 20) * Frontier.HoursPerYear,
                Trail = trail
            }));
        }
        shelters.Add(bed(home));
        if (people.Count == size + deceased) break;
    }
    if (people.Count != size + deceased)
        throw new InvalidDataException($"Only found plots for {people.Count} of {size + deceased} residents on seed {founders.Seed}.");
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
    // Visit the original square first so larger studies keep the same first residents.
    for (int inner = 0, radius = 512; radius <= Frontier.Radius; inner = radius, radius *= 2)
    {
        for (int y = -radius; y < radius; y++)
            for (int x = -radius; x < radius; x++)
            {
                if (y >= -inner && y < inner && x >= -inner && x < inner) continue;
                var water = new Cell(x, y);
                if (!Frontier.Fresh(land.Terrain(water))) continue;
                foreach (var home in land.Neighbors(water))
                    if (!Frontier.InVale(home) && !Frontier.Water(land.Terrain(home)) &&
                        land.Neighbors(home).Any(c => !Frontier.Water(land.Terrain(c))))
                        yield return home;
            }
    }
}

static void Check(Snapshot state, int living, int hour, bool custom, int deceased)
{
    int size = living + deceased;
    bool Former(int id) => id >= living && id < living + deceased;
    // Fixed trials pin the exact deaths before the timed day. For an arbitrary
    // seed, reconcile the people with the journal, including deaths during the timed day.
    int[] departed = custom ? state.Events.Where(e => e.Code is Act.Died or Act.Starved)
        .Select(e => e.PersonId).ToArray() : state.Level switch
        {
            RuleSet.Copper => [2, 32, 35, 37, 39, 44, 51, 56, 142, 150],
            RuleSet.DurableTools => [2, 29, 32, 35, 37, 39, 44, 51, 56, 142, 150],
            _ => []
        };
    int start = custom ? hour : state.Level == RuleSet.DurableTools ? 1443 : 1342;
    if (!custom && state.Level == RuleSet.Copper && (state.People.Length != 223 || state.Camps?.Length != 136))
        throw new InvalidDataException("The matched copper population or camp count changed.");
    // The original fixed trials have no births on day one. Larger populations can.
    foreach (var birth in state.Events.Where(e => e.Code == Act.Born))
    {
        if (birth.Tick <= (custom ? 0 : hours) || birth.PersonId != size || size >= state.People.Length ||
            state.People[size].BornAt != birth.Tick || state.People[size].ParentId is not int parent ||
            parent < 0 || parent >= size || Former(parent))
            throw new InvalidDataException($"Invalid birth for person {birth.PersonId} at hour {birth.Tick}.");
        size++;
    }
    if (state.Tick != hour || state.People.Length != size || state.Shelters?.Length != size)
        throw new InvalidDataException($"Expected {size} people and plots at hour {hour}.");
    var owners = new Dictionary<Cell, Person>();
    for (int i = 0; i < size; i++)
    {
        var p = state.People[i];
        if (owners.TryGetValue(p.Home, out var former) &&
            (!custom || !state.Level.HasVacantPlots || p.BornAt is not > 0 ||
                former.Goal.Code is not (Act.Died or Act.Starved) || former.Goal.Since > p.BornAt))
            throw new InvalidDataException($"Overlapping home plots for {former.Id} and {p.Id} at hour {hour}.");
        owners[p.Home] = p;
        if (Former(i) && (p.Goal.Code != Act.Died || p.Goal.Since >= 0))
            throw new InvalidDataException($"Expected a former resident at ID {i}.");
        if (p.Id != i || p.Home != state.Shelters[i].Site ||
            (p.Goal.Code is Act.Died or Act.Starved) != (Former(i) || departed.Contains(i)) ||
            p.Hunger is < 0 or > 100 || p.Thirst is < 0 or > 100 || p.Fatigue is < 0 or > 100)
            throw new InvalidDataException($"Invalid or dead person {i} at hour {hour}.");
    }
    foreach (var (i, patch) in state.Patches.Index())
        if (patch.Id != i || patch.Portions < 0 || patch.Portions > patch.Capacity)
            throw new InvalidDataException($"Invalid patch {i} at hour {hour}.");
    int previous = 0;
    foreach (var e in state.Events)
    {
        if (e.Tick < previous || e.Tick > hour || e.PersonId < 0 || e.PersonId >= size || Former(e.PersonId) ||
            e.Code is Act.Died or Act.Starved && (e.Tick > start || !departed.Contains(e.PersonId)))
            throw new InvalidDataException($"Unexpected {e.Code} for person {e.PersonId} at hour {e.Tick}.");
        previous = e.Tick;
    }
}

record Workload(RuleSet Level, int Seed, int Founders, (Act Action, int Count)? Expected = null);
