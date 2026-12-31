using System.Text.Json.Serialization;

namespace Firmament.Core;

public record BranchOrigin(Cell From, int DepartedAt, int SettledAt, int LeaderId, int? PartnerId)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public System.Collections.Immutable.ImmutableList<int>? Founders { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ReturnHeading { get; init; }
}

public partial record Camp
{
    // A later arrival or a ruin cannot change who founded this camp.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BranchOrigin? Origin { get; init; }
}

public sealed partial class World
{
    // Arrivals report before VisitCamps creates this hour's new beds.
    private readonly Dictionary<Cell, BranchOrigin> origins = [];

    // A builder can go next door to look. Only on arrival can they see
    // the far side of the roof and decide whether to pack for a journey.
    private Decision? CheckSupplies(Person p)
    {
        if (p.Goal.Code != Act.Rested || p.Base != null || p.At != Residence(p) || p.Sites == null ||
            p.Lesson == null || p.Provision != null || p.TimberFrom != null || !Adult(p, tick) ||
            !FamilyNeedsMet(p) || ChildOf(p.Id, tick) is { Hunger: >= ShareSize } || tick - p.LastTrekAt < ReconsiderDays * 24)
            return null;
        foreach (var sight in p.Sites)
        {
            if (!sight.Roofed || sight.Ruins || sight.Site.Distance(p.At, Wraps) != 1 ||
                !PeopleAt(sight.Site).Any(q => !q.Dead && q.Base?.Site == sight.Site)) continue;
            return () => (SetGoal(p with { At = sight.Site }, Act.CheckSupplies,
                "There's a resident at the roof next door. I'll check for spare food for a journey.",
                campSite: sight.Site), null);
        }
        return null;
    }

    private void ArrangeBranches(Func<Person, bool> ready, ref HashSet<int>? staying)
    {
        if (camps.Count == 0) return;
        Span<int> visible = stackalloc int[5];
        List<int> nearby = [];
        foreach (int residentId in Residents.Living)
        {
            var leader = people[residentId];
            if (leader.Base != null && leader.Base.Site != leader.At ||
                leader.Base == null && leader.At.Distance(Residence(leader), Wraps) > 2) continue;
            var site = leader.At;
            var camp = FindCamp(site);
            if (camp == null || !camp.Shelter!.Covered || camp.IsRuin(tick) || tick - camp.Founded < 7 * 24 ||
                !ready(leader)) continue;

            Patch? fruit = null;
            foreach (int id in VisiblePatches(site, visible))
                if (patches[id].Portions > (fruit?.Portions ?? 1)) fruit = patches[id];
            var spare = SpareRation(camp);
            if (fruit == null && spare == null) continue;

            // Grown children can have their own plots beside the shared bed.
            // Nobody counts an absent resident as the person staying behind.
            Person? partner = null, resident = null;
            FindPeopleWithinStep(site, nearby);
            foreach (int id in nearby)
            {
                var other = people[id];
                if (other.Id == leader.Id || other.Dead || other.Trek != null || other.Crossing != null ||
                    !Adult(other, tick)) continue;
                if (other.Base?.Site == site && resident == null) resident = other;
                else if ((other.Base?.Site == site || other.Base == null) &&
                    ready(other) && ChildOf(other.Id, tick) == null &&
                    Recall(leader, other.Id)?.Refused != true && Recall(other, leader.Id)?.Refused != true)
                    partner = other;
                if (resident != null && partner != null) break;
            }
            if (resident == null) continue;
            if (fruit == null || fruit.Portions < 3 && spare == null || ChildOf(leader.Id, tick) != null)
                partner = null;
            if (leader.Lesson == null && partner?.Lesson == null) continue;

            (staying ??= []).Add(resident.Id);
            int heading = frontier!.Sample(site.X, site.Y, 80 + tick / 24) % 4;
            var food = fruit == null ? spare!.Food : new Provision(fruit.Id, tick);
            var trip = new Trek(tick, site, leader.Id, partner?.Id, food, heading) { FromCamp = true };
            people[leader.Id] = leader with { Trek = trip };
            if (partner != null) people[partner.Id] = partner with { Trek = trip with { PartnerId = leader.Id } };
        }
    }

    // Carrying fruit removes the roof's protection. Do not reset its harvest hour.
    private CampPortion? SpareRation(Camp camp)
    {
        if (camp.Reserve is not { Length: >= 2 } stock) return null;
        if (!rules.HasTravelRations) return (long)stock[^1].Food.PackedAt + 24 > tick + 2L ? stock[^1] : null;
        return stock.LastOrDefault(s => (s.Food with { StoredAt = null }).SpoilsAt > tick + 2L);
    }

    // Called after meals and earlier claims. Leave at least one portion under the roof.
    private CampPortion? TakeSpareRation(Cell site)
    {
        int index = CampIndex(site);
        var camp = camps[index];
        if (SpareRation(camp) is not { } spare) return null;
        var stock = camp.Reserve!;
        int taken = Array.LastIndexOf(stock, spare);
        camps[index] = camp.Use(tick) with { Reserve = [.. stock[..taken], .. stock[(taken + 1)..]] };
        return spare;
    }

    // Ruined camps and the homes of the dead still count.
    private bool NewCampSite(Person p)
    {
        if (!AllowsCamp(p.At) || BlocksBed(p.At) || LastHomeAt(p.At) >= 0) return false;
        Span<Cell> neighbors = stackalloc Cell[4];
        Valley.FillNeighbors(p.At, Wraps, neighbors);
        foreach (var site in neighbors)
            if (BlocksBed(site)) return false;
        return true;
    }

    private bool BlocksBed(Cell site) =>
        FindCamp(site) is { } camp && (!rules.HasWellLifecycle || camp.Uses > 0);
}
