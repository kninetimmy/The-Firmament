using System.Text.Json.Serialization;

namespace Firmament.Core;

// Stock stays on the shelf. The worker takes a different portion to eat next hour.
public sealed record DryingJob(int WorkerId, CampPortion Wage, CampPortion Stock,
    int? ApprenticeId, SkillLesson? Lesson)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RackBatch? Batch { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Skill? Drying { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPortion? Wage { get; init; }
}

public sealed partial class World
{
    private IEnumerable<Person> ResidentsAtShelf(Cell site, List<int> nearby)
    {
        IndexLocations();
        nearby.Clear();
        for (int id = peopleAt.GetValueOrDefault(site, -1); id >= 0; id = nextAtSite[id])
            nearby.Add(id);
        return nearby.Select(id => people[id]).Where(q => q.Base?.Site == site);
    }

    private bool MealDue(Person p) => p.Hunger >= Hungry - 1 || ChildOf(p.Id, tick) is { Hunger: >= Hungry - 1 };

    private void ArrangeDrying(Person?[] partners)
    {
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null &&
            p.Base?.Site == p.At && p.TimberFrom == null && p.Ember == null && p.Provision == null &&
            !Dependent(p, tick) && HasSpareHour(p) && p.Fatigue + 2 < Tired &&
            ChildOf(p.Id, tick) is not { Hunger: >= Hungry - 1 };

        List<int> nearby = [];
        List<int> candidates = [];
        foreach (int id in Residents.Living)
        {
            var worker = people[id];
            if (!Free(worker)) continue;
            candidates.Add(worker.Id);
            if (worker.Hunger < Hungry / 2 || worker.Hunger >= Hungry - 1 ||
                worker.Drying == null && worker.Pursuit?.Provisioning is not { Proven: true }) continue;

            int index = CampIndex(worker.At);
            var camp = camps[index];
            if (campWork.ContainsKey(index) || camp.IsRuin(tick) || !camp.Shelter!.Covered ||
                camp.Reserve is not { Length: >= 2 } shelf) continue;

            // Pay from another person's contribution, never the last portion.
            // A hungry resident or a child due a meal has the first call on stock.
            var wage = shelf[0];
            if (wage.GathererId == worker.Id || wage.Food.SpoilsAt <= tick + 1L ||
                shelf.Skip(1).FirstOrDefault(s => s.Food.DriedAt == null) is not { } fruit) continue;

            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue)) continue;
            var pupil = worker.Drying is { Proven: true }
                ? residents.FirstOrDefault(q => q.Drying == null && Free(q)) : null;
            DryForPay(index, worker, pupil, fruit);
        }
        // Each job can take a worker or a pupil out of the running. Read their
        // current assignment in resident order on every pass.
        var available = candidates.Select(id => people[id]).Where(p => p.Goal.Since != tick);
        if (rules.HasDryingRacks) ArrangeRacks(available, Free);
        if (rules.HasRackStudy) StudyRacks(available);
        if (rules.HasPottery) ArrangePottery(available, nearby);
        if (rules.HasKilns) ImprovePits(available, Free, nearby);
        if (rules.HasCopper) ArrangeSmelting(available, Free, nearby);
        if (rules.HasConstruction) ArrangeConstruction(available, nearby);
        if (rules.HasTownWork) HireVisitors(partners, nearby);
        if (rules.HasSowingDiscovery) ArrangeSowing(available, Free, nearby);
    }

    private void DryForPay(int index, Person worker, Person? pupil, CampPortion fruit)
    {
        var camp = camps[index];
        var shelf = camp.Reserve!;
        var wage = shelf[0];
        CampPortion Dry(CampPortion portion) => portion with { Food = portion.Food with { DriedAt = tick } };
        var dried = Dry(fruit);
        RackBatch? batch = null;
        var rack = camp.Rack;
        if (rack != null && shelf is [_, { Food.DriedAt: null }, { Food.DriedAt: null } extra])
        {
            rack = rack with { Batches = rack.Batches + 1 };
            batch = new(rack, Dry(extra));
            if (rack.Batches == RackBatches) rack = null;
        }
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with
        {
            Rack = rack,
            Reserve = Restock(shelf, fruit, dried, batch)
        };
        var job = new DryingJob(worker.Id, wage, dried, pupil?.Id, worker.Drying?.Lesson) { Batch = batch };
        RecordDrying(worker, pupil, job);
        if (batch != null && rack == null)
            Record(worker, Act.LostRack, $"The rack built at hour {batch.Rack.BuiltAt} cracked after its second load.",
                null, camp.Site);
    }

    private static CampPortion[] Restock(CampPortion[] shelf, CampPortion fruit, CampPortion dried, RackBatch? batch) =>
        [.. shelf.Skip(1).Select(s => s == fruit ? dried : batch?.Extra ?? s).OrderBy(s => s.Food.SpoilsAt)];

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
        string extra = job.Batch is { } batch
            ? $" On {people[batch.Rack.MakerId].Name}'s rack from hour {batch.Rack.BuiltAt}, I also dried " +
              $"{people[batch.Extra.GathererId].Name}'s fruit from hour {batch.Extra.Food.PackedAt}. " +
              $"It keeps until hour {batch.Extra.Food.SpoilsAt}." : "";
        Work(worker with { Drying = practice, Wage = wage }, Act.PreservedStock,
            $"Dried the fruit {people[stock.GathererId].Name} picked at hour {stock.Food.PackedAt}. " +
            $"It will keep until hour {stock.Food.SpoilsAt}.{extra} My pay is the portion " +
            $"{people[wage.GathererId].Name} left at hour {wage.DepositedAt}.{source}{helper}");
        if (pupil == null) return;

        int when = worker.Drying!.PracticedAt!.Value;
        var learned = new Skill(0, null, new(worker.Id, tick, when));
        Work(pupil with { Drying = learned }, Act.LearnedDrying,
            $"Spent an hour laying out fruit with {worker.Name}, who last dried a portion at hour {when}. " +
            "Next time I can take the work myself.");
    }
}
