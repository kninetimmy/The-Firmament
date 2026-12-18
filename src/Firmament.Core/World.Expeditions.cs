using System.Text.Json.Serialization;

namespace Firmament.Core;

// The mark is a place already walked, never a prediction about distant timber.
public record TimberExpedition(int Since, Cell From, Cell? ResumeAt = null, Provision? Food = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Offered { get; init; }
}

public sealed partial class World
{
    private const string SettingOut = "Timber expedition";
    private const string PackedTrail = "Packed trail food";
    private const string AteTrail = "Ate trail food";
    private const string MarkedTrail = "Marked timber trail";
    private const string TimberStop = "Timber stop";
    private const string ResumedTrail = "Resumed timber search";
    private const string EndedSearch = "Ended timber search";

    public static bool IsExpeditionEvent(string kind) => kind is SettingOut or PackedTrail or AteTrail or
        MarkedTrail or TimberStop or ResumedTrail or EndedSearch or TrailMeal or Fell or Supply;

    private Person StartExpedition(Person p, List<(int Id, int Patch)> packers, bool stocking = false)
    {
        var trip = new TimberExpedition(tick, p.At);
        var traveler = p with { Expedition = trip };
        if (stocking)
            Record(p, StockRun, $"The roof at ({p.At.X}, {p.At.Y}) still holds. I'll fetch a spare pole.", null, p.At);
        else
            Record(p, SettingOut, $"No wood left at ({p.At.X}, {p.At.Y}). I'll look for a stem beyond the bed.", null);
        // Leave any protected stores alone. Take a fresh surplus through
        // the ordinary harvest queue, with meals and earlier claims first.
        var spare = p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions > 1);
        if (spare != null)
        {
            packers.Add((p.Id, spare.PatchId));
            return traveler;
        }
        return SearchForTimber(traveler, trip);
    }

    private Person PackForTrail(Person p, TimberExpedition trip, Patch patch)
    {
        var food = new Provision(patch.Id, tick);
        return SetGoal(p with { Expedition = trip with { Food = food } }, PackedTrail,
            $"Picked a spare portion at {patch.Name} for the timber trail. Eat before hour {food.SpoilsAt}.", patch.Id);
    }

    private (Person Person, int? Claim) ContinueExpedition(Person p, TimberExpedition trip, int thirstCost)
    {
        if (p.Goal.Action == TrailMeal)
            return (MakeCamp(p with { Expedition = null }, timber: true), null);

        // One unprotected portion. Eat before it spoils or before taking a pole.
        if (trip.Food is { } food && (p.Hunger >= Hungry - 4 || tick + 1 >= food.SpoilsAt || CanCut(p, p.At)))
            return (EatTrailFood(p, trip, food), null);
        if (p.Hunger >= Hungry)
            return (EndSearch(p, "I'm out of provisions. I need to find food."), null);

        if (p.Thirst >= Thirsty || p.Fatigue >= Tired || p.Goal.Action == TimberStop && p.Fatigue > 1)
            return (BreakForWater(p, trip, thirstCost), null);

        // Only a meal won away from the old bed can lead to a move. MakeCamp
        // checks the remaining fruit and the known walk to water after harvest.
        if (trip.Food == null && p.Hunger >= Hungry / 2 && !Frontier.InVale(p.At) &&
            p.At.Distance(trip.From, Wraps) > MaxWaterWalk &&
            !(Frontier.HasSettlements(rules) && p.Base is { } home &&
                p.Sites?.Any(s => s.Site == home.Site && s.Roofed && !s.Ruins) == true) &&
            p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions > 1 &&
                !Frontier.InVale(patches[m.PatchId].Site)) is { } fruit &&
            Valley.ToWater(terrain, p, frontier) is { Distance: <= MaxWaterWalk })
            return (p, fruit.PatchId);

        return (SearchForTimber(p, trip), null);
    }

    private Person EatTrailFood(Person p, TimberExpedition trip, Provision food)
    {
        var fed = p with { Hunger = AfterMeal(p, false), Expedition = trip with { Food = null } };
        return SetGoal(fed, AteTrail,
            $"Ate the portion packed at hour {food.PackedAt}. Hunger fell from {p.Hunger} to {fed.Hunger}.",
            food.PatchId);
    }

    private Person BreakForWater(Person p, TimberExpedition trip, int thirstCost)
    {
        var bank = Valley.ToWater(terrain, p, frontier);
        if (bank == null) return EndSearch(p, "I know no way to fresh water from here.");
        if (trip.ResumeAt == null)
        {
            Record(p, MarkedTrail, $"I'll pick up the search at ({p.At.X}, {p.At.Y}) after a stop for water.", null);
            p = p with { Expedition = trip with { ResumeAt = p.At } };
        }
        if (p.Thirst >= Thirsty) return SeekWater(p, thirstCost);
        if (bank.Value.Distance > 0)
            return SetGoal(p with { At = bank.Value.Step }, "Seeking a timber stop",
                $"Too tired to search. Fresh water is {Steps(bank.Value.Distance)} along my trail.");
        if (Frontier.InVale(p.At)) return EndSearch(p, "I'm still in the Vale. I'll rest at familiar cover.");

        int fatigue = Math.Max(0, p.Fatigue - 1 - 8);
        return SetGoal(p with { Fatigue = fatigue }, TimberStop,
            $"Rested beside fresh water at ({p.At.X}, {p.At.Y}). Fatigue fell to {fatigue}. My trail is marked.",
            campSite: p.At);
    }

    private Person SearchForTimber(Person p, TimberExpedition trip)
    {
        if (trip.ResumeAt == p.At)
        {
            Record(p, ResumedTrail, $"Back at ({p.At.X}, {p.At.Y}). Picking up the timber search here.", null);
            trip = trip with { ResumeAt = null };
            p = p with { Expedition = trip };
        }
        if (CanCut(p, p.At)) return CutTimber(p);
        if (trip.ResumeAt is { } mark)
        {
            var walk = Valley.Route(terrain, p, mark, 0, Wraps)
                ?? throw new InvalidOperationException($"Missing timber trail for {p.Name}.");
            return SetGoal(p with { At = walk.Step }, "Retracing timber trail",
                $"Following my own tracks back to ({mark.X}, {mark.Y}).");
        }
        if (TimberStep(p) is not { } step) return EndSearch(p, "No open ground remains along my trail.");
        return SetGoal(p with { At = step }, SeekWood,
            $"Looking for a straight stem for the bed at ({trip.From.X}, {trip.From.Y}).");
    }

    private Person EndSearch(Person p, string reason)
    {
        if (p.Expedition is { Food: { } spare } trip) p = EatTrailFood(p, trip, spare);
        return SetGoal(p with { Expedition = null }, EndedSearch, reason);
    }
}
