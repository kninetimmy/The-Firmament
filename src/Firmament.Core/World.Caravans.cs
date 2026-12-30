using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

// The course records actual steps. A map derived from it can outlive its maker.
public sealed record Caravan(string Reason, ImmutableList<Cell> Course, ImmutableArray<Provision> Stores,
    int Drinks = 0, bool SeekingBed = false, int? Orchard = null, int? CoastAt = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReturningForWater { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TradeJourney? Trade { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TradeStop? Stop { get; init; }
}

public sealed partial class World
{
    private void ArrangeCaravans(Func<Person, bool> ready, ref HashSet<int>? staying)
    {
        Span<int> visible = stackalloc int[5];
        List<int> nearby = [];
        foreach (int traveler in Residents.Living)
        {
            var p = people[traveler];
            if (p.Trek != null || p.Goal.Code is not
                (Act.Ate or Act.Rested or Act.Drank or Act.AtCamp or Act.CampMeal or Act.AtCover) ||
                !ready(p) || FamilyDay(p, tick)) continue;

            bool camp = p.Base?.Site == p.At && UnderCover(p);
            bool fromHome = p.Base == null && (p.At == Residence(p) || p.Goal.Code == Act.Ate && Frontier.InVale(p.At));
            if (!camp && !fromHome) continue;
            var child = ChildOf(p.Id, tick);
            if (child != null && (child.At != p.At || p.Mount?.LearnedAt == null || p.Lesson == null ||
                p.Hunger >= Hungry / 2 || p.Thirst >= Thirsty / 2)) continue;
            var merchant = rules.HasTradeRoutes && camp && child == null ? TradeOpportunity(p) : null;
            bool eager = p.Pursuit!.WillTry(Ambition.Explore) || p.Road != null;
            bool crowded = p.NoPlotAt is int denied && tick - denied < ReconsiderDays * 24;
            if (merchant == null)
            {
                if (!eager && p.Pressure == null && !crowded) continue;
                if (p.Lesson == null && !eager) continue;
                // A new homestead needs time to feed its people. A traveller
                // who found the sea can work on a crossing instead.
                if (camp && (tick - p.Base!.Since < Frontier.HoursPerYear ||
                    frontier!.Neighbors(p.At).Any(c => frontier.Terrain(c) is 'o' or 'O'))) continue;
                if (tick - p.LastTrekAt < Frontier.HoursPerYear && p.Pressure == null) continue;
            }

            Patch? fruit = null;
            foreach (int id in VisiblePatches(p.At, visible))
                if (patches[id].Portions > (fruit?.Portions ?? 1)) fruit = patches[id];
            if (fruit == null || child != null && fruit.Portions < 3) continue;

            if (camp) FindPeopleWithinStep(p.At, nearby);
            var resident = camp ? nearby.Select(id => people[id]).FirstOrDefault(q => q.Id != p.Id && !q.Dead &&
                q.Base?.Site == p.At && q.Trek == null && q.Crossing == null && Adult(q, tick)) : null;
            if (resident != null) (staying ??= []).Add(resident.Id);
            int heading = CaravanHeading(p);
            string reason = merchant != null ? $"I'll try the route mapped at hour {p.Road!.MappedAt} for trade.{StopReport(p.Road)}" :
                p.Pressure is { } shortage ? $"There wasn't enough to go around at hour {shortage.Since}." :
                crowded ? $"I couldn't find room for a child at hour {p.NoPlotAt}." :
                "I want to know what lies beyond the last watering place.";
            if (merchant != null && rules.HasReturnMarkets && p.Road?.BoughtAt is int bought)
                reason += $" I bought a pole there at hour {bought}. We have room for another.";
            if (child != null) reason += $" {child.Name} will travel with me. The horse can carry our meals.";
            var caravan = new Caravan(reason, [p.At], []) { Trade = merchant };
            people[p.Id] = p with
            {
                Trek = new(tick, p.At, p.Id, null, new(fruit.Id, tick), heading)
                {
                    FromCamp = resident != null,
                    Caravan = caravan
                }
            };
        }
    }

    private int CaravanHeading(Person p)
    {
        // Follow a known line of migration, even when it points inland.
        if (p.Road is { } road && road.Course[^1] == p.At)
        {
            int x = Frontier.Longitude(p.At.X - road.Course[0].X);
            int y = p.At.Y - road.Course[0].Y;
            return Math.Abs(x) >= Math.Abs(y) ? x > 0 ? 0 : 2 : y > 0 ? 1 : 3;
        }
        return frontier!.Sample(DecisionKey(p), tick / 24, 96) % 4;
    }

    private static Person RestOnRoad(Person p) => p with { Fatigue = Math.Max(0, p.Fatigue - 13) };

    private (Person Person, int? Claim)? TravelOverland(Person p, Trek trek, Caravan trip,
        List<(int Id, int Patch)> packers, bool independentOnly)
    {
        // A return can require an emergency well. Keep settlement and trade in order too.
        if (independentOnly && (trip.ReturningForWater || trip.SeekingBed || trip.Trade != null)) return null;
        if (trek.Since == tick) return (p, null);
        Person Carry(Caravan load) => p with { Trek = trek with { Caravan = load } };
        Person Stop(string reason) => SetGoal(p with { Trek = null }, Act.AbandonedRoad,
            $"I left ({trek.From.X}, {trek.From.Y}) at hour {trek.Since}. {reason}");

        if (trek.Food is { } fresh)
        {
            if (tick >= fresh.SpoilsAt) return (Stop("My provisions spoiled before I could dry them."), null);
            var preserved = fresh with { DriedAt = tick };
            var loaded = trip with { Stores = trip.Stores.Add(preserved) };
            return (SetGoal(p with { Trek = trek with { Caravan = loaded, Food = null }, Fatigue = p.Fatigue + 1 },
                Act.PreservedFood, $"Dried the fruit picked at hour {fresh.PackedAt}. " +
                $"It will keep until hour {preserved.SpoilsAt}.", fresh.PatchId), null);
        }

        while (!trip.Stores.IsEmpty && trip.Stores[0].SpoilsAt <= tick)
        {
            var lost = trip.Stores[0];
            Record(p, Act.LostRation, $"The fruit dried at hour {lost.DriedAt} spoiled.", lost.PatchId);
            trip = trip with { Stores = trip.Stores.RemoveAt(0) };
        }
        p = Carry(trip);
        // Only stepping onto the deck starts a crossing. A new caravan may
        // already be on water, with no previous step on its course or map.
        if (rules.HasRoadworks && trek.Previous is { } from && BridgeExit(from, p.At) is { } landing)
            return (LeaveBridge(p, trek, trip, landing), null);
        if (trip.SeekingBed && p.Goal is { Code: Act.Ate or Act.Feed, PatchId: int patch })
        {
            var settled = ChooseBase(p, patch, $"After {Steps(trip.Course.Count - 1)} on the road from " +
                $"({trek.From.X}, {trek.From.Y}), I cleared a bed at ({p.At.X}, {p.At.Y}).");
            return (settled, null);
        }

        var land = frontier!;
        bool mounted = p.Mount?.LearnedAt != null;
        int capacity = mounted ? 5 : 3;
        var water = land.Shore(p.At);
        bool source = WellAt(p.At) || water != null && Frontier.Fresh(water.Value.Code);
        bool coast = land.Neighbors(p.At).Any(c => land.Terrain(c) is 'o' or 'O');
        if (coast && trip.CoastAt == null)
        {
            trip = trip with { CoastAt = tick };
            Record(p, Act.ReachedCoast, $"Salt water at ({p.At.X}, {p.At.Y}) after {Steps(trip.Course.Count - 1)} " +
                $"from ({trek.From.X}, {trek.From.Y}). I can't drink it.", null);
        }

        bool needMeal = p.Hunger >= Hungry || ChildOf(p.Id, tick) is { Hunger: >= Hungry };
        if (needMeal && !trip.Stores.IsEmpty)
        {
            var food = trip.Stores[0];
            var (hunger, share, reserved) = DivideStoredMeal(p);
            var fed = Carry(trip with { Stores = trip.Stores.RemoveAt(0) }) with { Hunger = hunger };
            return (SetGoal(fed, share ? Act.SavedShare : Act.AteSupplies,
                $"Ate the fruit dried at hour {food.DriedAt}.{reserved} {Portions(trip.Stores.Length - 1)} left.",
                food.PatchId), null);
        }
        if (p.Hunger == 100) return (Stop("I'm too hungry to walk."), null);
        if (source && trip.ReturningForWater) return (DrinkAfterReturn(p, trek, trip), null);
        if (source && p.Thirst >= 20)
            return (SetGoal(Carry(trip) with { Thirst = 0 }, Act.Drank,
                $"Drank at the {(WellAt(p.At) ? WellName(p.At) : "bank")} at ({p.At.X}, {p.At.Y})."), null);
        if (source && trip.Drinks < capacity)
            return (SetGoal(Carry(trip with { Drinks = capacity }), Act.FilledSkins,
                $"Filled up at ({p.At.X}, {p.At.Y}). " + (mounted ? "The horse carries five drinks." : "Three drinks packed.")), null);
        if (p.Thirst >= Thirsty - 4 && trip.Drinks > 0)
            return (SetGoal(Carry(trip with { Drinks = trip.Drinks - 1 }) with { Thirst = 0 },
                Act.UsedSkin, $"Drank from a skin. {trip.Drinks - 1} drinks left."), null);
        if (trip.ReturningForWater)
            return (ReturnToWater(Carry(trip), trek, trip), null);
        if (p.Thirst >= 90)
            return (rules.HasCaravanReturns && !trip.Stores.IsEmpty
                ? TurnCaravan(p, trek, trip, "My skins are empty.")
                : Stop("I'll retrace my steps to water."), null);
        if (rules.HasCaravanReturns && !source && CaravanTurn(p, trek, trip) is { } turn)
            return (turn, null);

        if (rules.HasRoadworks && (p.Fatigue >= Tired / 2 || p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane) &&
            RestAtWaystation(Carry(trip)) is { } rested) return (rested, null);
        if (p.Fatigue >= Tired || p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane)
            return (SetGoal(RestOnRoad(Carry(trip)), Act.MadeWaystation,
                $"Stopped to rest on the trail at ({p.At.X}, {p.At.Y})."), null);

        var fruit = FruitInReach(p);
        int length = trip.Course.Count - 1;
        if (trip.Trade == null && coast && p.Sites != null)
        {
            foreach (var sight in p.Sites)
            {
                if (!sight.Roofed || sight.Ruins || p.At.Distance(sight.Site, Wraps) != 1 ||
                    rules.HasRoadworks && (Frontier.Water(land.Terrain(sight.Site)) || !p.AllowsBridgeStep(p.At, sight.Site)) ||
                    !PeopleAt(sight.Site).Any(q => !q.Dead && q.Base?.Site == sight.Site) ||
                    trip.Course.Contains(sight.Site)) continue;
                var arriving = Carry(ExtendRoad(p, trip, sight.Site));
                return (SetGoal(arriving with { At = sight.Site }, Act.JoinedHarbour,
                    "I see a roof and a resident beside the sea. I'll check their water and food.", campSite: sight.Site), null);
            }
        }
        bool harbour = coast && UnderSharedRoof(p.At);
        bool considerBed = trip.Trade == null && !Frontier.InVale(p.At) &&
            (coast || p.At.Distance(trek.From, Wraps) >= (mounted ? 150 : 100)) &&
            (fruit is { Portions: > 1 } || trip.Orchard != null || KnowsSowing(p) && (coast || !trip.Stores.IsEmpty));
        // RoadSite reads the home index, which earlier settlers can change.
        if (independentOnly && considerBed) return null;
        bool bed = considerBed && (harbour || RoadSite(p, trek) && (p.Lesson != null || land.Bed(p.At).Forks.Length == 2));
        // Keep seed for the next stop. An empty stretch can cost a day of
        // waiting for the first crop and more time to replenish the pack.
        bool resupply = trip.Orchard != null || KnowsSowing(p) && length >= 10 && trip.Stores.Length == 1 &&
            p.Hunger <= 10 && fruit == null && Arable(p.At) && patches[0].RegrowHours > 0;
        if (independentOnly && (resupply || needMeal)) return null;
        if (!source && Arable(p.At) && CanTryDig(p) &&
            !(rules.HasTownCenters && IsFarmland(p.At)) &&
            (bed || resupply || trip.Drinks == 0 && p.Thirst >= 16))
            return independentOnly ? null : (DigWell(Carry(trip)), null);
        if ((bed || resupply) && source)
        {
            if (bed && fruit is { Portions: > 1 })
                return (Carry(trip with { SeekingBed = true }), fruit.PatchId);
            if (trip.Orchard == null && !trip.Stores.IsEmpty && patches[0].RegrowHours > 0)
            {
                int planted = PlantOrchard(p, trip.Stores[0].PatchId);
                if (planted >= 0)
                    return (SetGoal(Carry(trip with { Stores = trip.Stores.RemoveAt(0), Orchard = planted }),
                        Act.PlantedOrchard, "Planted a packed portion beside the water. I'll wait for fruit." +
                        SowingSource(p), planted), null);
            }
            if (trip.Orchard is int plot && (bed || trip.Stores.Length < 2) && fruit is not { Portions: > 1 } &&
                !needMeal && tick - patches[plot].Orchard!.SownAt < 4 * 24)
                return (SetGoal(Carry(trip), Act.MadeWaystation, "Waiting beside my planted row for enough fruit to pack.",
                    plot, p.At), null);
        }
        if (needMeal)
        {
            if (fruit != null) return (Carry(trip), fruit.PatchId);
            if (HuntDecision(Carry(trip)) is { } hunt) return hunt();
            if (p.Hunger >= 65) return (Stop("I've run out of provisions. I'll look for a familiar meal."), null);
        }
        if (trip.Stores.Length < capacity && fruit is { Portions: >= 2 } && p.Goal.Code != Act.NoSurplus)
        {
            if (independentOnly) return null;
            packers.Add((p.Id, fruit.PatchId));
            return (Carry(trip), null);
        }

        if (rules.HasCaravanReturns && trip.Trade is { Returning: true } homeward &&
            p.Road!.Course[homeward.Index] != p.At)
        {
            // The water path can leave the map or rejoin it closer to home.
            int index = p.Road.Course.LastIndexOf(p.At);
            if (index < 0)
            {
                if (Valley.Route(terrain, p, trek.From, 0, Wraps) is not { Distance: > 0 } home)
                    return (Stop("I can't find the road home from this watering place."), null);
                return (SetGoal(Carry(trip) with { At = home.Step }, Act.SetOutToTrade,
                    "Following my trail home from the watering place."), null);
            }
            trip = trip with { Trade = homeward with { Index = index } };
        }

        if (trip.Trade != null)
        {
            if (rules.HasRoadworks && TradeBridgeStep(p, trek, trip) is { } crossing) return (crossing, null);
            var trader = FollowTradeRoute(Carry(trip), trek, trip);
            if (trader.At != p.At && ImprovedRoad(p.At)) trader = trader with { Fatigue = Math.Max(0, trader.Fatigue - 1) };
            return (trader, null);
        }
        if (tick - trek.Since >= 21 * 24) return (Stop("Three weeks out. I'm giving up this search."), null);
        if (OverlandStep(p, trek, trip) is not { } next) return (Stop("No way forward here."), null);
        var step = ExtendRoad(p, trip, next);
        if (rules.HasRoadworks && Frontier.Water(land.Terrain(next))) trek = trek with { Previous = p.At };
        var moving = Carry(step) with { At = next };
        if (ImprovedRoad(p.At)) moving = moving with { Fatigue = Math.Max(0, moving.Fatigue - 1) };
        return (SetGoal(moving, length == 0 ? Act.TookRoad : Act.FollowedRoad,
            $"Heading {new[] { "east", "south", "west", "north" }[trek.Heading]} from ({trek.From.X}, {trek.From.Y}). " +
            (mounted ? "My horse carries the stores." : "I'm carrying my own stores.")), null);
    }

    // Digging creates a marker before a settler has won a meal or a bed.
    private bool RoadSite(Person p, Trek trek) => NewCampSite(p) ||
        campIndexes.TryGetValue(p.At, out int i) && camps[i].Uses == 0 &&
        camps[i].BuilderId == p.Id && camps[i].Founded >= trek.Since;

    private bool UnderSharedRoof(Cell site) =>
        campIndexes.TryGetValue(site, out int index) && camps[index].Shelter!.Covered && !camps[index].IsRuin(tick);

    // Otherwise an independent twelve-year-old tries to reach a childhood
    // plot that may now be hundreds of steps and several dry valleys away.
    private void MoveFamilyPlot(Person parent, Person child)
    {
        foreach (var site in frontier!.Neighbors(parent.At))
        {
            if (Frontier.Water(frontier.Terrain(site)) || Frontier.InVale(site) ||
                camps.Any(c => c.Site == site) || patchSites.ContainsKey(site) ||
                rules.HasTownCenters && (IsFarmland(site) || OnMainRoad(site)) ||
                people.Any(q => q.Home == site)) continue;
            var trail = child.Trail ?? [];
            people[child.Id] = child with
            {
                BirthHome = child.BirthHome ?? child.Home,
                Home = site,
                Trail = trail.Contains(site) ? trail : [.. trail, site]
            };
            indexedHomes = 0;
            shelters![child.Id] = frontier.Bed(site);
            Record(child, Act.MovedPlot, $"{parent.Name} found a bed. My plot is now next door at " +
                $"({site.X}, {site.Y}), replacing ({child.Home.X}, {child.Home.Y}).", null, parent.At);
            break;
        }
    }

    private Cell? OverlandStep(Person p, Trek trek, Caravan trip)
    {
        // A compass bearing and the next four cells are all the scout has.
        var around = Valley.Neighbors(p.At, Wraps);
        Cell? best = null;
        int highest = int.MinValue;
        for (int i = 0; i < around.Length; i++)
        {
            var step = around[i];
            if (!Frontier.Contains(step, Wraps) || !p.AllowsBridgeStep(p.At, step)) continue;
            int score = i == trek.Heading ? 6 : i == (trek.Heading + 2) % 4 ? -4 : 0;
            if (Frontier.Water(frontier!.Terrain(step)))
            {
                if (BridgeExit(p.At, step) is not { } landing || trip.Course.Contains(landing)) continue;
                score += 7;
            }
            else if (ImprovedRoad(step)) score += 3;
            if (trip.Course.Contains(step)) score -= 24;
            if (p.Trail?.Contains(step) != true && !Valley.Familiar(p.Home, step)) score += 2;
            if (rules.HasStreetAccess) score -= Passage.Between(streets, p, p.At, step).Cost;
            if (score <= highest) continue;
            highest = score;
            best = step;
        }
        return best;
    }
}
