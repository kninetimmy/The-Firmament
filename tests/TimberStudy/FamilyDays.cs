using System.Text.Json;

namespace Firmament.Core;

public sealed partial class World
{
    // Follow one adult across the whole family day. Keep the furthest check
    // reached in any single hour; never combine food at noon with a roof at dusk.
    private enum Outcome { Caring, Away, Busy, Uncovered, Needs, NoPlot, Birth }

    private static void StudyFamilyDays(RuleSet level)
    {
        var rows = new string[10];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var world = new World(1421 + i, regrowth: true, level, history: null);
            rows[i] = JsonSerializer.Serialize(world.MeasureFamilyDays());
        });
        foreach (string row in rows) Console.WriteLine(row);
    }

    private object MeasureFamilyDays()
    {
        int founders = people.Length;
        var days = new Dictionary<(int Adult, int Day), Outcome>();
        int livingAt25 = 0;
        int twoSteps = 0;
        while (tick < 50 * Year)
        {
            int before = people.Length;
            Advance();
            foreach (var child in people.AsSpan(before))
                if (child.At.Distance(child.Home, Wraps) == 2) twoSteps++;
            if (tick == 25 * Year) livingAt25 = people.Count(p => !p.Dead);
            foreach (var p in people)
            {
                if (p.Dead || !FamilyDay(p, tick)) continue;
                var key = (p.Id, tick / 24);
                var result = FamilyHour(p);
                if (!days.TryGetValue(key, out var best) || result > best) days[key] = result;
            }
        }

        var counts = Enum.GetValues<Outcome>().ToDictionary(o => o.ToString(), o => days.Values.Count(v => v == o));
        var births = people[founders..];
        if (counts[nameof(Outcome.Birth)] != births.Length ||
            !births.Select(p => (p.Id, p.BornAt!.Value)).SequenceEqual(
                events.Where(e => e.Code == Act.Born).Select(e => (e.PersonId, e.Tick))) ||
            births.Any(p => days[(p.ParentId!.Value, p.BornAt!.Value / 24)] != Outcome.Birth))
            throw new InvalidDataException($"Family days disagree with births on seed {seed}.");

        return new
        {
            seed,
            rules = rules.Label(),
            founders,
            livingAt25,
            livingAt50 = people.Count(p => !p.Dead),
            eligibleFounders = days.Keys.Where(k => k.Adult < founders).Select(k => k.Adult).Distinct().Count(),
            parentsBornHere = births.Select(p => p.ParentId!.Value).Where(id => id >= founders).Distinct().Count(),
            twoSteps,
            familyHours = events.Count(e => e.Code == Act.FamilyHour),
            familyDays = days.Count,
            counts,
            incidents = events.Count
        };
    }

    private Outcome FamilyHour(Person p)
    {
        // Read after WelcomeChildren: a new parent already has a dependent.
        if (p.Goal.Code == Act.Welcome && p.Goal.Since == tick) return Outcome.Birth;
        if (ChildOf(p.Id, tick) != null) return Outcome.Caring;
        if (!AtFamilyRoof(p, out int camp))
        {
            if (p.At != Residence(p) && p.At != p.Base?.Site) return Outcome.Away;
            if (p.Goal.Code is not (Act.AtCover or Act.AtCamp or Act.UnderRoof or Act.FamilyHour)) return Outcome.Busy;
            return Outcome.Uncovered;
        }
        if (!FamilyNeedsMet(p)) return Outcome.Needs;
        if (NewChild(p, tick, camp < 0 ? null : p.At) == null) return Outcome.NoPlot;
        throw new InvalidDataException($"Unexplained missed birth on seed {seed}, adult {p.Id}, hour {tick}.");
    }
}
