using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record GoatHerd(int Count, int KeeperId, int PatchId, int FedAt, int GrewAt, int? MilkedAt)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasManure { get; init; }

    // Start a fresh breeding interval without changing the birth date on a pack goat's record.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ButcheredAt { get; init; }
}

public sealed record HorseMount(int TamedAt, int? PracticedAt = null, int? LearnedAt = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoatHerd? Herd { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HorseMount? Mount { get; init; }
}

public sealed partial class World
{
    private const int HerdFeedHours = 18;
    private const int HerdNeglectHours = 48;
    private const int HerdBreedHours = 72;
    private const int HerdCapacity = 4;
    private const int MilkHours = 24;

    private static void ValidateHerdMeat(Snapshot state)
    {
        foreach (var camp in state.CampRows ?? [])
            if (camp?.Herd is { ButcheredAt: int taken } herd &&
                (!state.Level.HasTownCenters || herd.Count is < 2 or >= HerdCapacity ||
                    taken < herd.GrewAt || taken <= camp.Founded || taken > camp.LastUsed || taken > state.Tick ||
                    herd.FedAt > state.Tick || taken - herd.FedAt >= HerdFeedHours ||
                    herd.MilkedAt is not int milked || milked > state.Tick || taken - milked >= MilkHours / 2))
                throw new InvalidDataException($"Invalid herd meal at {BoatPoint(camp.Site)} at hour {state.Tick}.");
    }

    private void TendHerds()
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Herd is not { } herd) continue;
            var keeper = people[herd.KeeperId];
            int unfed = tick - herd.FedAt;
            bool ruin = camp.IsRuin(tick);
            if (ruin || unfed >= HerdNeglectHours)
            {
                string reason = ruin ? "The camp fell to ruin." : $"No one fed the herd for {unfed} hours.";
                string loss = herd.Count == 1 ? "Lost the last goat." : $"Lost the herd of {herd.Count} goats.";
                Record(keeper, Act.LostHerd, $"{reason} {loss}", herd.PatchId, camp.Site);
                camps[i] = camp with { Herd = null };
            }
            else if (herd.Count is >= 2 and < HerdCapacity &&
                tick - (herd.ButcheredAt ?? herd.GrewAt) >= HerdBreedHours && unfed < HerdFeedHours)
            {
                Record(keeper, Act.KidBorn,
                    $"The pair was kept fed. A kid joined the herd, now {herd.Count + 1} goats.", herd.PatchId, camp.Site);
                camps[i] = camp with { Herd = herd with { Count = herd.Count + 1, GrewAt = tick, ButcheredAt = null } };
            }
        }
    }

    private bool FreeWithAnimals(Person p) => Adult(p, tick) &&
        p.Provision is not { StoredAt: null } && p.TimberFrom == null && p.Ember == null &&
        p.Expedition == null && p.Trip is not { EndedAt: null };

    private Decision? AnimalDecision(Person p)
    {
        if (!FreeWithAnimals(p) || p.Fatigue >= Tired || p.Thirst >= Thirsty)
            return null;

        if (p.Base?.Site == p.At)
        {
            int index = CampIndex(p.At);
            var camp = camps[index];
            if (!camp.IsRuin(tick) && !campWork.ContainsKey(index))
            {
                if (camp.Herd is { } herd && tick - herd.FedAt >= HerdFeedHours)
                    return () => (FeedHerd(p, index, camp, herd), null);
                if (camp.Herd is not { Count: >= 2 } && Grazing(p.At, horse: false))
                    return () => (CatchGoat(p, index, camp), null);
            }
        }

        if (ChildOf(p.Id, tick) != null) return null;
        if (p.Mount is { LearnedAt: null } mount)
            return () => (PracticeRiding(p, mount), null);
        if (p.Mount == null && Grazing(p.At, horse: true))
            return () => (TameHorse(p), null);
        return null;
    }

    private Person CatchGoat(Person p, int index, Camp camp)
    {
        if (!TakeWild(p.At, horse: false)) return p;
        campWork.Add(index, camp.Shelter!);
        int patch = p.Base!.PatchId;
        var herd = camp.Herd is { } first ? first with { Count = 2, GrewAt = tick } :
            new GoatHerd(1, p.Id, patch, tick, tick, null);
        camps[index] = camp with { Herd = herd };
        string reason = herd.Count == 1 ? "Caught a wild doe and penned her at camp." : "Caught a wild buck to keep with the doe.";
        return SetGoal(p with { Fatigue = p.Fatigue + 3 }, Act.CaughtGoat, reason, herd.PatchId, camp.Site);
    }

    private Person FeedHerd(Person p, int index, Camp camp, GoatHerd herd)
    {
        // Keep the last portion for people, including anyone who already asked for it this hour.
        var stock = camp.Reserve;
        int own = stock is { Length: > 1 } ? Array.FindIndex(stock, s => s.GathererId == p.Id) : -1;
        var fodder = own < 0 ? null : stock![own];
        if (fodder == null && !biosphere!.Browse(camp.Site, herd.Count))
            return SetGoal(p, Act.NoBrowse, "I couldn't find enough browse for the goats.", campSite: camp.Site);
        campWork.Add(index, camp.Shelter!);
        if (own >= 0) camp = camp with { Reserve = [.. stock![..own], .. stock[(own + 1)..]] };
        camps[index] = camp with { Herd = herd with { KeeperId = p.Id, FedAt = tick, HasManure = rules.HasFertility } };
        string reason = fodder == null ? "Spent an hour cutting and carrying browse for the goats." :
            fodder.Food.Crop is { } crop
                ? $"Fed the goats a portion from the row sown at hour {crop.SownAt}, stored at hour {crop.StoredAt}."
                : $"Fed the goats my spare portion from {patches[fodder.Food.PatchId].Name}, stocked at hour {fodder.DepositedAt}.";
        if (fodder?.GoatPack != null) reason += " The buck carried it here.";
        return SetGoal(p with { Fatigue = p.Fatigue + (fodder == null ? 4 : 1) },
            Act.FedHerd, reason, fodder?.Food.PatchId ?? herd.PatchId, camp.Site, fodder?.Food.Crop);
    }

    private Decision? HuntDecision(Person p)
    {
        if (!FreeWithAnimals(p)) return null;
        if (p.Base?.Site == p.At)
        {
            int index = CampIndex(p.At);
            var camp = camps[index];
            if (!camp.IsRuin(tick) && !campWork.ContainsKey(index) && camp.Herd is { } herd &&
                tick - herd.FedAt < HerdFeedHours)
            {
                if (herd.MilkedAt == null || tick - herd.MilkedAt >= (herd.Count >= 3 ? MilkHours / 2 : MilkHours))
                    return () =>
                    {
                        campWork.Add(index, camp.Shelter!);
                        camps[index] = camp with { Herd = herd with { MilkedAt = tick } };
                        return (AnimalMeal(p, Act.HerdMeal, "Milked one portion from the camp goats.", herd.PatchId, camp.Site), null);
                    };
                // A caravan calls this before checking home stores. Finish the trip first.
                if (rules.HasTownCenters && p.Trek == null && herd.Count > 2 && p.Provision == null && FruitInReach(p) == null &&
                    (p.Hunger >= Hungry || ChildOf(p.Id, tick + 1) is { Hunger: >= Hungry }))
                    return () => (ButcherGoat(p, index, camp, herd), null);
            }
        }

        if (p.Hunger == 100 || p.Thirst >= Thirsty || p.Memory.Any(m => m.Tick == tick && m.Portions > 0))
            return null;
        if (p.Goal.Code == Act.Stalk && p.Goal.Since == tick - 1)
            return () => (FinishHunt(p), null);
        if (p.Fatigue >= 2 * Tired || p.Goal.Code == Act.MissedHunt && p.Goal.Since == tick - 1 ||
            !Grazing(p.At, horse: false))
            return null;

        return () => (SetGoal(p with { Fatigue = p.Fatigue + 2 }, Act.Stalk,
            $"Spent an hour stalking a wild goat at ({p.At.X}, {p.At.Y})."), null);
    }

    private Person ButcherGoat(Person p, int index, Camp camp, GoatHerd herd)
    {
        campWork.Add(index, camp.Shelter!);
        int remaining = herd.Count - 1;
        camps[index] = camp with { Herd = herd with { Count = remaining, ButcheredAt = tick } };
        return AnimalMeal(p, Act.ButcheredGoat,
            $"No stored portion for us and no fruit in reach. The goats were milked at hour {herd.MilkedAt}. " +
            $"A kid joined the herd at hour {herd.GrewAt}. {people[herd.KeeperId].Name} fed the herd at hour {herd.FedAt}. " +
            $"I butchered one of {herd.Count} goats for one portion of meat. We kept {remaining}, including the breeding pair.",
            herd.PatchId, camp.Site);
    }

    private Person FinishHunt(Person p)
    {
        p = p with { Fatigue = Math.Min(100, p.Fatigue + 3) };
        string site = $"({p.At.X}, {p.At.Y})";
        if (tick % 24 == 0 || !Grazing(p.At, horse: false))
            return SetGoal(p, Act.MissedHunt, $"The goat at {site} was gone before I could catch it.");
        if (frontier!.Sample(p.At.X, p.At.Y, unchecked(300 + tick + DecisionKey(p))) % 4 == 0)
            return SetGoal(p, Act.MissedHunt, $"The goat at {site} broke away. Two hours spent and nothing to eat.");
        if (!TakeWild(p.At, horse: false))
            return SetGoal(p, Act.MissedHunt, $"The goat at {site} was taken before I reached it.");
        return AnimalMeal(p, Act.Hunted, $"Caught a wild goat at {site} for one portion of meat.");
    }

    private Person AnimalMeal(Person p, Act action, string detail, int? patch = null, Cell? campSite = null)
    {
        var (hunger, share, reserved) = DivideStoredMeal(p);
        var fed = SetGoal(p with { Hunger = hunger }, action,
            $"{detail}{reserved} Hunger fell from {p.Hunger} to {hunger}.", patch, campSite);
        return share ? fed with { Goal = fed.Goal with { MealPartnerId = ChildOf(p.Id, tick + 1)!.Id } } : fed;
    }

    private static bool HasAnimalShare(Person p) =>
        p.Goal.Code is Act.Hunted or Act.HerdMeal or Act.ButcheredGoat && p.Goal.MealPartnerId != null;

    private Person TameHorse(Person p)
    {
        if (!TakeWild(p.At, horse: true)) return p;
        return SetGoal(p with { Mount = new(tick), Fatigue = p.Fatigue + 3 }, Act.TamedHorse,
            $"Spent an hour catching and calming a wild horse at ({p.At.X}, {p.At.Y}).");
    }

    private Person PracticeRiding(Person p, HorseMount mount)
    {
        bool tried = mount.PracticedAt != null;
        mount = tried ? mount with { LearnedAt = tick } : mount with { PracticedAt = tick };
        return SetGoal(p with { Mount = mount, Fatigue = p.Fatigue + 2 }, tried ? Act.LearnedRiding : Act.RidingPractice,
            tried ? "Practiced again and stayed mounted. I can ride to familiar food now." :
                "Tried mounting the horse. It sidestepped, and I ended up back on the ground.");
    }

    private Person Ride(Person walker, Cell target)
    {
        if (walker.Mount?.LearnedAt == null || !FreeWithAnimals(walker) ||
            ChildOf(walker.Id, tick) != null || Frontier.Water(frontier!.Terrain(walker.At)) ||
            Valley.Route(terrain, walker, target, 1, Wraps) is not { Distance: > 0 } next ||
            Frontier.Water(frontier.Terrain(next.Step))) return walker;

        var from = people[walker.Id].At;
        // Do not skip the narrow part of a ride or the cost of crossing a plot.
        if (rules.HasStreetAccess && (Passage.Between(streets, walker, from, walker.At).Extra > 0 ||
            Passage.Between(streets, walker, walker.At, next.Step).Extra > 0)) return walker;
        Record(walker, Act.Rode,
            $"Rode from ({from.X}, {from.Y}) via ({walker.At.X}, {walker.At.Y}) to ({next.Step.X}, {next.Step.Y}) " +
            "on known ground toward food, covering two steps this hour.", walker.Goal.PatchId);
        return walker with { At = next.Step };
    }
}
