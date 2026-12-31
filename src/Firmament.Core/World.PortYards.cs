using System.Text.Json.Serialization;

namespace Firmament.Core;

// Timber and hull belong to the yard between visits. Food stays available
// to the household until a crew actually wins the two portions.
public sealed record Freighter(int BuilderId, int StartedAt, HullFitting? Hull = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HullCaulking? Caulking { get; init; }
}
public sealed record HullFitting(int FitterId, int FittedAt);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Freighter? Freighter { get; init; }
}

public sealed partial class World
{
    // The last step onto land takes its own hour. Allow one rest per full
    // watch; storms, fishing and the actual condition of the crew can add more.
    private static int PassageHours(int distance, int speed)
    {
        int water = distance - 1;
        int moving = (water + speed - 1) / speed + 1;
        return moving + (moving - 1) / Tired;
    }

    private bool NeedsShipment(Camp port, int distance)
    {
        int fast = PassageHours(distance, SailingSpeed);
        if (fast >= Provision.DriedHours) return false;
        long expected = (long)tick + ShipWorkHours + 1 + Math.Min(2 * PassageHours(distance, 1), CaskHours + 2 * fast);
        if (rules.HasPassageLogs && port.PassageLog != null && port.Origin is { } chart &&
            LoggedReturnHours(chart) is long hours)
            expected = Math.Max(expected, tick + hours);
        int meals = port.Reserve?.Count(s => s.Food.SpoilsAt > expected) ?? 0;
        if (meals >= 2) return false;
        return meals + (port.Granary?.Stock.Count(s => s.Food.SpoilsAt > expected) ?? 0) < 2;
    }

    private bool PrepareFreighter(Person p, int index)
    {
        var port = camps[index];
        if (port.Freighter is not { } frame)
        {
            if (FreightTimber(index) is not { } wood) return false;
            camps[index] = camps[index] with { Freighter = new(p.Id, tick) };
            people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 2 }, Act.StartedFreighter,
                $"{wood} I framed a hold for {HoldCapacity} portions at {BoatPoint(p.At)}. We still need a hull.",
                campSite: p.At);
            return true;
        }

        bool reuse = p.Boat is { WorkLeft: 0 } boat && boat.Launch == p.At;
        if (!reuse)
        {
            if (!BoatMaterialAt(p.At) || !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours)) return false;
            BoatMaterials[p.At] = tick;
        }
        campWork.Add(index, port.Shelter!);
        camps[index] = port with { Freighter = frame with { Hull = new(p.Id, tick) } };
        string source = reuse ? "Dismantled my boat here." : "Gathered shore wood here.";
        var builder = p with { Fatigue = p.Fatigue + 2, Boat = reuse ? null : p.Boat };
        people[p.Id] = BoatGoal(builder, Act.FittedHull,
            $"{source} Fitted the hull to {people[frame.BuilderId].Name}'s frame from hour {frame.StartedAt}. " +
            "The ship can wait here until we have a crew and two meals.", reuse ? null : p.At);
        return true;
    }

    private bool CanBringCargo(Person p, Person mate, Cell source)
    {
        int distance = p.At.Distance(source, Wraps);
        bool rig = p.Seamanship >= 3 && (p.Lesson != null || mate.Lesson != null) && CaskTimber(p.At) != null;
        int hours = PassageHours(distance, rig ? SailingSpeed : 1);
        int hands = (p.Drying == null ? 0 : 1) + (mate.Drying == null ? 0 : 1);
        return hands == 0 ? hours < Provision.FreshHours :
            hours + (HoldCapacity + hands - 1) / hands < Provision.DriedHours;
    }

    // An earlier crew can claim the cask wood. Recheck the range before
    // taking either meal or releasing the finished ship from the yard.
    private void LaunchFreighter(Person p, Person mate, SeaCrossing ship, Cell source)
    {
        var fruit = patches[ship.Food.PatchId];
        if (fruit.Portions <= 2 || !CanBringCargo(p, mate, source))
        {
            string reason = fruit.Portions <= 2 ? "Too little fruit after meal claims." : "We lost the timber for the ocean rig.";
            foreach (var sailor in new[] { p, mate })
                people[sailor.Id] = SetGoal(Remember(sailor, fruit) with { Crossing = null }, Act.FailedCrossing,
                    $"{reason} The ship stays in the yard.", fruit.Id, p.At);
            return;
        }

        int index = CampIndex(p.At);
        var port = camps[index];
        camps[index] = port with { Freighter = null };
        patches[fruit.Id] = fruit = fruit with { Portions = fruit.Portions - 2 };
        Person Pack(Person sailor) => Remember(sailor, fruit) with { Pressure = null, LastTrekAt = tick };
        string seams = ship.Caulking is { } seam
            ? $" {people[seam.WorkerId].Name} sealed the seams at hour {seam.Tick}. We can skip a fitting watch." : "";
        people[p.Id] = SetGoal(Pack(p), Act.ProvisionedShip,
            $"Took the ship fitted at hour {port.Freighter!.Hull!.FittedAt}. Packed two crew meals from {fruit.Name}. " +
            $"Left {Portions(fruit.Portions)}.{seams}", fruit.Id, p.At);
        people[mate.Id] = Pack(mate);
        if (p.Seamanship >= 3 && (p.Lesson != null || mate.Lesson != null))
            FitCasks(people[p.Id], people[mate.Id], ship);
    }
}
