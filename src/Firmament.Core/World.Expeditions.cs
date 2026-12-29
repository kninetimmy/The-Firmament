using System.Text.Json.Serialization;

namespace Firmament.Core;

// The mark is a place already walked, never a prediction about distant timber.
public record TimberExpedition(int Since, Cell From, Cell? ResumeAt = null, Provision? Food = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Offered { get; init; }

    // Only a builder leaving an apparently empty camp plans around its decay.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CampDecayHours { get; init; }
}

public sealed partial class World
{
    public static bool IsExpeditionEvent(Act kind) => kind is Act.SettingOut or Act.PackedTrail or Act.AteTrail or
        Act.MarkedTrail or Act.TimberStop or Act.ResumedTrail or Act.EndedSearch or Act.TrailMeal or Act.Fell or Act.Supply;

    private Person StartExpedition(Person p, List<(int Id, int Patch)> packers, Camp? stockCamp = null)
    {
        var trip = new TimberExpedition(tick, p.At);
        if (stockCamp != null)
        {
            if (rules.HasTimberReturn && !PeopleAt(p.At).Any(other => other.Id != p.Id && !other.Dead))
                trip = trip with { CampDecayHours = stockCamp.DecayHours };
            Record(p, Act.StockRun, $"The roof at ({p.At.X}, {p.At.Y}) still holds. I'll fetch a spare pole.", null, p.At);
        }
        else
            Record(p, Act.SettingOut, $"No wood left at ({p.At.X}, {p.At.Y}). I'll look for a stem beyond the bed.", null);

        var traveler = p with { Expedition = trip };
        // Leave any protected stores alone. Take a fresh surplus through
        // the ordinary harvest queue, with meals and earlier claims first.
        var spare = p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions > 1);
        if (spare != null)
        {
            packers.Add((p.Id, spare.PatchId));
            return traveler;
        }
        return SearchForTimber(traveler, trip, CanCut(traveler, traveler.At));
    }

    private Person PackForTrail(Person p, TimberExpedition trip, Patch patch)
    {
        var food = new Provision(patch.Id, tick);
        return SetGoal(p with { Expedition = trip with { Food = food } }, Act.PackedTrail,
            $"Picked a spare portion at {patch.Name} for the timber trail. Eat before hour {food.SpoilsAt}.", patch.Id);
    }

    private (Person Person, int? Claim) ContinueExpedition(Person p, TimberExpedition trip, int thirstCost, bool canCut)
    {
        if (p.Goal.Code == Act.TrailMeal)
            return (MakeCamp(p with { Expedition = null }, timber: true), null);

        // One unprotected portion. Eat before it spoils or before taking a pole.
        if (trip.Food is { } food && (p.Hunger >= Hungry - 4 || tick + 1 >= food.SpoilsAt || canCut))
            return (EatTrailFood(p, trip, food), null);
        if (p.Hunger >= Hungry)
            return (EndSearch(p, "I'm out of provisions. I need to find food."), null);

        if (p.Thirst >= Thirsty || p.Fatigue >= Tired || p.Goal.Code == Act.TimberStop && p.Fatigue > 1)
            return (BreakForWater(p, trip, thirstCost), null);

        if (trip.CampDecayHours is int decay && p.Base?.Site == trip.From && !canCut)
        {
            int away = tick - trip.Since;
            var walk = Valley.Route(terrain, p, trip.From, 0, Wraps)
                ?? throw new InvalidOperationException($"No known route back to {p.Name}'s camp.");
            // Allow an extra hour per step for detours, one to end the search and one to use the bed.
            if (decay - away <= 2 * walk.Distance + 2)
                return (EndSearch(p, $"I'll turn back. Nobody else was at ({trip.From.X}, {trip.From.Y}) " +
                    $"when I left {away} hours ago. The bed may last {decay} hours. " +
                    $"It's {Steps(walk.Distance)} back, plus stops for food and water.", trip.From), null);
        }

        // Only a meal won away from the old bed can lead to a move. MakeCamp
        // checks the remaining fruit and the known walk to water after harvest.
        if (trip.Food == null && p.Hunger >= Hungry / 2 && !Frontier.InVale(p.At) &&
            p.At.Distance(trip.From, Wraps) > MaxWaterWalk &&
            !(rules.HasSettlements && p.Base is { } home &&
                p.Sites?.Any(s => s.Site == home.Site && s.Roofed && !s.Ruins) == true) &&
            p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions > 1 &&
                !Frontier.InVale(patches[m.PatchId].Site)) is { } fruit &&
            WaterRoute(p) is { Distance: <= MaxWaterWalk })
            return (p, fruit.PatchId);

        var worker = SearchForTimber(p, trip, canCut);
        return (rules.HasTextiles ? WinterTimber(p, worker) : worker, null);
    }

    private Person EatTrailFood(Person p, TimberExpedition trip, Provision food)
    {
        var fed = p with { Hunger = AfterMeal(p, false), Expedition = trip with { Food = null } };
        return SetGoal(fed, Act.AteTrail,
            $"Ate the portion packed at hour {food.PackedAt}. Hunger fell from {p.Hunger} to {fed.Hunger}.",
            food.PatchId);
    }

    private Person BreakForWater(Person p, TimberExpedition trip, int thirstCost)
    {
        var bank = WaterRoute(p);
        if (bank == null) return EndSearch(p, "I know no way to fresh water from here.");
        if (trip.ResumeAt == null)
        {
            Record(p, Act.MarkedTrail, $"I'll pick up the search at ({p.At.X}, {p.At.Y}) after a stop for water.", null);
            p = p with { Expedition = trip with { ResumeAt = p.At } };
        }
        if (p.Thirst >= Thirsty) return SeekWater(p, thirstCost);
        if (bank.Value.Distance > 0)
        {
            var walker = p with { At = bank.Value.Step };
            return KeepsGoal(walker, Act.SeekTimberStop) ? walker : SetGoal(walker, Act.SeekTimberStop,
                $"Too tired to search. Fresh water is {Steps(bank.Value.Distance)} along my trail.");
        }
        if (Frontier.InVale(p.At)) return EndSearch(p, "I'm still in the Vale. I'll rest at familiar cover.");

        int fatigue = Math.Max(0, p.Fatigue - 1 - 8);
        return SetGoal(p with { Fatigue = fatigue }, Act.TimberStop,
            $"Rested beside fresh water at ({p.At.X}, {p.At.Y}). Fatigue fell to {fatigue}. My trail is marked.",
            campSite: p.At);
    }

    private Person SearchForTimber(Person p, TimberExpedition trip, bool canCut)
    {
        if (trip.ResumeAt == p.At)
        {
            Record(p, Act.ResumedTrail, $"Back at ({p.At.X}, {p.At.Y}). Picking up the timber search here.", null);
            trip = trip with { ResumeAt = null };
            p = p with { Expedition = trip };
        }
        if (canCut) return CutTimber(p);
        if (trip.ResumeAt is { } mark)
        {
            var walk = Valley.Route(terrain, p, mark, 0, Wraps)
                ?? throw new InvalidOperationException($"Missing timber trail for {p.Name}.");
            var walker = p with { At = walk.Step };
            return KeepsGoal(walker, Act.RetraceTimberTrail) ? walker : SetGoal(walker, Act.RetraceTimberTrail,
                $"Following my own tracks back to ({mark.X}, {mark.Y}).");
        }
        if (TimberStep(p) is not { } step) return EndSearch(p, "No open ground remains along my trail.");
        var seeker = p with { At = step };
        return KeepsGoal(seeker, Act.SeekWood) ? seeker : SetGoal(seeker, Act.SeekWood,
            $"Looking for a straight stem for the bed at ({trip.From.X}, {trip.From.Y}).");
    }

    private Person EndSearch(Person p, string reason, Cell? campSite = null)
    {
        if (p.Expedition is { Food: { } spare } trip) p = EatTrailFood(p, trip, spare);
        return SetGoal(p with { Expedition = null }, Act.EndedSearch, reason, campSite: campSite);
    }
}
