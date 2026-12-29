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
    int founders = world.Observe().People.Length;
    // A shared bed counts once per census. Compare the same people a year apart.
    const int week = 7 * 24;
    const int year = Frontier.HoursPerYear;
    long bedHours = 0;
    int eligible = 0, retained = 0;
    Dictionary<int, CampBase> previous = [];
    for (int i = 0; i < hours; i++)
    {
        world.Advance();
        int hour = i + 1;
        if (hour % week != 0 && hour != hours) continue;
        var people = world.Observe().People;
        var settled = people.Where(p => p.Base != null).ToDictionary(p => p.Id, p => p.Base!);
        int interval = i % week + 1;
        bedHours += interval * settled.Values.Select(b => b.Site).Distinct().Count();
        if (hour % year != 0) continue;
        foreach (var (id, bed) in previous)
        {
            if (people[id].Goal.Code is Act.Died or Act.Starved) continue;
            eligible++;
            if (settled.TryGetValue(id, out var current) && current.Site == bed.Site && current.Since == bed.Since)
                retained++;
        }
        previous = settled;
    }
    var state = world.Observe();
    var living = state.People.Where(p => p.Goal.Code is not (Act.Died or Act.Starved)).ToArray();
    var camps = state.Camps ?? [];
    var records = state.Events.Where(e => e.Code is Act.FiredPot or Act.OpenedWorkshop or Act.ExaminedRock or
        Act.LostWorkshop or Act.TaughtSmelting or Act.Repaired or
        Act.DugRock or Act.SmeltedCopper or Act.FailedSmelt or Act.LearnedSmelting or Act.FiredBricks or
        Act.RaisedWindbreak or Act.FittedGlass or Act.MadeBlade or Act.Renewed or >= Act.LitHearth).ToArray();
    var oldAge = state.People.Where(p => p.Goal.Code == Act.Died).ToArray();
    int starved = state.People.Count(p => p.Goal.Code == Act.Starved);
    int births = state.People.Count(p => p.BornAt > 0);
    if (founders + births - starved - oldAge.Length != living.Length)
        throw new InvalidDataException($"Census does not balance for seed {seed}.");
    // Loss is recorded against the builder. A different resident may have made the copper.
    var losses = records.Where(e => e.Code == Act.LostWorkshop).Select(loss =>
    {
        var pit = records.Last(e => e.Code == Act.OpenedWorkshop && e.CampSite == loss.CampSite && e.Tick < loss.Tick);
        var makers = records.Where(e => e.Code == Act.SmeltedCopper && e.CampSite == loss.CampSite &&
            e.Tick >= pit.Tick && e.Tick < loss.Tick).Select(e => e.PersonId).Distinct();
        return new
        {
            opened = pit.Tick,
            lost = loss.Tick,
            builder = loss.PersonId,
            potterAlive = living.Any(p => p.Id == loss.PersonId && p.LastPotFiredAt != null),
            taughtFireLater = state.People.Count(p => p.FiringLesson is { } lesson &&
                lesson.TeacherId == loss.PersonId && lesson.Tick > loss.Tick),
            makers = makers.Select(id => new
            {
                id,
                state.People[id].Name,
                alive = living.Any(p => p.Id == id && p.Smelting?.FirstBeadAt != null),
                taughtLater = records.Count(e => e.PersonId == id && e.Code == Act.TaughtSmelting && e.Tick > loss.Tick)
            })
        };
    });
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
        founders,
        births,
        starved,
        oldAge = oldAge.Length,
        annualLiving = Enumerable.Range(1, hours / year).Select(y => state.People.Count(p =>
            (p.BornAt ?? 0) <= y * year && (p.Goal.Code is not (Act.Died or Act.Starved) || p.Goal.Since > y * year))),
        meanYearsAtOldAge = oldAge.Average(p => (p.Goal.Since - p.BornAt) / (double)year),
        bedYears = bedHours / (double)year,
        eligible,
        retained,
        losses,
        firingTeachers = state.People.Where(p => p.FiringLesson != null).Select(p => new
        {
            p.FiringLesson!.TeacherId,
            p.FiringLesson.Tick,
            pupil = p.Id,
            alive = living.Any(q => q.Id == p.Id)
        }),
        livingCopperMakers = living.Count(p => p.Smelting?.FirstBeadAt != null),
        standingKilns = camps.Count(c => c.Workshop?.Kiln != null),
        standingSmelters = camps.Count(c => c.Workshop?.Kiln?.Flue != null),
        incidents = state.IncidentCount,
        actions
    }));
}
