namespace Firmament.Core;

public sealed partial class World
{
    internal const int ReserveCapacity = 3;

    // Only meal claims and the council can see a sealed portion as stock.
    private CampPortion[]? MealStock(Camp camp) =>
        camp.Reserve ?? (rules.HasPottery && camp.Pot?.Portion is { } portion ? [portion] : null);

    // One request costs an hour. After a refusal, try another source before asking again.
    private bool CanRequest(Person p, out Encounter? refusal)
    {
        refusal = null;
        if (p.Goal.Code == Act.Refused || p.Base?.Site != p.At) return false;
        var camp = RequiredCamp(p.At);
        var stock = MealStock(camp);
        if (stock == null || camp.Reserve == null && CurrentSeason != Season.Winter && FruitInReach(p) != null)
            return false;
        if (rules.HasTrust) refusal = RememberedRefusal(p, camp, stock);
        return refusal == null;
    }

    private void ResolveRequests(List<int> requests)
    {
        foreach (var group in requests.GroupBy(id => people[id].At))
        {
            int index = CampIndex(group.Key);
            var camp = camps[index];
            var stock = MealStock(camp)!;
            var waiting = group.ToList();
            int first = (int)(((long)seed + tick + camp.Founded) % waiting.Count);
            string? refusal = null;
            while (waiting.Count > 0 && stock.Length > 0)
            {
                // The next portion to expire goes first, even across a change of season.
                var portion = stock[0];
                var owner = people[portion.GathererId];
                if (stock.Length == 1 && owner.Base?.Site == camp.Site && owner.At == camp.Site &&
                    !ShareLast(camp, portion, waiting, first))
                {
                    // The contributor has first refusal while still here. Leaving the
                    // camp relinquishes the claim, not the physical portion.
                    first = waiting.IndexOf(owner.Id);
                    if (first < 0)
                    {
                        refusal = $"The last portion belongs to {owner.Name}, who stocked it at hour {portion.DepositedAt} and is still here.";
                        break;
                    }
                }

                var winner = people[waiting[first]];
                bool early = rules.HasLastServing && winner.Hunger < Hungry &&
                    ChildOf(winner.Id, tick) is not { Hunger: >= Hungry };
                if (early && (camp.Reserve == null || !LastHourOfWrap(portion.Food)))
                {
                    // A grower can sow the fruit between asking and serving.
                    people[winner.Id] = SetGoal(winner, Act.PassedReserve,
                        "The wrap I asked for is gone. I left the fresher food for later.", campSite: camp.Site);
                    waiting.RemoveAt(first);
                    if (first == waiting.Count) first = 0;
                    continue;
                }
                if (camp.Reserve == null) camp = BreakPot(camp, winner);
                else ObserveShelfExit(portion.Food, eaten: true, early: early);
                people[winner.Id] = EatPortion(winner, camp, portion, early);
                waiting.RemoveAt(first);
                if (first == waiting.Count) first = 0;
                stock = stock[1..];
                camp = camp.Use(tick) with { Reserve = stock.Length == 0 ? null : stock };
                refusal = $"{winner.Name} took the last portion, stocked by {owner.Name} at hour {portion.DepositedAt}.";
            }
            camps[index] = camp;
            foreach (int id in waiting)
            {
                string detail = $"Spent an hour asking at ({camp.Site.X}, {camp.Site.Y}). {refusal} I'll look elsewhere.";
                people[id] = SetGoal(people[id], Act.Refused, detail, campSite: camp.Site);
            }
        }
    }

    private void SpoilReserve(int index, Camp camp)
    {
        var stock = camp.Reserve!;
        int lost = 0;
        while (lost < stock.Length && SpoiledAtCamp(camp, stock[lost], tick))
        {
            var portion = stock[lost++];
            ObserveShelfExit(portion.Food, eaten: false);
            Record(people[portion.GathererId], Act.CampLoss, CampSpoilage(camp, portion),
                portion.Food.PatchId, camp.Site, portion.Food.Crop);
            if (rules.HasSowingDiscovery && camp.SeedHeap?.WetAt == null && portion.Food.MillerId == null &&
                tick == portion.Food.SpoilsAt && patches[portion.Food.PatchId].RegrowHours > 0 && Arable(camp.Site))
                camp = camp with { SeedHeap = WeatherHeap(camp, new(portion.Food.PatchId, tick)) };
        }
        if (lost != 0) camps[index] = camp with { Reserve = lost == stock.Length ? null : stock[lost..] };
    }
}
