using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record SmeltingLesson(int TeacherId, int BeadAt, int Tick);
public sealed record SmeltingSkill(int? FirstBeadAt = null, SmeltingLesson? Lesson = null);
public sealed record Smelt(int MakerId, int Tick, RockLoad Load, CampPole Fuel, Felling? Cut,
    int? PracticeAt, SmeltingLesson? Lesson, bool Bead)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CharcoalAt { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SmeltingSkill? Smelting { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Smelt? LastSmelt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Beads { get; init; }
}

public partial record Incident
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Smelt? Smelt { get; init; }
}

public sealed partial class World
{
    private static bool IsCopperEvent(Act action) => action is >= Act.ExaminedRock and <= Act.LostBlade;

    // Drying, rack building and pottery have already had their turn at the
    // workshop. A lesson or a firing claims its remaining work slot.
    private void ArrangeSmelting(IEnumerable<Person> available, Func<Person, bool> free, List<int> nearby)
    {
        foreach (var worker in available)
        {
            if (worker.LastPotFiredAt == null && worker.Smelting == null) continue;
            int index = LocalWorkCamp(worker);
            if (index < 0 || camps[index] is not { Workshop: not null } camp || RoofDue(camp.Shelter!)) continue;
            bool ready = !camp.Ore.IsDefaultOrEmpty && camp.Workshop.Kiln is not { Flue: null } &&
                (HasSpare(index) || camp.Workshop.Kiln?.Fuel != null);
            if (!ready && worker.Smelting?.FirstBeadAt == null) continue;
            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue)) continue;

            if (worker.Smelting?.FirstBeadAt is int bead)
            {
                var pupil = residents.FirstOrDefault(q => q.Smelting == null && q.LastPotFiredAt == null &&
                    Adult(q, tick) && free(q));
                if (pupil != null)
                {
                    TeachSmelting(index, worker, pupil, bead);
                    continue;
                }
            }
            if (!ready)
            {
                if (rules.HasDurableTools) WorkBlade(worker, index, camp);
                continue;
            }
            // A newly taught resident gets the next available trial alone.
            var maker = residents.FirstOrDefault(q => q.Smelting is { FirstBeadAt: null, Lesson: not null } &&
                Adult(q, tick) && free(q)) ?? worker;
            FireRock(index, maker);
        }
    }

    private void FireRock(int index, Person p)
    {
        var fuel = KilnFuel(index, out int? savedAt);
        var camp = camps[index];
        var load = camp.Ore[0];
        var cut = fellings.LastOrDefault(f => f.Site == fuel.Tree && f.Tick <= fuel.StoredAt);
        // Until this point the worker knew only the color, even on a repeat visit.
        bool bead = workings[load.Sight.Site].Rich;
        var batch = new Smelt(p.Id, tick, load, fuel, cut, p.LastPotFiredAt, p.Smelting?.Lesson, bead)
        {
            CharcoalAt = savedAt
        };
        camps[index] = camp with
        {
            Ore = camp.Ore.Length == 1 ? default : camp.Ore.RemoveAt(0),
            LastSmelt = batch,
            Beads = camp.Beads + (bead ? 1 : 0)
        };
        string source = p.Smelting?.Lesson is { } lesson
            ? $"{people[lesson.TeacherId].Name} showed me at hour {lesson.Tick}."
            : $"I fired a pot at hour {p.LastPotFiredAt}.";
        string result = bead ? "A copper bead cooled in the ashes." : "Only ash and broken stone. No metal.";
        string heat = savedAt != null ? $"Used charcoal banked at hour {savedAt}." :
            camp.Workshop?.Kiln != null ? "Banked charcoal from the spare pole for another firing." :
            "Burned one spare pole for charcoal.";
        string place = camp.Workshop?.Kiln?.Flue is { } flue ? $"smelter fitted at hour {flue.Tick}" : "pit";
        string detail = $"{source} Spent an hour at the {place} with the rock {people[load.DiggerId].Name} " +
            $"brought at hour {load.DeliveredAt}. {result} {heat} {Origin(fuel)}";
        var action = bead ? Act.SmeltedCopper : Act.FailedSmelt;
        events.Add(new(tick, p.Id, action, detail) { CampSite = camp.Site, Tree = fuel.Tree, Smelt = batch });
        var skill = p.Smelting;
        if (bead && skill?.FirstBeadAt == null) skill = new(tick, skill?.Lesson);
        people[p.Id] = p with { Goal = new(action, detail, tick), Fatigue = p.Fatigue + 1, Smelting = skill };
    }

    private void TeachSmelting(int index, Person teacher, Person pupil, int bead)
    {
        var camp = camps[index];
        campWork.Add(index, camp.Shelter!);
        people[teacher.Id] = SetGoal(teacher with { Fatigue = teacher.Fatigue + 1 }, Act.TaughtSmelting,
            $"Spent an hour showing {pupil.Name} how I banked the charcoal at the pit for the bead at hour {bead}.",
            campSite: camp.Site);
        var lesson = new SmeltingLesson(teacher.Id, bead, tick);
        people[pupil.Id] = SetGoal(pupil with { Fatigue = pupil.Fatigue + 1, Smelting = new(Lesson: lesson) },
            Act.LearnedSmelting, $"{teacher.Name} spent an hour showing me the pit. I'll need fresh rock and a spare pole.",
            campSite: camp.Site);
    }
}
