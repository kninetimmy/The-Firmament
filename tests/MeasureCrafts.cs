#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Text.Json;
using Firmament.Core;

if (args.Length < 3 || !int.TryParse(args[1], out int hours) || hours < 1)
    throw new ArgumentException("Usage: MeasureCrafts RULES HOURS SEED [SEED ...]");
var rules = RuleSets.Parse(args[0]);
foreach (string arg in args.Skip(2))
{
    if (!int.TryParse(arg, out int seed) || seed < 0) throw new ArgumentException("Invalid seed.");
    Measure(seed);
}

void Measure(int seed)
{
    var world = new World(seed, rules: rules);
    for (int i = 0; i < hours; i++) world.Advance();
    var state = world.Observe();
    var living = state.People.Where(p => p.Goal.Code is not (Act.Died or Act.Starved)).ToArray();
    var camps = state.Camps ?? [];
    var records = state.Events.Where(e => e.Code is Act.FiredPot or Act.OpenedWorkshop or Act.ExaminedRock or
        Act.DugRock or Act.SmeltedCopper or Act.FailedSmelt or Act.LearnedSmelting or Act.FiredBricks or
        Act.RaisedWindbreak or Act.FittedGlass or Act.MadeBlade or Act.Renewed or >= Act.LitHearth);
    var actions = records.GroupBy(e => e.Code).ToDictionary(g => g.Key.ToString(), g => new
    {
        count = g.Count(),
        first = g.First().Tick,
        who = state.People[g.First().PersonId].Name,
        evidence = g.First().Detail
    });
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        seed,
        rules = state.Rules,
        hours,
        residentsEver = state.People.Length,
        living = living.Length,
        livingCopperMakers = living.Count(p => p.Smelting?.FirstBeadAt != null),
        standingKilns = camps.Count(c => c.Workshop?.Kiln != null),
        standingSmelters = camps.Count(c => c.Workshop?.Kiln?.Flue != null),
        incidents = state.IncidentCount,
        actions
    }));
}
