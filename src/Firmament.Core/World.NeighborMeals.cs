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
            !Adult(p, tick) || !CanSpareThird(p) || p.Ember != null)
            return null;
        var fed = p with { Hunger = AfterMeal(p, shared: true) };
        if (!HasSpareHour(fed)) return null;

        var child = waitingForNeighborMeal.Select(id => people[id])
            .Where(c => c.Hunger >= Hungry && p.At.Distance(c.At, Wraps) <= 1)
            .MinBy(c => p.At.Distance(c.At, Wraps));
        if (child == null) return null;

        waitingForNeighborMeal.Remove(child.Id);
        return MealGoal(fed, Act.SavedForNeighbor, child, portion.Food.PatchId,
            $"{FromCamp(camp, portion, true)} {child.Name} is alone and hungry nearby. " +
            $"I saved a third for them. Hunger fell from {p.Hunger} to {fed.Hunger}.", camp.Site, portion.Food.Crop);
    }

    // Deaths and ordinary pickups come first. Leave the child's original
    // collapse hour intact until the food actually reaches them.
    private void HonorNeighborMeal(Person child)
    {
        var giver = people.FirstOrDefault(p => p.Goal.Code == Act.SavedForNeighbor &&
            p.Goal.Since == tick - 1 && p.Goal.MealPartnerId == child.Id);
        if (giver == null || giver.At.Distance(child.At, Wraps) > 1) return;
        people[giver.Id] = MealGoal(giver, Act.FedNeighbor, child, giver.Goal.PatchId!.Value,
            Giving(child), giver.At);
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
