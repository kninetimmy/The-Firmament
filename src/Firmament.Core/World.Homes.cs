namespace Firmament.Core;

public sealed partial class World
{
    private sealed class HomeIndex
    {
        internal readonly Dictionary<Cell, int> Last = [];
        internal readonly Dictionary<int, int> Previous = [];
        internal readonly HashSet<Cell> OtherResidences = [];
        internal bool IndexedResidences;

        // Null means still in use. Equal death hours do not supersede each other.
        internal readonly Dictionary<int, int?> ClaimedUntil = [];

        internal void AddClaim(Person p)
        {
            if (!p.Dead || !ClaimedUntil.TryGetValue(p.PlotId, out int? end) || p.Goal.Since > end)
                ClaimedUntil[p.PlotId] = p.Dead ? p.Goal.Since : null;
        }
    }

    private readonly HomeIndex homeSites = new();
    private int indexedHomes;

    // Rebuild each hour and after a move. Keep older homes at reused addresses
    // and claims on another person's bed, even when the claimant has died.
    private void IndexHomes()
    {
        if (indexedHomes == 0)
        {
            homeSites.Last.Clear();
            homeSites.Previous.Clear();
            homeSites.ClaimedUntil.Clear();
            homeSites.IndexedResidences = false;
        }
        for (; indexedHomes < people.Length; indexedHomes++)
        {
            var p = people[indexedHomes];
            if (!homeSites.Last.TryAdd(p.Home, p.Id))
            {
                homeSites.Previous.Add(p.Id, homeSites.Last[p.Home]);
                homeSites.Last[p.Home] = p.Id;
            }
            if (p.Claim != null) homeSites.AddClaim(p);
        }
    }

    private int LastHomeAt(Cell site)
    {
        IndexHomes();
        return homeSites.Last.GetValueOrDefault(site, -1);
    }

    private bool LivingHomeAt(Cell site)
    {
        for (int id = LastHomeAt(site); id >= 0; id = homeSites.Previous.GetValueOrDefault(id, -1))
            if (!people[id].Dead) return true;
        return false;
    }

    // Asked only after movement, while families reserve plots. Newborns
    // add a home to the ordinary index, never a claim or a camp base.
    private bool HasBaseOrClaimAt(Cell site)
    {
        if (!homeSites.IndexedResidences)
        {
            homeSites.OtherResidences.Clear();
            foreach (int id in Residents.Living)
            {
                var p = people[id];
                if (p.Base != null) homeSites.OtherResidences.Add(p.Base.Site);
                if (p.Claim != null) homeSites.OtherResidences.Add(Residence(p));
            }
            homeSites.IndexedResidences = true;
        }
        return homeSites.OtherResidences.Contains(site);
    }

    private bool HasLaterOccupant(Person former)
    {
        IndexHomes();
        var owner = people[former.PlotId];
        return owner.PlotId == former.PlotId && (!owner.Dead || owner.Goal.Since > former.Goal.Since) ||
            homeSites.ClaimedUntil.TryGetValue(former.PlotId, out int? end) && (end == null || end > former.Goal.Since);
    }
}
