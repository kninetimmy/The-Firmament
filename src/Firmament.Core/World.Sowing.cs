using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record SeedHeap(int PatchId, int RottedAt, int? WetAt = null);
public sealed record SowingLesson(int TeacherId, int HarvestedRow, int SownAt, int TendedAt);
public sealed record SowingSkill(Cell Site, int Tick, SeedHeap? Find = null, SowingLesson? Lesson = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SeedHeap? SeedHeap { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SowingSkill? Sowing { get; init; }
}

public sealed partial class World
{
    private const int SeedLife = 48;

    private static bool IsSowingEvent(Act code) => code is >= Act.FoundSeedling and <= Act.LostSowing;

    private bool KnowsSowing(Person p) => !rules.HasSowingDiscovery || p.Sowing != null;

    private string SowingSource(Person p) => p.Sowing is not { } skill ? "" :
        skill.Lesson is { } lesson ? $" {people[lesson.TeacherId].Name} showed me how at hour {skill.Tick}." :
        $" I'm following the sprout I found at hour {skill.Tick}.";

    // Rot displaces dry fruit, never a seed already germinating. Rain at this
    // address matters even if the household is away and the shelf is now empty.
    private SeedHeap? WeatherHeap(Camp camp, SeedHeap heap)
    {
        if (CurrentSeason == Season.Winter || camp.Shelter?.Covered != true || camp.IsRuin(tick) ||
            (heap.WetAt is int wet ? tick - wet >= TendBefore : tick - heap.RottedAt > SeedLife)) return null;
        if (biosphere!.WeatherAt(camp.Site) is WeatherKind.Storm or WeatherKind.Hurricane)
            return tick - heap.RottedAt <= SeedLife ? heap with { WetAt = tick } : null;
        return heap;
    }

    private void ArrangeSowing(IEnumerable<Person> available, Func<Person, bool> free, List<int> nearby)
    {
        bool Ready(Person p) => Adult(p, tick) && p.Illness == null &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate);

        foreach (var p in available)
        {
            if (!Ready(p)) continue;
            int index = LocalWorkCamp(p);
            if (index < 0) continue;
            var camp = camps[index];
            if (p.Sowing == null)
            {
                if (camp.SeedHeap is not { WetAt: int wet } heap || tick - wet < TendAfter) continue;
                campWork.Add(index, camp.Shelter!);
                camps[index] = camp with { SeedHeap = null };
                people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1, Sowing = new(camp.Site, tick, heap) },
                    Act.FoundSeedling, $"{p.Name} spent an hour unearthing a sprout beside the shelf. A root came out of a seed! " +
                    $"The fruit rotted at hour {heap.RottedAt} and rain last soaked it at hour {wet}.",
                    heap.PatchId, camp.Site);
                continue;
            }

            // Seeing somebody else's harvest, or simply tending a first row, is not a demonstration.
            if (camp.Field is not { TendedAt: int tended } row || row.GrowerId != p.Id ||
                p.Farming is not { Harvests: > 0, LastSuccessfulSowing: int prior } ||
                prior <= p.Sowing.Tick || (long)prior + CropHours >= row.SownAt) continue;
            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue)) continue;
            var pupil = residents.FirstOrDefault(q => q.Sowing == null && Ready(q) && free(q));
            if (pupil == null) continue;

            campWork.Add(index, camp.Shelter!);
            var lesson = new SowingLesson(p.Id, prior, row.SownAt, tended);
            people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.TaughtSowing,
                $"I ate from the row I sowed at hour {prior}. Spent an hour showing {pupil.Name} where I buried " +
                $"the seeds of this row at hour {row.SownAt} and how I tended them at hour {tended}.",
                row.SeedPatchId, camp.Site);
            people[pupil.Id] = SetGoal(pupil with
            {
                Fatigue = pupil.Fatigue + 1,
                Sowing = new(camp.Site, tick, Lesson: lesson)
            }, Act.LearnedSowing, $"{p.Name} spent an hour showing me the row sown at hour {row.SownAt}. " +
                "I can bury seeds from my own fruit.", row.SeedPatchId, camp.Site);
        }
    }

    // A journal entry for the observer, not a report sent to other households.
    private void NoteSowingLoss(Person p)
    {
        if (p.Base?.Site != p.At || RequiredCamp(p.At).IsRuin(tick) ||
            people.Any(q => !q.Dead && q.Base?.Site == p.At && q.Sowing != null)) return;
        Record(p, Act.LostSowing, $"{p.Name} died at {BoatPoint(p.At)}. No surviving resident of this camp " +
            "had learned to sow.", null, p.At);
    }

    private static void ValidateSowing(Snapshot state)
    {
        var level = state.Level;
        Frontier? land = null;
        bool ValidHeap(SeedHeap heap, Cell site, int hour) =>
            level.HasSowingDiscovery && state.Seed >= 0 && heap.RottedAt > 0 && heap.RottedAt <= hour &&
            Frontier.SeasonAt(level, heap.RottedAt) != Season.Winter && Frontier.SeasonAt(level, hour) != Season.Winter &&
            (uint)heap.PatchId < state.Patches.Length && state.Patches[heap.PatchId] is { RegrowHours: > 0 } &&
            Arable(land ??= new(state.Seed, true, true), site) &&
            (heap.WetAt is int wet ? wet >= heap.RottedAt && wet - heap.RottedAt <= SeedLife &&
                wet <= hour && hour - wet < TendBefore : hour - heap.RottedAt <= SeedLife);

        bool KnewAt(int id, int hour) => (uint)id < state.People.Length && hour <= state.Tick &&
            state.People[id] is { Sowing.Tick: int learned } p && p.Id == id && learned < hour &&
            (!p.Dead || hour < p.Goal.Since);

        void CheckGrower(int id, int hour)
        {
            if (!KnewAt(id, hour))
                throw new InvalidDataException($"Invalid sowing by grower {id} at hour {hour}.");
        }

        if (level.HasSowingDiscovery)
            foreach (var patch in state.Patches)
                if (patch?.Orchard is { } orchard) CheckGrower(orchard.GrowerId, orchard.SownAt);

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.SeedHeap is { } heap && (camp.Shelter?.Covered != true || camp.IsRuin(state.Tick) ||
                heap.RottedAt <= camp.Founded || !ValidHeap(heap, camp.Site, state.Tick)))
                throw new InvalidDataException($"Invalid seed heap at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            if (!level.HasSowingDiscovery || camp == null) continue;
            if (camp.Field is { } row) CheckGrower(row.GrowerId, row.SownAt);
            if (camp.Field?.TwinSeed is { } parent) CheckGrower(parent.GrowerId, parent.SownAt);
            if (camp.TwinSeed is { } seed) CheckGrower(seed.GrowerId, seed.SownAt);
            if (camp.Soil?.Clover is { } clover) CheckGrower(clover.PersonId, clover.Tick);
            foreach (var field in camp.Farmland ?? []) CheckGrower(field.GrowerId, field.SownAt);
        }

        foreach (var p in state.People)
        {
            if (p.Sowing is not { } skill) continue;
            InvalidDataException Error() => new($"Invalid sowing knowledge for {p.Name} at hour {state.Tick}.");
            if (!level.HasSowingDiscovery || skill.Tick <= 0 || skill.Tick > state.Tick || !Adult(p, skill.Tick) ||
                p.Dead && p.Goal.Since <= skill.Tick || !Frontier.Contains(skill.Site, true) ||
                Frontier.SeasonAt(level, skill.Tick) == Season.Winter) throw Error();
            if (skill.Find is { } find)
            {
                if (skill.Lesson != null || !ValidHeap(find, skill.Site, skill.Tick) ||
                    find.WetAt is not int wet || skill.Tick - wet < TendAfter) throw Error();
                continue;
            }
            if (skill.Lesson is not { } lesson || lesson.TeacherId == p.Id ||
                !KnewAt(lesson.TeacherId, lesson.HarvestedRow) || !KnewAt(lesson.TeacherId, skill.Tick) ||
                state.People[lesson.TeacherId].Farming is not { Harvests: > 0, LastSuccessfulSowing: int last } harvest ||
                harvest.Harvests == 1 && last != lesson.HarvestedRow ||
                (long)lesson.HarvestedRow + CropHours >= lesson.SownAt ||
                Frontier.SeasonAt(level, lesson.HarvestedRow) == Season.Winter ||
                Frontier.SeasonAt(level, lesson.SownAt) == Season.Winter ||
                (long)lesson.TendedAt - lesson.SownAt is < TendAfter or >= TendBefore ||
                lesson.TendedAt >= skill.Tick || skill.Tick - lesson.SownAt >= CropHours + CropKeeps) throw Error();
        }
    }
}
