namespace Firmament.Core;

public sealed partial class World
{
    private (Person Person, int? Claim) TravelTogether(Person p, Trek trek)
    {
        if (trek.Since == tick) return (p, null);
        var other = trek.PartnerId is int id ? people[id] : null;
        Person End(string why)
        {
            if (trek.Food is { } food)
            {
                if (tick >= food.SpoilsAt)
                    Record(p, Act.LostRation, $"The portion packed at hour {food.PackedAt} spoiled.",
                        food.PatchId, food.Crop?.Site, food.Crop);
                else
                {
                    p = p with { Hunger = AfterMeal(p, false) };
                    Record(p, Act.AteRation, $"Ate the portion packed at hour {food.PackedAt} before turning back.",
                        food.PatchId, food.Crop?.Site, food.Crop);
                }
            }
            return SetGoal(p with { Trek = null }, Act.AbandonedTrek,
                $"Left ({trek.From.X}, {trek.From.Y}) at hour {trek.Since}. {why} I'll stop looking for a new home.");
        }

        if (other != null && (other.Dead || other.Trek?.PartnerId != p.Id))
            return (End($"I lost my travelling companion, {other.Name}."), null);
        if (trek.Exploration == null && p.Goal.Code is Act.Ate or Act.Feed or Act.SurveyedSite &&
            p.Goal.PatchId is int patch)
        {
            // The scout competes for one meal. The companion observes the
            // result and must independently see surplus fruit and know water.
            if (p.Goal.Code == Act.SurveyedSite && other?.Goal.Code != Act.Ate)
                return (End("My companion couldn't secure a meal."), null);
            return (ChooseBase(p, patch, $"Spent an hour clearing a bed at ({p.At.X}, {p.At.Y}) " +
                $"after the journey from ({trek.From.X}, {trek.From.Y}) at hour {trek.Since}."), null);
        }
        if (other != null && other.At != p.At)
        {
            if (tick != trek.Since + 1 || p.At.Distance(other.At, Wraps) != 1)
                return (End("We lost sight of one another."), null);
            return (SetGoal(p with { At = trek.From }, Act.Travelled,
                $"Meeting {other.Name} at ({trek.From.X}, {trek.From.Y}) to set out together."), null);
        }

        // Both travellers use the same start-of-hour needs, even when the
        // follower plans first. They rest, eat and move as a single party.
        var self = people[p.Id];
        int thirst = Math.Max(self.Thirst, other?.Thirst ?? 0);
        int hunger = Math.Max(self.Hunger, other?.Hunger ?? 0);
        int fatigue = Math.Max(self.Fatigue, other?.Fatigue ?? 0);
        var land = frontier!;
        var water = land.Shore(p.At);
        if (rules.HasOutposts && WellAt(p.At)) water = (p.At, 'w');
        bool fresh = water is { } shore && Frontier.Fresh(shore.Code);
        if (fresh)
        {
            trek = trek with { LastWater = tick, Bank = water!.Value.Site };
            p = p with { Trek = trek };
        }
        // A ration taken from storage can be older than the other traveller's fruit.
        if (trek.Food is { } ration && (hunger >= 24 || tick + 1 >= ration.SpoilsAt ||
            trek.FromCamp && tick + 1 >= other?.Trek?.Food?.SpoilsAt ||
            (trek.Exploration is { } outing ? outing.TurnedAt != null : tick - trek.Since >= 12)))
        {
            if (tick >= ration.SpoilsAt) return (End("The food spoiled."), null);
            var fed = p with { Hunger = AfterMeal(p, false), Trek = trek with { Food = null } };
            string source = ration.Crop is { } crop ? $"the row sown at hour {crop.SownAt}" : patches[ration.PatchId].Name;
            return (SetGoal(fed, Act.AteRation, $"Ate my portion from {source}, packed at hour {ration.PackedAt}.",
                ration.PatchId, ration.Crop?.Site, ration.Crop), null);
        }
        if (fresh && thirst >= 12)
            return (SetGoal(p with { Thirst = 0 }, Act.Drank, trek.Exploration != null ?
                "Stopped for fresh water along my trail." : "Stopped for fresh water on the way to a new home."), null);
        if (rules.HasBranches && fresh && trek.WaterFrom == null)
        {
            var source = water!.Value.Site;
            return (SetGoal(p with { Trek = trek with { WaterFrom = source } }, Act.FilledSkin,
                $"Spent an hour filling a skin at ({source.X}, {source.Y}). One drink for the walk."), null);
        }
        if (rules.HasBranches && thirst >= Thirsty - 4 && trek.WaterFrom is { } carried)
            return (SetGoal(p with { Thirst = 0, Trek = trek with { WaterFrom = null } }, Act.Drank,
                $"Drank the water carried from ({carried.X}, {carried.Y}). My skin is empty."), null);
        if (trek.Exploration is { } trip) return ExploreOnFoot(p, trek, trip, fresh);
        // A solo builder can risk the work before claiming a meal on a dry bank.
        if (rules.HasOutposts && other == null && !fresh && trek.Food == null &&
            p.Lesson != null && !Frontier.InVale(p.At) && p.At.Distance(trek.From, Wraps) >= 10 &&
            p.Goal.Code != Act.DryWell && p.Fatigue < Tired && p.Hunger < Hungry - 4 &&
            tick - trek.Since < 46 && FruitInReach(p) is { Portions: >= 2 } && NewCampSite(p) &&
            WaterRoute(p) is not { Distance: <= MaxWaterWalk })
            return (DigWell(p), null);
        if (thirst >= Thirsty - 4) return (End("We need a known source of water."), null);
        if (hunger >= Hungry - 2 || ChildOf(p.Id, tick) is { Hunger: >= Hungry })
            return (End("There is no food left for the walk."), null);
        if (fresh && fatigue >= Tired) return (RestOnTrail(p), null);
        if (tick - trek.Since >= 48 || fatigue >= 2 * Tired)
            return (End("We've gone far enough without finding a suitable bed."), null);

        int distance = p.At.Distance(trek.From, Wraps);
        if (trek.Food == null && distance >= (other == null && !trek.FromCamp ? 6 : 10) &&
            !Frontier.InVale(p.At) && tick - trek.LastWater <= MaxWaterWalk)
        {
            var fruit = p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions >= 2);
            if (fruit != null && (!trek.FromCamp || (rules.HasOutposts ? RoadSite(p, trek) : NewCampSite(p))))
            {
                if (trek.LeaderId != p.Id)
                    return (SetGoal(p, Act.SurveyedSite, $"I can see {Portions(fruit.Portions)} at " +
                        $"{patches[fruit.PatchId].Name}. I'll check the bed while {other!.Name} tries for a meal.",
                        fruit.PatchId), null);
                Record(p, Act.RiverFruit, $"A promising bed at ({p.At.X}, {p.At.Y}), {Steps(distance)} from " +
                    $"where we packed. I'll try for a meal at {patches[fruit.PatchId].Name}.", fruit.PatchId);
                return (p, fruit.PatchId);
            }
        }

