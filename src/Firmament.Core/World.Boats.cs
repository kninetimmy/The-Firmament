using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record ShoreBoat(Cell Launch, Cell MaterialFrom, bool Timber, int WorkLeft,
    int? LastLaunch = null, ImmutableArray<Cell> LastCourse = default)
{
    // An empty route is valid before the first landing, including in a checkpoint.
    public ImmutableArray<Cell> LastCourse { get; init; } = LastCourse.IsDefault ? [] : LastCourse;
}

public sealed record BoatVoyage(int Since, ImmutableArray<Cell> Course, Cell? WaterFrom,
    int? ReturnIndex = null, Cell? FishFrom = null, bool Damaged = false,
    int? Ashore = null, Provision? Cargo = null);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShoreBoat? Boat { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BoatVoyage? Voyage { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Seamanship { get; init; }
}

public sealed partial class World
{
    private const int BoatWorkHours = 3;
    private const int BoatBreakHours = 24;
    private const int FishRecoveryHours = 48;
    private const int ShoreRecoveryHours = Frontier.HoursPerYear;
    private const int DrinkAfloat = 29;

    // These two indexes derive from recorded withdrawals. A checkpoint fork
    // supplies the same journal, so it need not capture separate inventories.
    private Dictionary<Cell, int>? boatMaterialsTaken;
    private Dictionary<Cell, int>? fishTaken;

    public static bool IsBoatEvent(Incident e) => e.Code is Act.BuiltBoat or Act.LaunchedBoat or Act.Paddled or
        Act.TurnedBoat or Act.LandedBoat or Act.Fished or Act.LearnedSailing or Act.BoatLost or
        Act.WentAshore or Act.LoadedBoat or Act.Reboarded or Act.DeliveredCargo or Act.LostCargo ||
        e.Code is >= Act.PlannedCrossing and <= Act.CrewRest or >= Act.FittedCasks and <= Act.FurledSail or
            >= Act.ChartedPassage and <= Act.ProvisionedShip ||
        e.Code == Act.TriedSkill && e.Tree != null ||
        e.Code is Act.TriedSkill or Act.Drank or Act.SawWater && e.RiverStep != null;

    private Decision? BoatDecision(Person p)
    {
        if (!rules.HasBoats || p.Crossing != null || !Adult(p, tick) || ChildOf(p.Id, tick) != null ||
            p.Trek != null || p.TimberFrom != null || p.Fatigue >= Tired ||
            p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane ||
            Frontier.Water(frontier!.Terrain(p.At))) return null;

        // An inland hull cannot be carried along a caravan route. At an
        // established salt-water stop, learn to paddle using local materials.
        bool train = rules.HasSeafaring && p.Seamanship < 2 && p.Base?.Site == p.At &&
            (p.Boat == null || p.Boat.Launch.Distance(p.At, Wraps) > 2) && LaunchWater(p.At) != null &&
            frontier.Neighbors(p.At).Any(c => frontier.Terrain(c) == 'o');
        if (!train && p.Boat is { } boat)
        {
            if (boat.LastLaunch is int last && tick - last < BoatBreakHours) return null;
            if (p.At != boat.Launch)
            {
                if (p.Hunger > 23 || p.Fatigue > 15 || p.Thirst > 20 ||
                    p.At.Distance(boat.Launch, Wraps) > 2 ||
                    Valley.Route(terrain, p, boat.Launch, 0, Wraps) is not { Distance: <= 2 } path) return null;
                return () => (BoatGoal(p with { At = path.Step }, Act.TriedSkill,
                    $"Walking back to my boat at {BoatPoint(boat.Launch)}."), null);
            }
            if (boat.WorkLeft > 0) return () => (ShapeBoat(p, boat), null);
            if (p.Hunger > 23 || p.Fatigue > 15) return null;
            var opening = BoatOpening(p, boat);
            if (opening == null || p.Thirst > (LaunchWater(p.At) == null ? 14 : 38)) return null;
            return () => (LaunchBoat(p, boat, opening.Value), null);
        }

        if (!train && (p.Pursuit?.Aim is not (Ambition.Explore or Ambition.Build) ||
            p.Goal.Code is not (Act.Drank or Act.Ate or Act.AteStored or Act.Hunted or Act.CampMeal)) ||
            p.Hunger > 26 || p.Fatigue > 18 ||
            !frontier.Neighbors(p.At).Any(c => PaddleWater(frontier.Terrain(c), p.Seamanship)))
            return null;

        // Take an actual standing stem within reach, using the same stock as
        // shelter builders. On open banks the alternative is a lashed reed hull.
        var tree = p.WedgeAt == null ? null : frontier.Neighbors(p.At).Prepend(p.At)
            .Where(c => frontier.HasTimber(c) && Standing(c, tick)).Cast<Cell?>().FirstOrDefault();
        if (tree is Cell material) return () => (StartBoat(p, material, timber: true), null);
        if (!BoatMaterialAt(p.At) || !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours)) return null;
        return () => (StartBoat(p, p.At, timber: false), null);
    }

    private bool BoatMaterialAt(Cell cell) => frontier!.Terrain(cell) == 'b' ||
        FreshAtLaunch(cell) != null && frontier.Terrain(cell) is '.' or 'm' or 'g' or 'f' or 'p';

    private Cell? FreshAtLaunch(Cell launch) => frontier!.Shore(launch) is { } water && Frontier.Fresh(water.Code)
        ? water.Site : null;

    private Cell? LaunchWater(Cell launch) =>
        FreshAtLaunch(launch) ?? (rules.HasSeafaring && WellAt(launch) ? launch : null);

    // A full audit applies every withdrawal to these indexes as it happens.
    // Save even empty indexes so the first lookup never has to read old pages.
    internal sealed record BoatWithdrawals(KeyValuePair<Cell, int>[] Materials, KeyValuePair<Cell, int>[] Fish);

    internal BoatWithdrawals CaptureBoatWithdrawals() =>
        new(boatMaterialsTaken?.ToArray() ?? [], fishTaken?.ToArray() ?? []);

    internal void RestoreBoatWithdrawals(BoatWithdrawals saved)
    {
        if (saved is not { Materials: not null, Fish: not null })
            throw new InvalidDataException("Missing cached boat withdrawals.");
        boatMaterialsTaken = Restore(saved.Materials);
        fishTaken = Restore(saved.Fish);

        Dictionary<Cell, int> Restore(KeyValuePair<Cell, int>[] entries)
        {
            var stock = new Dictionary<Cell, int>(entries.Length);
            foreach (var (site, hour) in entries)
                if (!rules.HasBoats || !Frontier.Contains(site, Wraps) || hour < 1 || hour > tick || !stock.TryAdd(site, hour))
                    throw new InvalidDataException("Invalid cached boat withdrawal.");
            return stock;
        }
    }

    private Dictionary<Cell, int> BoatMaterials => boatMaterialsTaken ??= LastBoatTake(Act.TriedSkill);
    private Dictionary<Cell, int> Fish => fishTaken ??= LastBoatTake(Act.Fished);

    private Dictionary<Cell, int> LastBoatTake(Act act)
    {
        var stock = new Dictionary<Cell, int>();
        foreach (var e in Journal())
            if ((e.Code == act || act == Act.TriedSkill && e.Code is Act.FittedCasks or Act.CutReeds or Act.FittedHull or Act.LinedWell) &&
                e.RiverStep is Cell site) stock[site] = e.Tick;
        return stock;
    }

    private bool BoatStockReady(Dictionary<Cell, int> stock, Cell site, int recoveryHours) =>
        !stock.TryGetValue(site, out int taken) || patches[0].RegrowHours != 0 && tick - taken >= recoveryHours;

    private Person StartBoat(Person p, Cell material, bool timber)
    {
        if (timber && !TryFell(material, tick, p.Id)) return p;
        if (!timber) BoatMaterials[material] = tick;
        if (p.Boat is { } old)
            Record(p, Act.BoatLost, $"Left my old boat at {BoatPoint(old.Launch)}. I need a hull here.", null);
        string work = timber ? "Felled a stem with my wedge" :
            FreshAtLaunch(p.At) == null ? "Collected and tied together stranded driftwood" :
            "Cut and bundled a stand of bank reeds";
        string detail = $"{work} at {BoatPoint(material)}. I'll build a one-person boat on this bank.";
        var boat = new ShoreBoat(p.At, material, timber, BoatWorkHours + (timber ? 2 : 0));
        return BoatGoal(p with { Boat = boat, Fatigue = p.Fatigue + 2 }, Act.TriedSkill, detail,
            site: timber ? null : material, tree: timber ? material : null);
    }

    private Person ShapeBoat(Person p, ShoreBoat boat)
    {
        var finished = boat with { WorkLeft = boat.WorkLeft - 1 };
        string hull = boat.Timber ? "dugout" : FreshAtLaunch(boat.Launch) == null ? "driftwood raft" : "reed boat";
        string detail = finished.WorkLeft == 0
            ? $"Finished a solo {hull} and paddle at {BoatPoint(boat.Launch)}."
            : $"Worked on the {hull} at {BoatPoint(boat.Launch)}. " +
                $"{finished.WorkLeft} hours of work left.";
        return BoatGoal(p with { Boat = finished, Fatigue = p.Fatigue + 2 },
            finished.WorkLeft == 0 ? Act.BuiltBoat : Act.TriedSkill, detail,
            finished.WorkLeft == 0 ? boat.Launch : null);
    }

    private static bool PaddleWater(char code, int practice) => code is '~' or 'l' or 'o' || code == 'O' && practice >= 2;

    private Cell? BoatOpening(Person p, ShoreBoat boat) => frontier!.Neighbors(p.At)
        .Where(c => PaddleWater(frontier.Terrain(c), p.Seamanship))
        .OrderBy(c => boat.LastCourse.Contains(c))
        .Cast<Cell?>().FirstOrDefault();

    private Person LaunchBoat(Person p, ShoreBoat boat, Cell first)
    {
        Cell? fresh = LaunchWater(p.At);
        var voyage = new BoatVoyage(tick, [first], fresh);
        string water = fresh is Cell source
            ? $"Filled a skin from fresh water at {BoatPoint(source)}."
            : "No fresh water at the launch. This must be a short trip.";
        return BoatGoal(p with
        {
            At = first,
            Boat = boat with { LastLaunch = tick },
            Voyage = voyage,
            Fatigue = p.Fatigue + 1
        }, Act.LaunchedBoat, $"Launched from {BoatPoint(boat.Launch)} to {BoatPoint(first)}. {water}", first);
    }

    private (Person Person, int? Claim) Sail(Person p, List<(int Id, int Patch)> packers)
    {
        var trip = p.Voyage!;
        var boat = p.Boat!;
        if (!trip.Damaged && HullFailed(p, trip, boat))
        {
            bool weather = p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane;
            string reason = weather ? $"{p.LocalWeather} swamped the hull and washed out any catch." :
                "The new lashings gave way. The bundle still floats, but it won't survive another trip.";
            trip = trip with { Damaged = true, FishFrom = null };
            if (trip.ReturnIndex == null) return (TurnBoat(p, trip, reason), null);
            p = BoatGoal(p with { Voyage = trip }, Act.TurnedBoat, $"{reason} Keep paddling to shore.", p.At);
        }
        if (trip.Cargo is { } cargo && (trip.Damaged || tick >= cargo.SpoilsAt))
        {
            LoseCargo(p, cargo, trip.Damaged ? "The damaged boat took on water." : "The fruit spoiled.");
            trip = trip with { Cargo = null };
        }
        if (trip.WaterFrom is Cell source && p.Thirst >= DrinkAfloat)
            return (BoatGoal(p with { Voyage = trip with { WaterFrom = null }, Thirst = 0 }, Act.Drank,
                $"Drank the skin filled at {BoatPoint(source)}. It is empty now.", p.At), null);
        if (trip.Ashore is int patch)
            return (VisitShore(p, trip, patch, packers), null);
        if (trip.ReturnIndex is int index)
            return (index == 0 ? LandBoat(p, trip, boat) : Paddle(p, trip with { ReturnIndex = index - 1 },
                trip.Course[index - 1], returning: true), null);

        int distance = trip.Course.Length;
        bool supplied = FreshAtLaunch(boat.Launch) != null ||
            rules.HasSeafaring && !p.KnownWells.IsDefault && p.KnownWells.Contains(boat.Launch);
        int range = supplied ? 4 + p.Seamanship * 2 : 4;
        int hoursWithAnotherStep = distance + 3; // Stroke, turn or fish, and retrace the full route.
        if (p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane)
            return (TurnBoat(p, trip, $"Saw {p.LocalWeather} over this water. Heading back."), null);
        if (p.Seamanship >= 2 && FarBankFruit(p, trip, boat.Launch) is { } fruit)
            return (BoatGoal(p with
            {
                At = fruit.Site,
                Voyage = trip with { Ashore = fruit.Id },
                Fatigue = p.Fatigue + 1
            }, Act.WentAshore, $"Saw {Portions(fruit.Portions)} at {fruit.Name}. " +
                $"Stepped ashore and left the boat at {BoatPoint(p.At)}.", fruit.Site, patchId: fruit.Id), null);
        if (distance < range && BoatTimeLeft(p, trip, hoursWithAnotherStep) && NextWater(p, trip, boat) is Cell next)
            return (Paddle(p, trip with { Course = trip.Course.Add(next) }, next, returning: false), null);
        if (!BoatTimeLeft(p, trip, distance + 1))
            return (TurnBoat(p, trip, "Need to leave enough strength and water to get back."), null);
        if (distance < 2)
            return (TurnBoat(p, trip, "No useful water ahead within reach of this boat."), null);
        return (FishBeforeReturning(p, trip), null);
    }

    private bool HullFailed(Person p, BoatVoyage trip, ShoreBoat boat) =>
        p.LocalWeather == WeatherKind.Hurricane ||
        p.LocalWeather == WeatherKind.Storm && frontier!.Sample(p.At.X, p.At.Y, unchecked(730 + tick)) < 64 ||
        !boat.Timber && boat.LastCourse.IsEmpty && p.Seamanship == 0 && tick - trip.Since == 1 &&
        frontier!.Sample(p.At.X, p.At.Y, unchecked(691 + DecisionKey(p) + trip.Since)) < 48;

    private bool BoatTimeLeft(Person p, BoatVoyage trip, int hours, int extraThirst = 0) =>
        p.Hunger + hours < Hungry + 5 && p.Fatigue + 2 * hours < 57 &&
        (trip.WaterFrom != null || p.Thirst + hours * HourlyThirst('~') + extraThirst < Thirsty);

    private Patch? FarBankFruit(Person p, BoatVoyage trip, Cell launch)
    {
        // Look across the water in the direction of the first stroke. A bend
        // can lead back alongside the bank we left.
        var first = trip.Course[0];
        if (p.At.Distance(launch, Wraps) <= p.At.Distance(first, Wraps)) return null;
        var across = new Cell(Frontier.Longitude(p.At.X + first.X - launch.X), p.At.Y + first.Y - launch.Y);
        var sight = p.Memory.FirstOrDefault(s => s.Tick == tick && s.Portions > 1 && patches[s.PatchId].Site == across);
        if (sight == null) return null;
        // Step ashore, gather and reboard, then retrace the course. Two of
        // those hours start on land. Allow an hour to drink from a full skin.
        int hours = trip.Course.Length + 3 + (trip.WaterFrom == null ? 0 : 1);
        int heat = HourlyThirst(frontier!.Terrain(across)) - HourlyThirst('~');
        return BoatTimeLeft(p, trip, hours, 2 * heat) ? patches[sight.PatchId] : null;
    }

    private Person VisitShore(Person p, BoatVoyage trip, int patch, List<(int Id, int Patch)> packers)
    {
        var returning = trip with { ReturnIndex = trip.Course.Length - 1 };
        if (trip.ReturnIndex == null && p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane))
        {
            // Join ordinary surplus claims once. Even a failed claim costs the hour.
            packers.Add((p.Id, patch));
            return p with { Voyage = returning };
        }

        var mooring = trip.Course[^1];
        string load = trip.Cargo == null ? "empty-handed" : $"with one portion from {patches[patch].Name}";
        return BoatGoal(p with
        {
            At = mooring,
            Voyage = returning with { Ashore = null },
            Fatigue = Math.Min(100, p.Fatigue + 1)
        }, Act.Reboarded, $"Back aboard at {BoatPoint(mooring)} {load}. Retracing my course.", mooring, patchId: patch);
    }

    private Person PackBoat(Person p, Patch patch)
    {
        var cargo = new Provision(patch.Id, tick);
        return BoatGoal(p with { Voyage = p.Voyage! with { Cargo = cargo } }, Act.LoadedBoat,
            $"Spent an hour picking one portion at {patch.Name} for the boat. " +
            $"Left {Portions(patches[patch.Id].Portions)}. The fruit will spoil at hour {cargo.SpoilsAt}.",
            p.At, patchId: patch.Id);
    }

    private void LoseCargo(Person p, Provision cargo, string cause) =>
        events.Add(new(tick, p.Id, Act.LostCargo,
            $"{cause} Lost the portion from {patches[cargo.PatchId].Name} picked at hour {cargo.PackedAt}.",
            cargo.PatchId)
        {
            RiverStep = p.At
        });

    private Cell? NextWater(Person p, BoatVoyage trip, ShoreBoat boat)
    {
        var previous = trip.Course.Length == 1 ? boat.Launch : trip.Course[^2];
        var ahead = new Cell(Frontier.Longitude(p.At.X + Frontier.Longitude(p.At.X - previous.X)),
            p.At.Y + p.At.Y - previous.Y);
        return frontier!.Neighbors(p.At)
            .Where(c => !trip.Course.Contains(c) && PaddleWater(frontier.Terrain(c), p.Seamanship))
            .OrderBy(c => boat.LastCourse.Contains(c))
            .ThenBy(c => c != ahead)
            .Cast<Cell?>().FirstOrDefault();
    }

    private Person Paddle(Person p, BoatVoyage trip, Cell next, bool returning)
    {
        char water = frontier!.Terrain(next);
        if (!returning && Frontier.Name(water) != Frontier.Name(frontier.Terrain(p.At)))
        {
            string drink = Frontier.Fresh(water) ? "Fresh water." : "Too salty to drink.";
            events.Add(new(tick, p.Id, Act.SawWater, $"Reached {Frontier.Name(water)} at {BoatPoint(next)}. {drink}")
            {
                RiverStep = next
            });
        }
        string detail = $"Paddled to {BoatPoint(next)} " +
            (returning ? "on the way back along my own wake." : $"on the {Frontier.Name(water)}.");
        if (!returning)
        {
            var shore = frontier.Neighbors(next).Where(c =>
                !Frontier.Water(frontier.Terrain(c)) && c != p.Boat!.Launch &&
                !Valley.Familiar(p.Home, c) && p.Trail?.Contains(c) != true &&
                !p.Voyage!.Course.Any(s => s.Distance(c, Wraps) <= 1)).Cast<Cell?>().FirstOrDefault();
            if (shore is Cell site)
                detail += $" Saw {Frontier.Name(frontier.Terrain(site))} on the shore at {BoatPoint(site)}.";
        }
        return BoatGoal(p with { At = next, Voyage = trip, Fatigue = Math.Min(100, p.Fatigue + 1) },
            Act.Paddled, detail, next);
    }

    private Person FishBeforeReturning(Person p, BoatVoyage trip)
    {
        char water = frontier!.Terrain(p.At);
        int chance = (water == '~' ? 104 : 144) + p.Seamanship * 28;
        int bite = frontier.Sample(p.At.X, p.At.Y, unchecked(714 + tick));
        if (bite >= chance || !BoatStockReady(Fish, p.At, FishRecoveryHours))
            return TurnBoat(p, trip, $"Spent an hour fishing at {BoatPoint(p.At)} without a bite.");

        Fish[p.At] = tick;
        events.Add(new(tick, p.Id, Act.Fished, $"Caught one fish at {BoatPoint(p.At)}. Taking it back to shore.")
        {
            RiverStep = p.At
        });
        return TurnBoat(p, trip with { FishFrom = p.At }, "One fish aboard. Time to take it home.");
    }

    private Person TurnBoat(Person p, BoatVoyage trip, string reason) =>
        BoatGoal(p with { Voyage = trip with { ReturnIndex = trip.Course.Length - 1 } }, Act.TurnedBoat,
            $"{reason} Turning for {BoatPoint(p.Boat!.Launch)}.", p.At);

    private Person LandBoat(Person p, BoatVoyage trip, ShoreBoat boat)
    {
        int practice = p.Seamanship;
        if (trip.Damaged)
            events.Add(new(tick, p.Id, Act.BoatLost, $"Abandoned the ruined hull at {BoatPoint(boat.Launch)}.")
            {
                RiverStep = boat.Launch
            });
        else if (practice < 3 && trip.Course.Length >= 3)
        {
            practice++;
            events.Add(new(tick, p.Id, Act.LearnedSailing,
                $"Paddled {Steps(trip.Course.Length)} out and all the way back. " +
                (practice == 2 ? "Can now handle open water in calm weather." : "Can now try a longer route with fresh water."))
            {
                RiverStep = boat.Launch
            });
        }

        int hunger = trip.FishFrom == null ? p.Hunger : Math.Max(0, p.Hunger - MealSize / 2);
        string detail = $"Put ashore at the launch at {BoatPoint(boat.Launch)}.";
        if (trip.FishFrom is Cell caught)
            detail += $" Cleaned and ate the fish from {BoatPoint(caught)}. Hunger fell from {p.Hunger} to {hunger}.";
        var landed = BoatGoal(p with
        {
            At = boat.Launch,
            Boat = trip.Damaged ? null : boat with { LastCourse = trip.Course },
            Voyage = null,
            Hunger = hunger,
            Seamanship = practice,
            Fatigue = Math.Min(100, p.Fatigue + 1)
        }, Act.LandedBoat, detail, boat.Launch);
        if (trip.Cargo is not { } cargo) return landed;
        int fed = AfterMeal(landed, false);
        return BoatGoal(landed with { Hunger = fed }, Act.DeliveredCargo,
            $"Brought one portion from {patches[cargo.PatchId].Name} back to {BoatPoint(boat.Launch)}. " +
            $"Ate it here. Hunger fell from {landed.Hunger} to {fed}.", boat.Launch, patchId: cargo.PatchId);
    }

    private Person BoatGoal(Person p, Act code, string detail, Cell? site = null, Cell? tree = null, int? patchId = null)
    {
        var entry = new Incident(tick, p.Id, code, detail, patchId) { RiverStep = site, Tree = tree };
        events.Add(entry);
        return p with { Goal = new Goal(code, detail, tick, patchId) { Action = entry.Kind } };
    }

    private static string BoatPoint(Cell c) => $"({c.X}, {c.Y})";
}
