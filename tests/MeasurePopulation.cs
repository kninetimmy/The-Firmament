#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using Firmament.Core;

// Fix the cohort before observing any outcomes. No new ages, interventions or saves.
const int year = Frontier.HoursPerYear;
const int years = 200;
var results = new string[10];
Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
{
    int seed = 1421 + i;
    var world = new World(seed, regrowth: true, ages: true);
    for (int hour = 0; hour < years * year; hour++) world.Advance();
    var state = world.Observe();
    var people = state.People;
    var history = state.Events;
    int End(Person p) => p.Goal.Action == "Died" ? p.Goal.Since : state.Tick + 1;
    int Living(int at) => people.Count(p => p.BornAt <= at * year && End(p) > at * year);
    var births = people.Where(p => p.BornAt > 0).ToArray();
    var adults = births.Where(p => End(p) - p.BornAt >= 20 * year).ToArray();
    int parents = adults.Count(p => births.Any(c => c.ParentId == p.Id));
    int lastBirth = births.Select(p => p.BornAt!.Value).DefaultIfEmpty().Max();
    int hunger = people.Count(p => p.Goal.Action == "Died" && p.Goal.Reason.Contains("died of hunger"));
    int lastLesson = people.Where(p => p.Lesson != null).Select(End).DefaultIfEmpty().Max();
    var moves = history.Where(e => e.Kind == "Adopted camp").ToArray();
    var stock = history.Where(e => e.Kind == "Stocked camp").ToArray();
    int largest = stock.GroupBy(e => e.CampSite).Select(g => g.Count()).DefaultIfEmpty().Max();
    int losses = history.Count(e => e.Kind == "Camp food spoiled");
    int meals = history.Count(e => e.Kind is "Ate from camp" or "Reserved a camp share");
    if (stock.Length != meals + losses + state.Camps!.Count(c => c.Store != null))
        throw new InvalidDataException($"Unaccounted camp food on seed {seed}.");
    results[i] = $"{seed} | {Living(25)}/{Living(50)}/{Living(100)}/{Living(200)} | " +
        $"{births.Length}/{adults.Length}/{parents} | {lastBirth} | {hunger}/{people.Length - Living(years) - hunger} | " +
        $"{state.ExtinctAt?.ToString() ?? "alive"} | {moves.FirstOrDefault()?.Tick} | " +
        $"{moves.Select(e => e.PersonId).Distinct().Count()} | {lastLesson} | {largest}/{stock.Length} | {losses}";
});
Console.WriteLine("Seed | Living Y25/50/100/200 | Born/20+/parents | Last birth | Hunger/age | Extinct | First base | Migrants | Last roofer lost | Top camp/all deposits | Spoiled");
foreach (string row in results) Console.WriteLine(row);
