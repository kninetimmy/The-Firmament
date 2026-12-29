#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

if (args.Length != 1 || Environment.ProcessorCount != 1)
    throw new ArgumentException("Set DOTNET_PROCESSOR_COUNT=1 and pass frontier-107 or frontier-108.");
var rules = RuleSets.Parse(args[0]);
if (rules is not (RuleSet.RememberedTimber or RuleSet.WellLifecycle))
    throw new ArgumentException("This comparison uses frontier-107 and frontier-108.");
foreach (int seed in new[] { 2339, 2326, 1432, 94832131 }) Measure(seed);

void Measure(int seed)
{
    const int hours = 2688;
    var world = new World(seed, rules: rules);
    long livingHours = 0, thirstyHours = 0, capHours = 0;
    int read = 0, caravanDigs = 0, urgentDigs = 0, emergencyHoles = 0;
    int landings = 0, missedLandings = 0, dryLandings = 0;
    var ashore = new HashSet<int>();
    Snapshot state = world.Observe();
    for (int hour = 0; hour < hours; hour++)
    {
        world.Advance();
        state = world.Observe();
        var residents = state.People;
        foreach (var p in residents.Where(Living))
        {
            livingHours++;
            if (p.Thirst >= 48) thirstyHours++;
            if (p.Thirst == 100) capHours++;
        }
        for (; read < state.Events.Count; read++)
        {
            var e = state.Events[read];
            var p = residents[e.PersonId];
            if (e.Code == Act.DugWell)
            {
                if (p.Trek?.Caravan != null) caravanDigs++;
                if (p.Thirst >= 44) urgentDigs++;
                if (p.Thirst >= 48 && p.Trek == null && p.Crossing == null) emergencyHoles++;
            }
            if (e.Code == Act.MadeLandfall && p.Crossing is { SupplyShore: null } ship &&
                p.Id == ship.LeaderId && ashore.Add(p.Id)) landings++;
            if (e.Code == Act.FoundedPort) ashore.Remove(p.Id);
            if (e.Code == Act.TurnedShip && ashore.Remove(p.Id))
            {
                missedLandings++;
                if (e.Detail.Contains("no drinking water", StringComparison.Ordinal)) dryLandings++;
            }
        }
    }

    var events = state.Events;
    var wells = state.Camps!.Where(c => c.Well != null).ToArray();
    var living = state.People.Where(Living).ToArray();
    var occupied = living.Select(p => p.Base?.Site).OfType<Cell>().ToHashSet();
    var towns = events.Where(e => e.Code == Act.FoundedTown).Select(e => e.CampSite!.Value).ToHashSet();
    var dry = events.Where(e => e.Code == Act.DryWell).CountBy(e => (e.PersonId, e.CampSite)).ToArray();
    int worst = dry.Select(g => g.Value).DefaultIfEmpty().Max();
    int N(Act act) => events.Count(e => e.Code == act);
    int Stage(string stage) => wells.Count(c => c.Well!.Stage == stage);
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        rules = state.Rules, seed, hours, livingHours, thirstyHours, capHours, population = living.Length,
        wells = wells.Length, noBed = wells.Count(c => c.Uses == 0),
        near = wells.Count(c => wells.Any(d => d != c && d.Site.Distance(c.Site, true) <= 4)),
        hole = Stage("hole"), lined = Stage("lined"), maintained = Stage("maintained"), silted = Stage("silted"),
        dug = N(Act.DugWell), caravanDigs, urgentDigs, emergencyHoles,
        dryDigs = dry.Sum(g => g.Value), dryPairs = dry.Length, worstDry = worst,
        linedEver = N(Act.LinedWell), siltedEver = N(Act.SiltedWell), collapsed = N(Act.CollapsedWell),
        upkeep = events.Count(e => e.Code == Act.TendedWell && e.Detail.StartsWith("Spent an hour clearing the lining", StringComparison.Ordinal)),
        reclaimed = events.Count(e => e.Code == Act.TendedWell && e.Detail.StartsWith("Spent an hour lifting silt", StringComparison.Ordinal)),
        newBeds = events.Where(e => e.Code == Act.Adopt).Select(e => e.CampSite).Distinct().Count(),
        activeBeds = occupied.Count, towns = towns.Count, activeTowns = towns.Count(occupied.Contains),
        starving = N(Act.Starved), landings, missedLandings, dryLandings, pendingLandings = ashore.Count,
        ports = N(Act.FoundedPort), digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)))
    }));
}

static bool Living(Person p) => p.Goal.Code is not (Act.Died or Act.Starved);
