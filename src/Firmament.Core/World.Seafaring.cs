using System.Text.Json.Serialization;

namespace Firmament.Core;

// A straight bearing can be retraced without treating any sea cell as a footpath.
// Both sailors carry the same manifest. Only a trained navigator can sow the extra portion.
public sealed record SeaCrossing(int Since, int LeaderId, int MateId, Cell Launch, int Heading,
    Cell WaterFrom, Provision Food, int Drinks = 0, bool Ate = false, bool Returning = false,
    int? LandedAt = null, bool Damaged = false)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OceanRig { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? SupplyShore { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HullCaulking? Caulking { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SeaCrossing? Crossing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? BirthHome { get; init; }
}

public sealed partial class World
{
    private const int ShipWorkHours = 4;
    private readonly Dictionary<int, Cell> invitations = [];

    private void ArrangeCrossings(Person?[] partners)
    {
        invitations.Clear();
        catchesThisHour.Clear();
        bool Ready(Person p) => p.Goal.Since != tick && partners[p.Id] == null && Adult(p, tick) &&
            p.Provision == null && p.TimberFrom == null && p.Ember == null &&
            p.Hunger < 30 && p.Fatigue < 16 && HasSpareHour(p) && ChildOf(p.Id, tick) == null &&
            p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane);

        // Capture the crew only after a navigator finds a launch. Capturing
        // loop variables would allocate even for people who cannot sail.
        List<int> nearby = [];
        var land = frontier!;
        bool Ocean(Cell c) => Frontier.Contains(c, Wraps) && land.Terrain(c) is 'o' or 'O';
        (Person? Mate, int Heading) FindMate(Person p, Cell[] adjacent, int first)
        {
            FindNearby(p.At, nearby);
            foreach (int id in nearby)
            {
                var q = people[id];
                if (q.Id != p.Id && Ready(q) && Recall(p, q.Id)?.Refused != true && Recall(q, p.Id)?.Refused != true &&
                    (q.Pressure != null || q.Road != null || q.Detour > 0 || q.Pursuit!.WillTry(Ambition.Explore) ||
                        q.Pursuit.WillTry(Ambition.Build)))
                {
                    int heading = first;
                    while (rules.HasCrossingMemory && heading >= 0 &&
                        (AvoidsPassage(p, p.At, heading) || AvoidsPassage(q, p.At, heading)))
                        heading = Array.FindIndex(adjacent, heading + 1, Ocean);
                    if (heading >= 0) return (q, heading);
                }
            }
            return (null, -1);
        }

        bool ThirdAdultAtLaunch(Person p, Person mate) => PeopleAt(p.At).Any(q =>
            q.Id != p.Id && q.Id != mate.Id && !q.Dead && Adult(q, tick));

        Span<int> visible = stackalloc int[5];
        foreach (int sailor in Residents.Living)
        {
            var p = people[sailor];
            if (p.Seamanship < 2 || !Ready(p) || Frontier.Water(land.Terrain(p.At))) continue;
            var adjacent = Valley.Neighbors(p.At, Wraps);
            int first = Array.FindIndex(adjacent, Ocean);
            if (first < 0 || LaunchWater(p.At) is not Cell source) continue;
            if (rules.HasSeaRoutes && ArrangeSupplyShip(p, source, Ready)) continue;

            // Only people in sight count. The extra hands must be willing to
            // leave independently of the navigator's memory of competition.
            var (mate, heading) = FindMate(p, adjacent, first);
            if (mate == null) continue;
            var pressure = p.Pressure ?? mate.Pressure;
            string why;
            if (pressure != null && tick - pressure.Since < ReconsiderDays * 24)
                why = $"At hour {pressure.Since} one of us saw {NeighborsSeen(pressure.Witnesses)} competing for food.";
            else if (p.NoPlotAt is int blocked && tick - blocked < ReconsiderDays * 24)
                why = $"There was no room for a child here at hour {blocked}.";
            else if (ThirdAdultAtLaunch(p, mate))
                why = "Three adults share this one place on the shore.";
            else if (p.Base?.Site == p.At && mate.Base?.Site == p.At &&
                VisiblePatches(p.At, visible).Length == 1)
                why = "The two of us share one bed and a single patch of food on this shore.";
            else continue;

            Patch? fruit = null;
            foreach (int id in VisiblePatches(p.At, visible))
                if (patches[id].Portions > (fruit?.Portions ?? 3)) fruit = patches[id];
            if (fruit == null || LocalHull(p, mate) == null &&
                (!BoatMaterialAt(p.At) || !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours)))
                continue;
            if (mate.At != p.At)
            {
                // The invitation costs both hands an hour. Supplies and
                // consent are checked again when they meet at the launch.
                people[p.Id] = SetGoal(p, Act.SharedChart, $"{why} Asked {mate.Name} to join me at {BoatPoint(p.At)}.");
                invitations[mate.Id] = p.At;
                people[mate.Id] = SetGoal(mate, Act.SharedChart,
                    $"Walked over to {p.Name} to discuss the crossing at {BoatPoint(p.At)}.");
                continue;
            }

            // Reserve the crew's hour, not the harvest. A hungry neighbour
            // may still win a meal and leave too little to go to sea.
            var ship = new SeaCrossing(tick, p.Id, mate.Id, p.At, heading, source, new(fruit.Id, tick));
            Person Join(Person sailor, Person other) => BoatGoal(sailor with { Crossing = ship },
                Act.PlannedCrossing, $"{why} {other.Name} and I will try the salt water at {BoatPoint(adjacent[heading])} " +
                $"if we can pack three portions at {fruit.Name}.", p.At, patchId: fruit.Id);
            people[p.Id] = Join(p, mate);
            people[mate.Id] = Join(mate, p);
        }
    }

    private static Person? LocalHull(Person leader, Person mate) =>
        leader.Boat is { WorkLeft: 0 } first && first.Launch == leader.At ? leader :
        mate.Boat is { WorkLeft: 0 } second && second.Launch == mate.At ? mate : null;

    private void FinishCrossings()
    {
        foreach (int id in Residents.Living)
        {
            var p = people[id];
            if (p.Crossing == null && p.Cargo is { } cargo) UnloadSupplyShip(p, cargo);
            if (p.Crossing is not { } ship || p.Id != ship.LeaderId) continue;
            if (ship.Since != tick)
            {
                if (p.Goal.Code == Act.CheckedCargo && p.Goal.Since == tick) LoadSupplyShip(p);
                continue;
            }
            var mate = people[ship.MateId];
            if (rules.HasPortYards && ship.SupplyShore is { } source)
            {
                LaunchFreighter(p, mate, ship, source);
                continue;
            }
            var hull = LocalHull(p, mate);
            var fruit = patches[ship.Food.PatchId];
            int meals = ship.SupplyShore == null ? 3 : 2;
            string? timber = null;
            if (fruit.Portions <= meals || hull == null && !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours) ||
                ship.SupplyShore != null && (timber = HoldTimber(p.At)) == null)
            {
                string reason = fruit.Portions <= meals ? "Not enough fruit left after meal claims." :
                    ship.SupplyShore != null ? "Not enough wood for the hull and hold." : "The shore wood is gone.";
                Person Stay(Person q) => BoatGoal(Remember(q, fruit) with { Crossing = null },
                    Act.FailedCrossing, reason, p.At, patchId: fruit.Id);
                people[p.Id] = Stay(p);
                people[mate.Id] = Stay(mate);
                continue;
            }

            patches[fruit.Id] = fruit = fruit with { Portions = fruit.Portions - meals };
            if (hull == null) BoatMaterials[p.At] = tick;
            string material = hull == null ? "Gathered wood on this shore." : $"Dismantled {hull.Name}'s boat at this launch.";
            Person Pack(Person q) => Remember(q, fruit) with
            {
                Boat = q.Id == hull?.Id ? null : q.Boat,
                Pressure = null,
                LastTrekAt = tick
            };
            string stores = timber != null ? $"Packed two crew meals from {fruit.Name}." :
                KnowsSowing(p) ? $"Packed three portions from {fruit.Name}: two meals and seed." :
                $"Packed three portions from {fruit.Name}. We'll need to find fruit on the far shore.";
            people[p.Id] = BoatGoal(Pack(p), Act.TriedSkill, $"{material} {stores} Left {Portions(fruit.Portions)}.",
                hull == null ? p.At : null, patchId: fruit.Id);
            if (timber != null)
                Record(p, Act.FramedHold, $"{timber} We need {HoldWorkHours} extra hours for a hold of {HoldCapacity} portions.",
                    null, p.At);
            people[mate.Id] = Pack(mate);
            if (rules.HasOceanPassages && p.Seamanship >= 3 && (p.Lesson != null || mate.Lesson != null))
                FitCasks(people[p.Id], people[mate.Id], ship);
        }
    }

    private (Person Person, int? Claim) TravelBySea(Person p)
    {
        var ship = p.Crossing!;
        var other = people[ship.LeaderId == p.Id ? ship.MateId : ship.LeaderId];
        bool together = !other.Dead && other.At == p.At && other.Crossing == ship;
        bool storm = p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane;
        if (p.At == ship.Launch)
        {
            if (!together || storm)
                return (BoatGoal(p with { Crossing = null }, Act.FailedCrossing,
                    storm ? "The weather stopped the launch." : "I lost my shipmate before launch.", p.At), null);
            return (BuildShip(p, ship), null);
        }

        if (!ship.Returning)
        {
            if (!together) return (TurnShip(p, ship, $"I lost my shipmate, {other.Name}."), null);
            if (storm && (!ship.OceanRig || p.LocalWeather == WeatherKind.Hurricane))
            {
                if (p.LocalWeather == WeatherKind.Hurricane ||
                    frontier!.Sample(p.At.X, p.At.Y, unchecked(820 + tick)) < 64)
                {
                    ship = ship with { Damaged = true };
                    Record(p, Act.Shipwreck, $"{p.LocalWeather} tore away the sail. We can still paddle the hull back.", null);
                }
                return (TurnShip(p, ship, $"{p.LocalWeather} on this coast."), null);
            }
            if (ship.LandedAt != null)
                return (ship.SupplyShore != null ? InspectSupplyShore(p, ship) : InspectShore(p, ship), null);
        }

        if (ship.Returning && together && ship.SupplyShore != null && DrySeaCargo(p, ship, other) is { } drying)
            return (drying, null);

        // Read the same start-of-hour needs for both watches, not the first
        // sailor's updated plan. Every stop delays the entire ship.
        var self = people[p.Id];
        int thirst = Math.Max(self.Thirst, together ? other.Thirst : 0);
        int hunger = Math.Max(self.Hunger, together ? other.Hunger : 0);
        int fatigue = Math.Max(self.Fatigue, together ? other.Fatigue : 0);
        if (thirst >= Thirsty - 6 && ship.Drinks > 0)
            return (BoatGoal(p with { Thirst = 0, Crossing = ship with { Drinks = ship.Drinks - 1 } },
                Act.SeaDrink, $"Drank water loaded at {BoatPoint(ship.WaterFrom)}. {ship.Drinks - 1} drinks left each.", p.At), null);
        if (!ship.Ate && hunger >= Hungry - 1 && tick < ship.Food.SpoilsAt)
            return (SeaMeal(p, ship), null);
        if (ship.OceanRig && ship.Ate && hunger >= Hungry - 6 && FishAtSea(p, ship) is { } catchMeal)
            return (catchMeal, null);
        if (ship.OceanRig && storm)
            return (SetGoal(p with { Fatigue = Math.Max(0, p.Fatigue - 8) }, Act.FurledSail,
                $"Holding position at {BoatPoint(p.At)} until the storm passes."), null);
        if (fatigue >= Tired)
            return (BoatGoal(p with { Fatigue = Math.Max(0, p.Fatigue - 13) }, Act.CrewRest,
                "Stopped for an hour to rest.", p.At), null);

        int distance = p.At.Distance(ship.Launch, Wraps);
        int bearing = ship.Returning ? (ship.Heading + 2) % 4 : ship.Heading;
        var next = Valley.Neighbors(p.At, Wraps)[bearing];
        if (next == ship.Launch)
        {
            if (rules.HasPortWatch && ship.SupplyShore != null)
            {
                int index = CampIndex(next);
                if (camps[index].SupplyRun == ship.Since) camps[index] = camps[index] with { SupplyRun = null };
            }
            string outcome = ship.SupplyShore == null ? "No new home this time." : "The supply voyage is over.";
            if (rules.HasCrossingMemory && ship.SupplyShore == null)
            {
                p = RememberFailedPassage(p, ship);
                outcome += $" I'll wait a year before trying to settle along the bearing through {BoatPoint(p.At)} again.";
            }
            return (BoatGoal(p with { Crossing = null, At = next }, Act.ReturnedShip,
                $"Back at {BoatPoint(next)} after {tick - ship.Since} hours. {outcome}", next), null);
        }

        if (!Frontier.Contains(next, Wraps)) return (TurnShip(p, ship, "No navigable water ahead."), null);
        char terrainAhead = frontier!.Terrain(next);
        if (!ship.Returning)
        {
            // Allow time for meals, rest and a survey as well as the return.
            int hours = distance + distance / 6 + 6;
            if (ship.OceanRig ? MustReturn(ship, distance, hunger, thirst) :
                thirst + hours * HourlyThirst('o') >= Thirsty + ship.Drinks * (Thirsty - 6) ||
                hunger + hours >= (ship.Ate ? MealSize : Hungry + MealSize) || tick + hours >= ship.Food.SpoilsAt)
                return (TurnShip(p, ship, "We need the remaining stores for the journey home."), null);
            if (terrainAhead is not ('o' or 'O'))
            {
                if (Frontier.Water(terrainAhead) || distance < 6)
                    return (TurnShip(p, ship, "The channel ends without a distant shore."), null);
                if (!ship.Ate) return (SeaMeal(p, ship), null);
                Record(p, Act.SightedLand, $"Saw {Frontier.Name(terrainAhead)} at {BoatPoint(next)}.", null);
                return (BoatGoal(p with { At = next, Crossing = ship with { LandedAt = tick } }, Act.MadeLandfall,
                    $"Stepped ashore at {BoatPoint(next)} after {Steps(distance)} at sea. We need water and a bed.", next), null);
            }
        }
        string course = ship.Returning ? "back along our course" : "away from the launch";
        if (ship.OceanRig) next = SailReach(ship, bearing, next);
        if (ship.Damaged)
            return (BoatGoal(p with { At = next, Fatigue = Math.Min(100, p.Fatigue + 1) }, Act.Sailed,
                $"Paddled the damaged hull to {BoatPoint(next)}.", next), null);
        return (BoatGoal(p with { At = next }, Act.Sailed, $"Sailed {course} to {BoatPoint(next)}.", next), null);
    }

    private Person BuildShip(Person p, SeaCrossing ship)
    {
        int work = tick - ship.Since;
        if (work == 0) return p;
        if (work == 1)
        {
            var dried = ship.Food with { DriedAt = tick };
            return BoatGoal(p with { Crossing = ship with { Food = dried } }, Act.PreservedFood,
                $"Dried our fruit. It will keep until hour {dried.SpoilsAt}.", p.At, patchId: dried.PatchId);
        }
        int fitting = ShipWorkHours + (ship.SupplyShore != null && !rules.HasPortYards ? HoldWorkHours : 0);
        if (rules.HasHullCaulking && ship.Caulking != null) fitting--;
        if (work <= fitting)
        {
            bool done = work == fitting;
            return BoatGoal(p with { Fatigue = p.Fatigue + 2 }, done ? Act.BuiltShip : Act.TriedSkill,
                done ? "Stepped the mast and rigged the sail on the lashed hull." :
                    "Spent an hour binding the hull and fitting the crosspieces.", done ? p.At : null);
        }
        if (rules.HasWellLifecycle && LaunchWater(p.At) != ship.WaterFrom)
            return BoatGoal(p with { Crossing = null }, Act.FailedCrossing,
                $"We can't provision the ship. The watering place at {BoatPoint(ship.WaterFrom)} is dry.", p.At);
        if (ship.OceanRig && work <= fitting + CaskHours)
        {
            int drinks = (work - fitting) * CaskLoad;
            return BoatGoal(p with { Thirst = 0, Crossing = ship with { Drinks = drinks } }, Act.FilledCasks,
                $"Filled another cask apiece at {BoatPoint(ship.WaterFrom)}. {drinks} drinks each aboard.", p.At);
        }
        var first = Valley.Neighbors(p.At, Wraps)[ship.Heading];
        if (rules.HasPortWatch && ship.SupplyShore != null && p.Id == ship.LeaderId)
        {
            int index = CampIndex(ship.Launch);
            camps[index] = camps[index] with { SupplyRun = ship.Since };
            Record(p, Act.RequestedUpkeep,
                $"Marked our departure on the chart at {BoatPoint(ship.Launch)}. We packed at hour {ship.Since}. " +
                "Please keep the landing clear for our return.", null, ship.Launch);
        }
        if (p.Mount != null)
            Record(p, Act.LostHorse, $"Left my horse ashore at {BoatPoint(ship.Launch)} before boarding.", null);
        int aboard = ship.OceanRig ? ship.Drinks : 4;
        string stores = ship.OceanRig ? $"Stowed {aboard} drinks each in casks" : "Drank and filled four skins each";
        return BoatGoal(p with { At = first, Thirst = 0, Mount = null, Crossing = ship with { Drinks = aboard } }, Act.BoardedShip,
            $"{stores} at {BoatPoint(ship.WaterFrom)}. Set out from {BoatPoint(ship.Launch)}.", first);
    }

    private Person SeaMeal(Person p, SeaCrossing ship) =>
        BoatGoal(p with { Hunger = AfterMeal(p, false), Crossing = ship with { Ate = true } }, Act.SeaMeal,
            $"Ate my portion dried at hour {ship.Food.DriedAt}." +
            (ship.SupplyShore == null && KnowsSowing(people[ship.LeaderId]) ? " One portion left for seed." : ""),
            p.At, patchId: ship.Food.PatchId);

    private Person TurnShip(Person p, SeaCrossing ship, string reason) =>
        BoatGoal(p with { Crossing = ship with { Returning = true } }, Act.TurnedShip,
            $"{reason} Retracing the bearing to {BoatPoint(ship.Launch)}.", p.At);

    private Person InspectShore(Person p, SeaCrossing ship)
    {
        if (rules.HasTownCenters && IsFarmland(p.At))
            return TurnShip(p, ship, "Someone is farming the landing. There's no room for a bed here.");
        bool leader = p.Id == ship.LeaderId;
        int hours = tick - ship.LandedAt!.Value;
        if (hours == 1)
        {
            if (leader && FreshAtLaunch(p.At) == null && !WellAt(p.At) &&
                (!rules.HasWellLifecycle || CanTryDig(p))) return DigWell(p);
            return BoatGoal(p, Act.SurveyedSite, $"Checked the ground around {BoatPoint(p.At)} for a bed.", p.At);
        }
        if (!WellAt(p.At) && FreshAtLaunch(p.At) == null)
            return TurnShip(p, ship, "We found no drinking water on this shore.");

        // Each adult needs a separate fallback plot if the shared bed fails.
        // Only inspect ground visible from the landing, never a distant coast.
        var plots = frontier!.Neighbors(p.At).Where(c => !Frontier.Water(frontier.Terrain(c)) &&
            !(rules.HasTownCenters && (IsFarmland(c) || OnMainRoad(c))) &&
            LastHomeAt(c) < 0 && !BlocksBed(c) && !FruitAt(c))
            .Take(2).ToArray();
        if (plots.Length < 2 || LastHomeAt(p.At) >= 0 || FindCamp(p.At) is { Uses: > 0 })
            return TurnShip(p, ship, "No room here for a bed and two plots.");

        var fruit = p.Memory.FirstOrDefault(m => m.Tick == tick && m.Portions >= 2 &&
            patches[m.PatchId] is { RegrowHours: > 0, IsBlackberry: false });
        if (hours == 2)
        {
            if (!leader)
                return BoatGoal(p, Act.SharedChart, $"Traced our course from {BoatPoint(ship.Launch)} to " +
                    $"{BoatPoint(p.At)} with {people[ship.LeaderId].Name}.", p.At);
            long seedExpiry = ship.OceanRig ? ship.Since + 2L * Frontier.HoursPerYear : ship.Food.SpoilsAt;
            int planted = fruit == null && tick < seedExpiry ? PlantOrchard(p, ship.Food.PatchId) : -1;
            if (planted >= 0)
                return BoatGoal(p, Act.PlantedOrchard, $"Planted the seed portion from {patches[ship.Food.PatchId].Name} " +
                    $"beside fresh water at {BoatPoint(p.At)}." + SowingSource(p), p.At, patchId: planted);
            return BoatGoal(p, Act.SurveyedSite, "Checked for a lasting source of food beside the bed.", p.At);
        }

        // Both can inspect yesterday's planting now, regardless of decision order.
        var plantedHere = p.Memory.FirstOrDefault(m => m.Tick == tick &&
            patches[m.PatchId].Orchard is { } row && row.GrowerId == ship.LeaderId && row.SownAt == tick - 1);
        if ((plantedHere ?? fruit) is not { } food)
            return TurnShip(p, ship, "No crop or lasting food supply here.");

        if (leader)
        {
            var origin = new BranchOrigin(ship.Launch, ship.Since, tick, ship.LeaderId, ship.MateId);
            if (rules.HasSeaRoutes)
            {
                origin = origin with { ReturnHeading = (ship.Heading + 2) % 4 };
                Record(p, Act.ChartedPassage, $"I marked the reverse bearing from {BoatPoint(p.At)} to " +
                    $"{BoatPoint(ship.Launch)}. We sailed from there at hour {ship.Since}.", food.PatchId, p.At);
                int crossingHours = PassageHours(p.At.Distance(ship.Launch, Wraps), SailingSpeed);
                if (rules.HasPortYards && crossingHours >= Provision.DriedHours)
                    Record(p, Act.BeyondFoodRange, $"Even with the larger rig I'd allow {crossingHours} hours to bring fruit back. " +
                        $"It only keeps {Provision.DriedHours} hours dried.", null, p.At);
            }
            origins.TryAdd(p.At, origin);
            Record(p, Act.FoundedPort, $"{people[ship.MateId].Name} and I cleared a bed across the sea at " +
                $"{BoatPoint(p.At)}. We left {BoatPoint(ship.Launch)} at hour {ship.Since}.", food.PatchId, p.At);
        }
        var plot = plots[leader ? 0 : 1];
        shelters![p.Id] = frontier.Bed(plot);
        var settler = p with
        {
            BirthHome = p.BirthHome ?? p.Home,
            Home = plot,
            Trail = [p.At, plot],
            KnownStems = rules.HasPortMemories ? default : p.KnownStems,
            Claim = null,
            SawHomeRoof = false,
            Lead = null,
            Trip = null,
            Directions = null,
            Road = null,
            Boat = null,
            Crossing = null,
            NoPlotAt = null,
            LastTrekAt = tick
        };
        return AdoptBase(settler, food.PatchId, $"Cleared a shared bed at {BoatPoint(p.At)} with drinking water and " +
            $"{patches[food.PatchId].Name}. My own plot is at {BoatPoint(plot)}.");
    }
}
