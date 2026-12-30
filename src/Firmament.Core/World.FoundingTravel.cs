namespace Firmament.Core;

public sealed partial class World
{
    // Every member reads the same start-of-hour party, even if the guide's
    // decision runs last. Arrive adds only the ground actually walked.
    private Person TravelToSettle(Person p, Trek trek, FoundingMarch march)
    {
        if (trek.Since == tick) return p with { At = trek.From };

        Person Leave(string reason)
        {
            if (march.Cart != null) LoseFoundingCart(p, march.Cart);
            if (trek.Food is { } food) p = FinishRation(p, food);
            return SetGoal(p with { Trek = null }, Act.Disbanded,
                $"We left ({trek.From.X}, {trek.From.Y}) at hour {trek.Since}. {reason}", campSite: trek.From);
        }

        var leader = people[trek.LeaderId];
        if (leader.Trek?.March is not { Guide: { } report, Adults: { } adults } || leader.Trek.Since != trek.Since)
            return Leave("Our guide is gone.");

        bool reserves = rules.HasFoundingReserves;
        int fatigue = 0, thirst = 0, hunger = 0, childHunger = 0;
        bool storm = false, feed = false, meal = false;
        foreach (int id in adults)
        {
            var other = people[id];
            if (other.Dead || other.At != p.At || other.Trek?.LeaderId != leader.Id ||
                other.Trek.March?.Step != march.Step || other.Trek.Since != trek.Since)
                return Leave("We lost a member of the party.");
            if (other.Trek.Food is { } food)
            {
                if (!reserves && tick >= food.SpoilsAt) return Leave("Our supplies spoiled.");
                if (reserves && FoundingMealDue(other, food)) meal = true;
            }
            fatigue = Math.Max(fatigue, other.Fatigue);
            thirst = Math.Max(thirst, other.Thirst);
            hunger = Math.Max(hunger, other.Hunger);
            storm |= other.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane;
            feed |= other.Goal.Code == Act.SavedShare;
            if (reserves && ChildOf(id, tick) is { } dependent)
                childHunger = Math.Max(childHunger, FoundingChildHunger(dependent));
        }
        if (reserves && trek.Food is { } spoiled && tick >= spoiled.SpoilsAt)
        {
            p = FinishRation(p, spoiled);
            trek = trek with { Food = null };
            p = p with { Trek = trek };
        }
        if (feed)
        {
            if (p.Goal.Code == Act.SavedShare && ChildOf(p.Id, tick) is { } child)
                return SetGoal(p, Act.Feed, Feeding(child), p.Goal.PatchId);
            return SetGoal(RestOnRoad(p), Act.MadeWaystation, "Waiting while the children eat.");
        }

        bool fresh = WellAt(p.At) || frontier!.Shore(p.At) is { } source && Frontier.Fresh(source.Code);
        if (reserves && meal && thirst < 85)
        {
            if (trek.Food is { } packed && FoundingMealDue(people[p.Id], packed))
                return EatFoundingRation(p, trek, packed);
            return SetGoal(RestOnRoad(p), Act.MadeWaystation, "Waiting while the party eats its rations.");
        }
        if (fresh && (thirst >= 16 || march.Drinks < 3))
            return SetGoal(p with { Thirst = 0, Trek = trek with { March = march with { Drinks = 3 } } },
                Act.Drank, "Drank together and filled three skins for the road.");
        if (thirst >= Thirsty - 4 && march.Drinks > 0)
            return SetGoal(p with { Thirst = 0, Trek = trek with { March = march with { Drinks = march.Drinks - 1 } } },
                Act.UsedSkin, $"Drank from a skin. {march.Drinks - 1} drinks remain.");
        if (!reserves && (thirst >= 85 || hunger >= 98)) return Leave("We must find supplies before we can go any farther.");
        if (!reserves && trek.Food is { } ration && hunger >= Hungry)
        {
            var (remaining, share, reserved) = DivideStoredMeal(p);
            return SetGoal(p with { Hunger = remaining, Trek = trek with { Food = null } },
                share ? Act.SavedShare : Act.AteRation, $"Ate the granary ration packed at hour {ration.PackedAt}.{reserved}",
                ration.PatchId, ration.Crop?.Site, ration.Crop);
        }

        Person? TryLand(Sighting patch)
        {
            if (!fresh || !ClaimFoundingSite(leader, trek, adults)) return null;
            if (trek.Food is { } packed) p = FinishRation(p, packed);
            return AdoptBase(p with { Trek = trek with { Food = null } }, patch.PatchId,
                $"I found fresh water and {Portions(patch.Portions)} after walking {Steps(march.Step)} " +
                $"with {leader.Name}'s party from ({trek.From.X}, {trek.From.Y}). We cleared a common bed.");
        }

        if (reserves)
        {
            // Clearing a bed here does not require another walking hour.
            if (Math.Max(hunger + 1, childHunger) >= Hungry + ShareSize && march.Step >= report.Course.Count &&
                (march.Step != report.Course.Count || LastHomeAt(p.At) < 0) &&
                p.At.Distance(trek.From, Wraps) >= DistantBank &&
                FruitInReach(p) is { } fruit && fruit.Portions >= FoundingLandingMeals(adults) &&
                TryLand(fruit) is { } landed) return landed;
            if (thirst >= 85 || hunger >= 99 ||
                FoundingMealDeadline(leader, report, adults, thirst, fatigue, hunger + 1, childHunger, storm))
                return Leave("We stopped looking for a bed to leave time to find a meal.");
        }
        if ((storm || fatigue >= Tired / 2) && RestAtWaystation(p) is { } rested) return rested;
        if (storm || fatigue >= Tired)
            return SetGoal(RestOnRoad(p), Act.MadeWaystation, storm ? "Waiting out the storm." : "Resting together.");
        Cell next;
        if (march.Step >= report.Course.Count)
        {
            if (march.Step == report.Course.Count && LastHomeAt(p.At) >= 0)
                return Leave("The proposed ground is a household plot. We cannot claim it.");
            if (FruitInReach(p) is { Portions: >= 2 } patch &&
                p.At.Distance(trek.From, Wraps) >= DistantBank)
            {
                if (TryLand(patch) is { } landed) return landed;
                if (!fresh && Arable(p.At) && march.DugAtStep != march.Step && RoadSite(leader, trek) &&
                    (!rules.HasWellLifecycle || CanTryDig(leader)))
                    return SetGoal(p with { Trek = trek with { March = march with { DugAtStep = march.Step } } },
                        Act.SurveyedSite, "There is food here. We'll stop while the guide tries for water.", patch.PatchId);
            }
            // The report led us to a bank, not a guaranteed plot. The guide
            // can scout farther using only adjacent ground and the last bend.
            if (march.Step == report.Course.Count)
                Record(p, Act.SurveyedSite, $"The bank reported at hour {report.ReportedAt} lacks food or open ground. " +
                    "We'll look farther along the water.", report.PatchId);
            if (fresh)
                trek = trek with { Bank = frontier!.Shore(p.At)?.Site ?? p.At, LastWater = tick };
            if (march.Step - report.Course.Count >= 48 || TrekStep(p.At, trek) is not { } step)
                return Leave("We couldn't find room and food together on this bank.");
            next = step;
        }
        else next = report.Course[march.Step];
        if (p.At.Distance(next, Wraps) != 1 || Frontier.Water(frontier!.Terrain(next)) &&
            (BridgeExit(p.At, next) is not { } landing || march.Step + 1 >= report.Course.Count ||
                report.Course[march.Step + 1] != landing))
            return Leave("The route is impassable.");
        var moving = trek with { Previous = p.At, March = march with { Step = march.Step + 1 } };
        if (ImprovedRoad(p.At)) p = p with { Fatigue = Math.Max(0, p.Fatigue - 1) };
        else if (march.Cart is { Horse: false }) p = p with { Fatigue = Math.Min(100, p.Fatigue + 1) };
        return SetGoal(p with { At = next, Trek = moving }, Act.Marching,
            march.Step >= report.Course.Count ? "Scouting beyond the reported bank." :
                $"Following the route that {people[report.ScoutId].Name} marked at hour {report.ReportedAt}.");
    }

