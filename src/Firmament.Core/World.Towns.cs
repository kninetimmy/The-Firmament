using System.Text.Json.Serialization;

namespace Firmament.Core;

// These dates are things people can witness at a common meeting place.
// The size of the surrounding town is an observer measurement.
public sealed record Commons(int OrganizerId, int OpenedAt, int? CrowdedAt = null,
    int? SickAt = null, int? CleanedAt = null)
{
    internal int? CleanupDueSince => CleanedAt == null || SickAt > CleanedAt ? SickAt : null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FoodTally? FoodTally { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Commons? Commons { get; init; }
}

public sealed record Illness(Cell Site, int Since, int Until);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Illness? Illness { get; init; }
}

public sealed partial class World
{
    private const int CleaningInterval = 7 * 24;
    private const int IllnessHours = 24;

    private int FatigueCost(Person p) => p.Illness?.Until > tick ? 2 : 1;

    // Residents can outlast a bare tree during repairs, but a distant
    // household cannot see a repair, a reserve or a new ruin through the map.
    private CampBase? WaitForRepairs(Person p, CampBase home)
    {
        var camp = RequiredCamp(home.Site);
        bool nearby = p.At.Distance(home.Site, Wraps) <= 1;
        if (nearby ? camp.IsRuin(tick) : p.Sites?.Any(s => s.Site == home.Site && s.Ruins) == true) return null;
        if (home.RepairBy is int deadline) return tick < deadline ? home : null;
        if (camp.Origin?.Founders?.Contains(p.Id) != true && camp.LastClearance?.Party?.Founders?.Contains(p.Id) != true &&
            !(nearby && camp.Commons != null)) return null;
        return home with { RepairBy = tick + 48 };
    }

    private void ArrangeCommons(Person?[] partners)
    {
        List<int> nearby = [];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Commons == null && camp.Granary == null && camp.Origin?.Founders == null &&
                camp.LastClearance?.Party == null) continue;
            if (camp.IsRuin(tick))
            {
                if (camp.Commons != null) camps[i] = camp with { Commons = null };
                continue;
            }
            if (camp.Shelter?.Covered != true || campWork.ContainsKey(i)) continue;

            bool Volunteer(Person p) => partners[p.Id] == null && p.Goal.Since != tick &&
                p.Base?.Site == camp.Site && p.At == camp.Site && p.Illness == null &&
                Adult(p, tick) && HasSpareHour(p) && p.TimberFrom == null && p.Provision == null && p.Ember == null &&
                ChildOf(p.Id, tick) is not { Hunger: >= ShareSize };
            if (camp.Commons == null)
            {
                if (tick % 6 != 0 || !HasTownStock(camp)) continue;
                FindPeopleWithinStep(camp.Site, nearby);
                if (nearby.Count(id => !people[id].Dead && Adult(people[id], tick)) < 3) continue;
                var host = nearby.Select(id => people[id]).FirstOrDefault(Volunteer);
                if (host == null) continue;
                camps[i] = camp.Use(tick) with { Commons = new(host.Id, tick) };
                people[host.Id] = SetGoal(host, Act.OpenedCommons,
                    "We have food to share and neighbors at the roof. I spent an hour marking a meeting place for new households.",
                    campSite: camp.Site);
                continue;
            }

            if (rules.HasFoodTallies && camp.Granary is { Stock.Count: > 0 } bin &&
                (camp.Commons.FoodTally == null || tick >= camp.Commons.FoodTally.Until) &&
                camp.Commons.CleanupDueSince == null &&
                PeopleAt(camp.Site).FirstOrDefault(Volunteer) is { } clerk)
                camp = MarkFoodTally(i, camp, bin, clerk);

