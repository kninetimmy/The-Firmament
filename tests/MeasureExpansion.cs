#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using Firmament.Core;

// Fixed seeds, default regrowth and no new ages. Report lived-in camps
// separately from the most distant stop anyone ever adopted.
const int years = 25;
var rules = new[] { RuleSet.HarvestFirst, RuleSet.Tallies, RuleSet.Boats };
var trials = (from seed in new[] { 1421, 1422, 1427, 1430 }
              from level in rules
              select (seed, level)).ToArray();
var rows = new string[trials.Length];
Parallel.For(0, trials.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
{
    var (seed, level) = trials[i];
    var world = new World(seed, rules: level);
    for (int hour = 0; hour < years * Frontier.HoursPerYear; hour++) world.Advance();
    var state = world.Observe();
    int BeyondVale(Cell site) =>
        Math.Abs(site.X - Math.Clamp(site.X, 0, state.Terrain[0].Length - 1)) +
        Math.Abs(site.Y - Math.Clamp(site.Y, 0, state.Terrain.Length - 1));

    var living = state.People.Where(p => p.Goal.Code is not (Act.Died or Act.Starved)).ToArray();
    var occupied = living.Where(p => p.Base != null).Select(p => p.Base!.Site).ToHashSet();
    var camps = state.Camps!.Where(c => !c.IsRuin(state.Tick) && occupied.Contains(c.Site)).ToArray();
    int edge = camps.Select(c => BeyondVale(c.Site)).DefaultIfEmpty().Max();
    int furthest = state.Events.Where(e => e.Code == Act.Adopt)
        .Select(e => BeyondVale(e.CampSite!.Value)).DefaultIfEmpty().Max();
    var counts = state.Events.CountBy(e => e.Code).ToDictionary();
    int N(Act code) => counts.GetValueOrDefault(code);
    int bornHere = state.Events.Count(e => e.Code is Act.Departed or Act.Guided && state.People[e.PersonId].BornAt > 0);
    rows[i] = $"{seed} | {state.Rules} | {living.Length} | {camps.Length} | {edge} | {furthest} | " +
        $"{N(Act.Departed) + N(Act.Guided)}/{bornHere} | {N(Act.LearnedSkill)} | {N(Act.SoughtRoom)} | " +
        $"{N(Act.FormedParty)}/{N(Act.SettledTogether)} | {N(Act.LaunchedBoat)}/{N(Act.LandedBoat)}";
});
Console.WriteLine($"At year {years}. Distances are cells beyond the original valley by the shortest grid distance.");
Console.WriteLine("Seed | Rules | Living | Inhabited camps | Current edge | Furthest adopted | " +
    "River trips/by descendants | Skill lessons | Household departures | Parties/settled together | Launches/landings");
foreach (string row in rows) Console.WriteLine(row);
