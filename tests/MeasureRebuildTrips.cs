#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using Firmament.Core;

if (args.Length < 4 || !int.TryParse(args[1], out int hours) || hours < 1 ||
    !int.TryParse(args[2], out int limit) || limit < 1)
    throw new ArgumentException("Usage: MeasureRebuildTrips RULES HOURS LIMIT SEED [SEED ...]");
var rules = RuleSets.Parse(args[0]);
if (!rules.HasReclamationExpeditions) throw new ArgumentException("Rebuilding trips begin at frontier-106.");
foreach (string arg in args.Skip(3))
{
    if (!int.TryParse(arg, out int seed) || seed < 0) throw new ArgumentException("Invalid seed.");
    Measure(seed);
}

void Measure(int seed)
{
    var world = new World(seed, rules: rules);
    for (int i = 0; i < hours; i++) world.Advance();
    var state = world.Observe();
    var trips = new Dictionary<int, (int Start, Cell? Site, bool Cut)>();
    int sought = 0, cut = 0, cleared = 0, timedOut = 0, other = 0;
    long hoursOut = 0;
    foreach (var e in state.Events)
    {
        if (e.Code == Act.SoughtRebuildTimber)
        {
            sought++;
            if (!trips.TryAdd(e.PersonId, (e.Tick, e.CampSite, false)))
                throw new InvalidDataException($"Overlapping trips for person {e.PersonId} at hour {e.Tick}.");
            continue;
        }
        if (!trips.TryGetValue(e.PersonId, out var trip)) continue;
        if (e.Code == Act.Fell && !trip.Cut)
        {
            cut++;
            trips[e.PersonId] = trip with { Cut = true };
        }
        bool done = e.Code == Act.ClearedRuin && e.CampSite == trip.Site;
        if (!done && e.Code is not (Act.AbandonedRebuild or Act.Died or Act.Starved)) continue;
        if (done) cleared++;
        else if (e.Code == Act.AbandonedRebuild && e.Tick - trip.Start >= limit) timedOut++;
        else other++;
        hoursOut += e.Tick - trip.Start;
        trips.Remove(e.PersonId);
    }
    var homes = state.People.Where(p => p.Base != null && p.Goal.Code is not (Act.Died or Act.Starved))
        .Select(p => p.Base!.Site).ToHashSet();
    int roofed = state.Camps!.Count(c => homes.Contains(c.Site) && c.Shelter!.Covered);
    int debris = state.Camps!.Count(c => c.Debris != null);
    Console.WriteLine($"{seed}: trips {sought}, cut {cut}, cleared {cleared}, timed out {timedOut}, " +
        $"other {other}, still out {trips.Count}, hours {hoursOut}, occupied roofs {roofed}, debris {debris}");
}