    // Shared actions commit in resident order. The first arrival reserves
    // the ground for its party; a second party has to keep looking.
    private bool ClaimFoundingSite(Person leader, Trek trek, System.Collections.Immutable.ImmutableList<int> adults)
    {
        var at = leader.At;
        if (origins.TryGetValue(at, out var first)) return first.LeaderId == leader.Id;
        var arrival = new BranchOrigin(trek.From, trek.Since, tick, leader.Id, null) { Founders = adults };
        if (!RoadSite(leader, trek))
        {
            int index = CampIndex(at);
            if (index < 0 || campWork.ContainsKey(index) || camps[index] is not { Debris: { } ruin } camp ||
                !camp.IsRuin(tick) || ClaimedGround(at, -1) || fires.Any(f => f.OutAt > tick && FireSite(f) == at))
                return false;
            var bed = camp.Shelter!;
            int wood = bed.Branches + ruin.Pieces;
            if (wood + bed.Forks.Length < 4) return false;
            campWork.Add(index, bed with { Branches = wood });
            camps[index] = camp with
            {
                Debris = null,
                LastClearance = new(leader.Id, tick, ruin) { Party = arrival }
            };
            Record(leader, Act.ClearedRuin,
                $"Our party cleared the frame that fell at hour {ruin.Tick}. Recovered {Pieces(ruin.Pieces)} of timber. " +
                $"The first bed here dates to hour {camp.Founded}.", null, at);
        }
        origins.Add(at, arrival);
        return true;
    }

    private Person FinishRation(Person traveler, Provision food)
    {
        bool spoiled = tick >= food.SpoilsAt;
        Record(traveler, spoiled ? Act.LostRation : Act.AteRation,
            $"{(spoiled ? "Lost" : "Ate")} the last granary portion packed at hour {food.PackedAt}.",
            food.PatchId, food.Crop?.Site, food.Crop);
        return spoiled ? traveler : traveler with { Hunger = AfterMeal(traveler, false) };
    }

    private void FinishFounding(Person p, Trek trek)
    {
        if (trek.March?.Adults is { } adults)
        {
            Record(p, Act.FoundedTown, $"{adults.Count} adults settled together at ({p.At.X}, {p.At.Y}). " +
                $"We set out from ({trek.From.X}, {trek.From.Y}) at hour {trek.Since}.", p.Base!.PatchId, p.At);
        }
        if (ChildOf(p.Id, tick) is { } child) MoveFamilyPlot(p, child);
        if (trek.March?.Cart == null) people[p.Id] = p with { Trek = null };
    }
}
