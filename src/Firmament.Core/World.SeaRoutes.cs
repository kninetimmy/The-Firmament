using System.Text.Json.Serialization;

namespace Firmament.Core;

// Only the navigator carries the load. The crew shares the course and the watches.
public sealed record SeaCargo(Provision Food, int Count);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SeaCargo? Cargo { get; init; }
}

public sealed partial class World
{
    private const int HoldCapacity = 6;
    private const int HoldWorkHours = 2;

    private string? HoldTimber(Cell site)
    {
        int index = CampIndex(site);
        return campWork.ContainsKey(index) ? null : FreightTimber(index);
    }

    // The return bearing is posted at the new port. A later crew can read it
    // here, but nobody on the old shore knows a settlement succeeded.
    private bool ArrangeSupplyShip(Person p, Cell water, Func<Person, bool> ready)
    {
        if (p.Base?.Site != p.At || p.Provision != null || p.Ember != null ||
            tick - p.LastTrekAt < BoatBreakHours) return false;
        int index = CampIndex(p.At);
        var port = camps[index];
        if (port.Origin is not { ReturnHeading: int heading } chart || port.LastClearance != null ||
            port.IsRuin(tick) || port.Shelter?.Covered != true || campWork.ContainsKey(index)) return false;
        if (rules.HasPortYards)
        {
            int distance = p.At.Distance(chart.From, Wraps);
            if (!NeedsShipment(port, distance)) return false;
            if (port.Freighter?.Hull == null) return PrepareFreighter(p, index);
        }
        else if (HasTownStock(port) || port.Shelter.Branches == 0 && !HasSpare(index)) return false;
        var mate = PeopleAt(p.At).FirstOrDefault(q => q.Id != p.Id && ready(q) &&
            q.Base?.Site == p.At &&
            (!rules.HasPortYards || CanBringCargo(p, q, chart.From)) &&
            Recall(q, p.Id)?.Refused != true && Recall(p, q.Id)?.Refused != true);
        if (mate == null || !rules.HasPortYards && LocalHull(p, mate) == null &&
            (!BoatMaterialAt(p.At) || !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours))) return false;

        Patch? fruit = null;
        foreach (int id in VisiblePatches(p.At, stackalloc int[5]))
            if (patches[id].Portions > (fruit?.Portions ?? 2)) fruit = patches[id];
        if (fruit == null) return false;

        var ship = new SeaCrossing(tick, p.Id, mate.Id, p.At, heading, water, new(fruit.Id, tick))
        {
            SupplyShore = chart.From,
            Caulking = port.Freighter?.Caulking
        };
        if (rules.HasPortYards) campWork.Add(index, port.Shelter);
        string need = rules.HasPortYards ? "I expect fewer than two portions to keep through the return. " +
            $"The hull was fitted at hour {port.Freighter!.Hull!.FittedAt}." : "Our stores are low.";
        string reason = $"{need} {people[chart.LeaderId].Name} marked the course back to " +
            $"{BoatPoint(chart.From)} at hour {chart.SettledAt}. We'll look for surplus fruit there.";
        if (port.PassageLog is { } log && LoggedReturnHours(chart) is long hours)
            reason += $" {people[log.WorkerId].Name}'s tally allows {hours} hours both ways.";
        foreach (var sailor in new[] { p, mate })
            people[sailor.Id] = SetGoal(sailor with { Crossing = ship }, Act.PlannedSupplyRun, reason, fruit.Id, p.At);
        return true;
    }

    private Person InspectSupplyShore(Person p, SeaCrossing ship)
    {
        if (p.At != ship.SupplyShore)
            return TurnShip(p, ship, "This shore doesn't match the chart.");
        return SetGoal(p with { Crossing = ship with { Returning = true } }, Act.CheckedCargo,
            $"We've reached {BoatPoint(p.At)}. We'll leave the last portion and wait for the local meal claims.",
            campSite: p.At);
    }

    // Resolve once, after the residents' harvest and earlier freight orders.
    private void LoadSupplyShip(Person leader)
    {
        Patch? tree = null;
        foreach (int id in VisiblePatches(leader.At, stackalloc int[5]))
            if (patches[id].Portions > (tree?.Portions ?? 1)) tree = patches[id];
        if (tree == null)
        {
            people[leader.Id] = SetGoal(leader, Act.NoSurplus,
                "No fruit left to spare at the charted shore. We'll sail home empty.", campSite: leader.At);
            return;
        }

        int count = Math.Min(HoldCapacity, tree.Portions - 1);
        patches[tree.Id] = tree = tree with { Portions = tree.Portions - count };
        var loaded = Remember(leader, tree) with { Cargo = new(new(tree.Id, tick), count) };
        people[leader.Id] = SetGoal(loaded, Act.LoadedShip,
            $"Loaded {Portions(count)} from {tree.Name}. Left {Portions(tree.Portions)}. " +
            $"Bound for {BoatPoint(leader.Crossing!.Launch)}.", tree.Id, leader.At);
    }

    // Two hands work in parallel, one portion per person per hour. Both
    // decide from the previous watch, including on the last hour ashore.
    private Person? DrySeaCargo(Person p, SeaCrossing ship, Person other)
    {
        if (p.At != ship.SupplyShore || people[ship.LeaderId].Cargo is not { Food.DriedAt: null } load)
            return null;
        int hands = (p.Drying == null ? 0 : 1) + (other.Drying == null ? 0 : 1);
        if (hands == 0) return null;
        int dried = Math.Min(load.Count, (tick - load.Food.PackedAt) * hands);
        if (dried == load.Count && p.Id == ship.LeaderId)
            p = p with { Cargo = load with { Food = load.Food with { DriedAt = tick } } };
        string work = p.Drying == null ? "Kept watch on the shore." : "Spent an hour drying fruit for the crossing.";
        return SetGoal(p, Act.DriedCargo, $"{work} {dried} of {load.Count} portions ready.", load.Food.PatchId, p.At);
    }

    private void UnloadSupplyShip(Person p, SeaCargo cargo)
    {
        var food = cargo.Food;
        int left = cargo.Count;
        if (tick < food.SpoilsAt)
        {
            // Unload within reach of the landing, with the port's own shelf first.
            foreach (var site in frontier!.Neighbors(p.At).Prepend(p.At))
            {
                int index = CampIndex(site);
                if (index < 0 || camps[index].IsRuin(tick) || camps[index].Shelter?.Covered != true) continue;
                int count = Math.Min(left, ReserveCapacity - (camps[index].Reserve?.Length ?? 0));
                if (count <= 0) continue;
                for (int i = 0; i < count; i++) Deposit(index, new(p.Id, food with { StoredAt = tick }));
                Record(p, Act.SuppliedPort,
                    $"I unloaded {Portions(count)} from {patches[food.PatchId].Name}, picked at hour {food.PackedAt}. " +
                    $"The shelf at {BoatPoint(site)} has room.", food.PatchId, site);
                left -= count;
                if (left == 0) break;
            }
        }
        if (left > 0) LoseSeaCargo(p, cargo with { Count = left },
            tick >= food.SpoilsAt ? "The fruit spoiled at sea." : "No more covered shelf space at the landing.");
        people[p.Id] = p with { Cargo = null };
    }

    private void LoseSeaCargo(Person p, SeaCargo load, string reason) =>
        Record(p, Act.LostShipment, $"{reason} Lost {Portions(load.Count)} loaded at hour {load.Food.PackedAt}.",
            load.Food.PatchId, p.At);
}