        Cell? next = TrekStep(p.At, trek);
        if (next == null) return (End("Water blocks every step."), null);
        var moving = p with { At = next.Value, Trek = trek with { Previous = p.At } };
        return (SetGoal(moving, Act.Travelled, "Looking for room near food and water" +
            (other == null ? "." : $" with {other.Name}.")), null);
    }

    private Person RestOnTrail(Person p) =>
        SetGoal(p with { Fatigue = Math.Max(0, p.Fatigue - 13) }, Act.RestedOnTrail,
            "Spent an hour resting beside fresh water.");

    private Cell? TrekStep(Cell here, Trek trek)
    {
        // Use a familiar bank as a starting point. The companion follows
        // the guide one step at a time and learns only the ground crossed.
        var guide = people[trek.LeaderId];
        bool followBank = trek.PartnerId != null || trek.FromCamp || trek.Exploration != null;
        if ((followBank || rules.HasBranches) && trek.LastWater == null &&
            (trek.Exploration != null || tick - trek.Since <= 8) &&
            WaterRoute(guide) is { Distance: > 0 } bank &&
            (trek.Exploration != null || bank.Distance <= 8))
            return bank.Step;
        // Continue outwards. When beside water the pair prefers a step
        // parallel to the bank. Only immediate neighbours are visible.
        var adjacent = Valley.Neighbors(here, Wraps);
        Cell? next = null;
        int best = int.MinValue;
        for (int i = 0; i < adjacent.Length; i++)
        {
            var at = adjacent[i];
            if (!Frontier.Contains(at, Wraps) || Frontier.Water(frontier!.Terrain(at)) || at == trek.Previous ||
                !guide.AllowsBridgeStep(here, at)) continue;
            int score = at.Distance(trek.From, Wraps) * 2 + (i == trek.Heading ? 1 : 0);
            if (trek.Exploration is { } trip)
            {
                // With a full skin, break away from a familiar bank. Once
                // beyond the old trail, keep fresh water close again.
                if (!Valley.Familiar(guide.Home, at) && guide.Trail?.Contains(at) != true)
                    score += trek.WaterFrom != null && (guide.Trail?.Length ?? 0) == trip.TrailAtDeparture ? 12 : 5;
            }
            else if (trek.FromCamp && guide.Trail?.Contains(at) != true) score += 3;
            if (followBank && trek.Bank is { } source)
            {
                if (trek.LastWater == tick && at.X != source.X && at.Y != source.Y) score += 6;
                // Round a bend using the last sighting, even if the next
                // reach of the stream is still hidden behind the corner.
                if (trek.LastWater < tick && at.Distance(source, Wraps) == 1) score += 6;
            }
            if (rules.HasStreetAccess) score -= Passage.Between(streets, guide, here, at).Cost;
            if (score <= best) continue;
            next = at;
            best = score;
        }
        return next;
    }
}
