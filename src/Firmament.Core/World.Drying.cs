using System.Text.Json.Serialization;

namespace Firmament.Core;

// Stock stays on the shelf. The worker takes a different portion to eat next hour.
public sealed record DryingJob(int WorkerId, CampPortion Wage, CampPortion Stock,
    int? ApprenticeId, SkillLesson? Lesson);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Skill? Drying { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPortion? Wage { get; init; }
}

public sealed partial class World
{
    private void ArrangeDrying(Person?[] partners)
    {
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null &&
            p.Base?.Site == p.At && p.TimberFrom == null && p.Ember == null && p.Provision == null &&
            !Dependent(p, tick) && HasSpareHour(p) && p.Fatigue + 2 < Tired &&
            ChildOf(p.Id, tick) is not { Hunger: >= Hungry - 1 };

        List<int> nearby = [];
        foreach (var worker in people)
        {
            if (worker.Hunger < Hungry / 2 || worker.Hunger >= Hungry - 1 ||
                worker.Drying == null && worker.Pursuit?.Provisioning is not { Proven: true } ||
                !Free(worker)) continue;

            int index = CampIndex(worker.At);
            var camp = camps[index];
            if (campWork.ContainsKey(index) || camp.IsRuin(tick) || !camp.Shelter!.Covered ||
                camp.Reserve is not { Length: >= 2 } shelf) continue;

            // Pay from another person's contribution, never the last portion.
            // A hungry resident or a child due a meal has the first call on stock.
            var wage = shelf[0];
            if (wage.GathererId == worker.Id || wage.Food.SpoilsAt <= tick + 1L ||
                shelf.Skip(1).FirstOrDefault(s => s.Food.DriedAt == null) is not { } fruit) continue;

            FindPeopleWithinStep(camp.Site, nearby);
            var residents = nearby.Select(id => people[id]).Where(q =>
                !q.Dead && q.At == camp.Site && q.Base?.Site == camp.Site);
            if (residents.Any(q => q.Hunger >= Hungry - 1 || ChildOf(q.Id, tick) is { Hunger: >= Hungry - 1 }))
                continue;
            var pupil = worker.Drying is { Proven: true }
                ? residents.FirstOrDefault(q => q.Drying == null && Free(q)) : null;
            var dried = fruit with { Food = fruit.Food with { DriedAt = tick } };
            campWork.Add(index, camp.Shelter);
            camps[index] = camp with
            {
                Reserve = [.. shelf.Skip(1).Select(s => s == fruit ? dried : s).OrderBy(s => s.Food.SpoilsAt)]
            };
            var job = new DryingJob(worker.Id, wage, dried, pupil?.Id, worker.Drying?.Lesson);
            RecordDrying(worker, pupil, job);
        }
    }

    private void RecordDrying(Person worker, Person? pupil, DryingJob job)
    {
        void Work(Person p, Act code, string reason)
        {
            events.Add(new Incident(tick, p.Id, code, reason, job.Stock.Food.PatchId)
            {
                CampSite = worker.At,
                DryingJob = job
            });
            people[p.Id] = p with { Goal = new(code, reason, tick, job.Stock.Food.PatchId), Fatigue = p.Fatigue + 1 };
        }

        var stock = job.Stock;
        var wage = job.Wage;
        var practice = new Skill((worker.Drying?.Practice ?? 0) + 1, tick, job.Lesson);
        string source = job.Lesson is { } lesson
            ? $" {people[lesson.TeacherId].Name} taught me at hour {lesson.Tick}." : "";
        string helper = pupil == null ? "" : $" {pupil.Name} worked beside me.";
        Work(worker with { Drying = practice, Wage = wage }, Act.PreservedStock,
            $"Dried the fruit {people[stock.GathererId].Name} picked at hour {stock.Food.PackedAt}. " +
            $"It will keep until hour {stock.Food.SpoilsAt}. My pay is the portion " +
            $"{people[wage.GathererId].Name} left at hour {wage.DepositedAt}.{source}{helper}");
        if (pupil == null) return;

        int when = worker.Drying!.PracticedAt!.Value;
        var learned = new Skill(0, null, new(worker.Id, tick, when));
        Work(pupil with { Drying = learned }, Act.LearnedDrying,
            $"Spent an hour laying out fruit with {worker.Name}, who last dried a portion at hour {when}. " +
            "Next time I can take the work myself.");
    }
}
