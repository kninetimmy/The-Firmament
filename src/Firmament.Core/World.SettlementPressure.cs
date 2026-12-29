namespace Firmament.Core;

public sealed partial class World
{
    // A household can look for room on foot even without a scout, cart or
    // building lesson. Only someone present can see an unclean drinking place.
    private Act? LocalPressure(Person p)
    {
        if (!rules.HasSettlementPressure || p.Dead || p.At != (p.Base?.Site ?? Residence(p))) return null;
        if (p.NoPlotAt is int denied && tick - denied < ReconsiderDays * 24 && !(p.Base?.Since > denied))
            return Act.SoughtPlot;
        if (p.Base != null && RequiredCamp(p.At).Commons?.CrowdedAt is int waste && tick - waste < 24)
            return Act.LeftDirtyWater;
        return null;
    }

    private bool DelayFamily(Person p, Cell? site, int newbornsHere)
    {
        string reason;
        if (p.Illness is { } sick) reason = $"I've been ill since hour {sick.Since}.";
        else if (LocalPressure(p) == Act.LeftDirtyWater) reason = "There's waste by our drinking place.";
        else if (rules.HasFoodTallies && site != null && RequiredCamp(p.At) is { Commons: not null } town &&
            TownFood(town) is var (available, present) && available <= present + newbornsHere)
            reason = $"I count {Portions(available)} for {present + newbornsHere} of us at the meeting place. There's no extra portion.";
        else if (p.Pressure is { } shortage && shortage.Site == p.At && tick - shortage.Since < 24)
        {
            // Recheck after this hour's claims. A delivery or a ripening tree can change the answer.
            var camp = site == null ? null : RequiredCamp(p.At);
            int meals = (camp?.Reserve?.Length ?? 0) + (camp?.Granary?.Stock.Count ?? 0);
            if (camp?.Pot?.Portion != null) meals++;
            if (p.Provision?.StoredAt != null && p.At == Residence(p)) meals++;
            foreach (int id in VisiblePatches(p.At, stackalloc int[5])) meals += patches[id].Portions;
            if (meals > shortage.Witnesses) return false;
            reason = $"At hour {shortage.Since} I saw {NeighborsSeen(shortage.Witnesses)}. I count {Portions(meals)} now.";
        }
        else return false;

        if (p.Goal.Code == Act.FamilyHour && p.Goal.Since == tick)
            Record(p, Act.DeferredFamily, $"{reason} I'll wait before bringing a child into this household.", null, site);
        return true;
    }
}
