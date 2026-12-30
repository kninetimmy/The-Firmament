namespace Firmament.Core;

public sealed partial class World
{
    // Rebuilt in birth order at each care check. Only the giver's recorded
    // goal carries a promise across hours.
    private readonly List<int> waitingForNeighborMeal = [];

    // Only an ordinary reserve meal can be offered to a neighbor.
    private Person? SaveForNeighbor(Person p, Camp camp, CampPortion portion)
    {
        if (waitingForNeighborMeal.Count == 0 || people[p.Id].Wage != null || portion.Food.SpoilsAt <= tick + 1L ||
            !Adult(p, tick) || !CanSpareThird(p) || p.Ember != null ||
            rules.HasChildRelief && !OrdinaryNeighborFood(portion))
            return null;
        var fed = p with { Hunger = AfterMeal(p, shared: true) };
        if (!HasSpareHour(fed)) return null;

        var child = waitingForNeighborMeal.Select(id => people[id])
            .Where(c => c.Hunger >= Hungry && CanHandToNeighbor(p, c))
            .MinBy(c => p.At.Distance(c.At, Wraps));
        if (child == null) return null;

        waitingForNeighborMeal.Remove(child.Id);
        return MealGoal(fed, Act.SavedForNeighbor, child, portion.Food.PatchId,
            $"{FromCamp(camp, portion, true)} {child.Name} is alone and hungry nearby. " +
            $"I saved a third for them. Hunger fell from {p.Hunger} to {fed.Hunger}.", camp.Site, portion.Food.Crop);
    }

    // Deaths come first. Leave the original collapse hour intact until
    // the food actually reaches the child.
    private bool HonorNeighborMeal(Person child)
    {
        var giver = people.FirstOrDefault(p => p.Goal.Code == Act.SavedForNeighbor &&
            p.Goal.Since == tick - 1 && p.Goal.MealPartnerId == child.Id);
        if (giver == null || !CanHandToNeighbor(giver, child)) return false;
        people[giver.Id] = MealGoal(giver, Act.FedNeighbor, child, giver.Goal.PatchId!.Value,
            Giving(child), giver.At);
        return true;
    }

    private static bool OrdinaryNeighborFood(CampPortion portion) =>
        portion.Food is { DriedAt: null, Crop: null, FarmCrop: null, MillerId: null };

    private bool CanHandToNeighbor(Person giver, Person child) =>
        giver.At.Distance(child.At, Wraps) <= 1 &&
        (!rules.HasChildRelief || giver.At == child.At || giver.AllowsBridgeStep(giver.At, child.At));

    private bool ShareSpareCampMeal(Person child)
    {
        if (child.Hunger < Hungry) return false;
        foreach (var giver in people.Where(p => p.Base?.Site == p.At && CanHandToNeighbor(p, child))
            .OrderBy(p => p.At.Distance(child.At, Wraps)))
        {
            if (!Adult(giver, tick) || !HasSpareHour(giver) || giver.Goal.Since == tick ||
                giver.Ember != null || giver.TimberFrom != null ||
                giver.Provision is { StoredAt: null } || giver.Rebuild != null || giver.Boat is { WorkLeft: > 0 } ||
                ChildOf(giver.Id, tick) is { Hunger: >= ShareSize - 1 })
                continue;
            int index = CampIndex(giver.At);
            var camp = camps[index];
            if (camp.IsRuin(tick) || camp.Shelter?.Covered != true || camp.Reserve is not { Length: >= 2 } stock ||
                stock.Count(p => p.GathererId == giver.Id) < 2) continue;
            int taking = Array.FindIndex(stock, p =>
                p.GathererId == giver.Id && OrdinaryNeighborFood(p) && p.Food.SpoilsAt > tick);
            if (taking < 0) continue;

            var portion = stock[taking];
            camps[index] = camp.Use(tick) with { Reserve = [.. stock[..taking], .. stock[(taking + 1)..]] };
            var fed = giver with { Hunger = AfterMeal(giver, shared: true) };
            people[giver.Id] = MealGoal(fed, Act.FedNeighbor, child, portion.Food.PatchId,
                $"{FromCamp(camp, portion, true)} Spent this hour giving {child.Name} the other third. " +
                $"Hunger fell from {giver.Hunger} to {fed.Hunger}.", camp.Site);
            return true;
        }
        return false;
    }

    private Person? ReceiveNeighborMeal(Person child)
    {
        var giver = people.FirstOrDefault(p => p.Goal.Code == Act.FedNeighbor &&
            p.Goal.Since == tick && p.Goal.MealPartnerId == child.Id);
        if (giver == null) return null;
        int hunger = Math.Max(0, child.Hunger - ShareSize);
        return MealGoal(child with { Hunger = hunger }, Act.ReceivedNeighborShare,
            giver, giver.Goal.PatchId!.Value, $"{Receiving(giver)} Hunger fell from {child.Hunger} to {hunger}.", giver.At);
    }
}