            var square = camp.Commons!;
            if (rules.HasTerritories && square.CleanupDueSince == null && tick % 6 == camp.Founded % 6)
            {
                MeetAtBoundary(i, partners, nearby);
                camp = camps[i];
            }
            if (square.CleanedAt is int last && tick - last < CleaningInterval) continue;
            if (square.CleanupDueSince is int sick)
            {
                var helper = PeopleAt(camp.Site).FirstOrDefault(Volunteer);
                if (helper == null) continue;
                camps[i] = camp.Use(tick) with { Commons = square with { CleanedAt = tick, CrowdedAt = null } };
                people[helper.Id] = SetGoal(helper, Act.CleanedCommons,
                    $"Someone fell ill here at hour {sick}. I spent this hour clearing waste away from the drinking place.",
                    campSite: camp.Site);
            }
            else if (tick % 24 == 0)
            {
                FindPeopleWithinStep(camp.Site, nearby);
                int present = nearby.Count(id => !people[id].Dead);
                if (present < 5 || square.CrowdedAt is int crowded && tick - crowded < 24) continue;
                camps[i] = camp with { Commons = square with { CrowdedAt = tick } };
                var witness = nearby.Select(id => people[id]).First(p => !p.Dead);
                Record(witness, Act.CrowdedCommons,
                    $"{present} people around the meeting place. Waste has collected near the water.", null, camp.Site);
            }
        }
    }

    private static bool HasTownStock(Camp camp) =>
        camp.Granary?.Stock.Count >= 2 || camp.Reserve is { Length: >= 2 };

    // A visitor can see a meeting place next door, but must walk over to
    // inspect the stores. A report alone never gives someone a new home.
    private Decision? JoinTown(Person p)
    {
        if (p.Base != null || p.Provision != null || p.TimberFrom != null || !Adult(p, tick) ||
            p.Fatigue >= Tired || p.Goal.Code is not (Act.Rested or Act.Ate or Act.VisitedCommons) ||
            p.SawHomeRoof && p.Pressure == null && p.NoPlotAt == null) return null;

        var camp = FindCamp(p.At);
        if (camp?.Commons != null && HasTownStock(camp) && camp.Shelter?.Covered == true &&
            !camp.IsRuin(tick) && FruitInReach(p) is { } food && WaterRoute(p) is { Distance: <= MaxWaterWalk })
        {
            if (rules.HasFoodTallies && TownFood(camp) is var (meals, mouths) && meals < mouths)
                return () => (SetGoal(p, Act.PassedTown,
                    $"I count {Portions(meals)} for {mouths} people here, including my household. I'll keep my old bed.",
                    campSite: camp.Site), null);
            return () => (AdoptBase(p, food.PatchId,
                $"I found a roof, food stores and water at the meeting place opened at hour {camp.Commons.OpenedAt}. " +
                "I'll settle near the other households."), null);
        }
        if (p.Goal.Code != Act.Rested || p.At != Residence(p)) return null;
        foreach (var sight in p.Sites ?? [])
        {
            if (sight.Ruins || !sight.Roofed || p.At.Distance(sight.Site, Wraps) != 1 ||
                FindCamp(sight.Site)?.Commons == null) continue;
            return () => (SetGoal(p with { At = sight.Site }, Act.VisitedCommons,
                "I see a meeting place next door. I'll check for food and water.", campSite: sight.Site), null);
        }
        return null;
    }

    // A crowded drinking place can cost a day of work. Care and migration
    // never spread illness by association with a distant settlement.
    private void CheckTownHealth()
    {
        foreach (var p in people)
        {
            if (p.Dead) continue;
            if (p.Illness is { } illness)
            {
                if (tick >= illness.Until)
                {
                    people[p.Id] = p with { Illness = null };
                    Record(p, Act.RecoveredFromIllness, $"The sickness I felt at hour {illness.Since} has passed.", null, illness.Site);
                }
                continue;
            }
            if (p.Goal.Code != Act.Drank || p.Goal.Since != tick) continue;
            int i = CampIndex(p.At);
            if (i < 0 || camps[i].Commons is not { CrowdedAt: int crowd } square || tick - crowd >= 24 ||
                square.SickAt == tick) continue;
            people[p.Id] = p with { Illness = new(p.At, tick, tick + IllnessHours) };
            camps[i] = camps[i] with { Commons = square with { SickAt = tick } };
            Record(p, Act.FellIll, $"I fell ill after drinking here. Waste was visible at hour {crowd}.", null, p.At);
        }
    }
}
