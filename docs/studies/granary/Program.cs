using Firmament.Core;

int seed = int.Parse(args[0]), hours = int.Parse(args[1]);
var world = new World(seed, rules: RuleSets.Parse("frontier-88")) { DecisionWorkers = 1 };
world.History!.HostKeepsPoints = true;
int deposits = 0, meals = 0, packed = 0, old = 0, roof = 0, ruin = 0;
Console.WriteLine("seed hour deposits age roof ruin meals packed remaining");
for (int hour = 1; hour <= hours; hour++)
{
    world.Advance();
    var events = world.ReadJournal().Events;
    for (int j = events.Count - 1; j >= 0 && events[j].Tick == hour; j--)
    {
        var e = events[j];
        switch (e.Code)
        {
            case Act.StockedGranary: deposits++; break;
            case Act.GranaryMeal: meals++; break;
            case Act.LedParty:
            case Act.JoinedFounders: packed++; break;
            case Act.LostGranaryFood:
                if (e.Detail.StartsWith("The food was too old.", StringComparison.Ordinal)) old++;
                else if (e.Detail.StartsWith("The roof gave way.", StringComparison.Ordinal)) roof++;
                else if (e.Detail.StartsWith("The camp fell to ruin.", StringComparison.Ordinal)) ruin++;
                else throw new InvalidDataException(e.Detail);
                break;
        }
    }
    if (hour % 3360 != 0 && hour != hours) continue;
    int remaining = world.Observe().CampRows!.Sum(c => c.Granary?.Stock.Count ?? 0);
    if (deposits != old + roof + ruin + meals + packed + remaining)
        throw new InvalidDataException($"Unbalanced granaries at H{hour}.");
    Console.WriteLine($"{seed} {hour} {deposits} {old} {roof} {ruin} {meals} {packed} {remaining}");
}

world.Report(meals, old + roof + ruin);
