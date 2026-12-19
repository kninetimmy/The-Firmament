namespace Firmament.Core;

public sealed partial class World
{
    private object MeasureLivelihoods(int years)
    {
        _ = BoatMaterials;
        _ = Fish;
        int jobs = 0, lessons = 0, shortfalls = 0, meals = 0, lostWages = 0;
        HashSet<int> workers = [], successors = [];
        Dictionary<int, int> pending = [];
        object? first = null, handoff = null, shortage = null, learnedOnly = null;
        while (tick < years * Year)
        {
            events.Clear();
            Advance();
            foreach (var e in events)
            {
                var p = people[e.PersonId];
                switch (e.Code)
                {
                    case Act.PreservedStock:
                        var job = e.DryingJob!;
                        jobs++;
                        workers.Add(p.Id);
                        pending.Add(p.Id, tick);
                        var witness = new { tick, p.Id, p.Name, e.CampSite, job };
                        first ??= witness;
                        if (job.Lesson is { } learned)
                        {
                            successors.Add(p.Id);
                            if (p.Pursuit?.Provisioning is not { Proven: true }) learnedOnly ??= witness;
                            if (people[learned.TeacherId].Dead || people[learned.TeacherId].At != p.At)
                                handoff ??= witness;
                        }
                        break;
                    case Act.CampShare or Act.CampMeal when pending.Remove(p.Id, out int worked):
                        if (tick != worked + 1) throw new InvalidDataException($"Late wage at hour {tick}.");
                        meals++;
                        break;
                    case Act.Died:
                        if (pending.Remove(p.Id)) lostWages++;
                        break;
                    case Act.LearnedDrying:
                        lessons++;
                        break;
                    case Act.NoDryingWork:
                        shortfalls++;
                        shortage ??= new { tick, p.Id, p.Name, e.CampSite, p.Drying };
                        break;
                }
            }
            if (pending.Values.Any(hour => hour < tick))
                throw new InvalidDataException($"Unaccounted wage at hour {tick}.");
        }
        return new
        {
            seed,
            rules = rules.Label(),
            years,
            jobs,
            meals,
            lostWages,
            pending = pending.Count,
            workers = workers.Count,
            lessons,
            successors = successors.Count,
            shortfalls,
            first,
            handoff,
            learnedOnly,
            shortage
        };
    }
}
