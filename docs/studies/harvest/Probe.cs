using System.Text.Json;
namespace Firmament.Core;

public record Delivery(Cell Site, int GrowerId, int SownAt, int RipeAt, int Carrier, Cell To, int Receiver);
public partial record Provision { public Delivery? Delivery { get; init; } }

public sealed partial class World
{
    private int resown, fedHerd;
    private static bool FromField(Provision? food) =>
        food?.Crop != null || food?.FarmCrop != null || food?.Delivery != null;
    private string arm = "";
    private int noPole, noSpace, noTrader, hungryDelivered, priority, ripe, unpicked, expired, sent, deliveredMeals, cropLoss, cropExpired, deliveredLoss;
    private int fieldsEaten, rowsEaten, afterStorage, otherEaters, hungryMeals, possible;
    private readonly HashSet<string> upgraded = [];
    private readonly Dictionary<string, object> examples = [];
    // HOMES

    // A single work slot at each end, like stocking an adjacent granary.
    private void Deliver(Person?[] partners)
    {
        bool market = arm == "market";
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null && p.Base?.Site == p.At &&
            Adult(p, tick) && HasSpareHour(p) && !MealDue(p) && p.TimberFrom == null && p.Provision == null &&
            p.Ember == null && p.Illness == null && p.Fatigue + 2 < Tired &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate);
        for (int i = 0; i < camps.Count; i++)
        {
            var farm = camps[i];
            if (farm.Field is not { Portions: >= 2 } row || campWork.ContainsKey(i) ||
                farm.Shelter?.Covered != true || farm.IsRuin(tick) || GrowerEatsFirst(farm, row) ||
                PeopleAt(farm.Site).Any(q => q.Base?.Site == farm.Site && MealDue(q)) ||
                PeopleAt(farm.Site).FirstOrDefault(Free) is not { } worker) continue;
            foreach (var site in frontier!.Neighbors(farm.Site))
            {
                int j = CampIndex(site);
                if (j < 0 || campWork.ContainsKey(j)) continue;
                var target = camps[j];
                if (target.Shelter?.Covered != true || target.IsRuin(tick) || target.Reserve is { Length: >= 2 } ||
                    PeopleAt(site).FirstOrDefault(q => !q.Dead && q.Base?.Site == site && Adult(q, tick)) is not { } host) continue;
                var food = new Provision(row.SeedPatchId, tick, tick) { Delivery = new(farm.Site, row.GrowerId, row.SownAt, row.RipeAt, worker.Id, site, host.Id) };
                if (food.SpoilsAt <= tick + 1) continue;
                possible++;
                if (market)
                {
                    if (!HasSpare(j)) { noPole++; continue; }
                    if (farm.Woodpile is { Length: >= WoodpileCapacity }) { noSpace++; continue; }
                    if (PeopleAt(site).FirstOrDefault(Free) is not { } trader) { noTrader++; continue; }
                    var pole = RemoveSpare(j);
                    farm = farm with { Woodpile = [.. farm.Woodpile ?? [], pole] };
                    people[trader.Id] = SetGoal(trader with { Fatigue = trader.Fatigue + 1 }, Act.Sold, "Study: exchanged spare pole.", campSite: site);
                    food = food with { Delivery = food.Delivery with { Receiver = trader.Id } };
                }
                else campWork.Add(j, target.Shelter);
                campWork.Add(i, farm.Shelter);
                camps[i] = farm with { Field = row with { Portions = row.Portions - 1 } };
                Deposit(j, new(worker.Id, food), workReserved: true);
                people[worker.Id] = SetGoal(worker with { Fatigue = worker.Fatigue + 1 }, market ? Act.Bought : Act.HarvestedField,
                    "Study: delivered one surplus row portion.", row.SeedPatchId, site);
                sent++;
                break;
            }
        }
    }

    private void Loss(CampPortion portion)
    {
        var f = portion.Food;
        if (f.Crop == null && f.FarmCrop == null && f.Delivery == null) return;
        cropLoss++;
        if (tick >= f.SpoilsAt) cropExpired++;
        if (f.Delivery != null) deliveredLoss++;
    }

    private void StoredMeal(Person p, Person fed, Provision f, string via)
    {
        if (f.Delivery is { } d) Trace(p, fed, d.Site, d.GrowerId, d.SownAt, d.RipeAt, f, via);
        else if (f.Crop is { } c) Trace(p, fed, c.Site, c.GrowerId, c.SownAt, c.RipeAt, f, via);
        else if (f.FarmCrop is { } a) Trace(p, fed, a.Site, a.GrowerId, a.SownAt, a.RipeAt, f, via);
    }

    private void Trace(Person p, Person fed, Cell site, int grower, int sown, int ready, Provision? f, string via)
    {
        if (ready != sown + 24 || tick < ready || fed.Hunger > p.Hunger) throw new Exception("trace");
        if (via == "row") rowsEaten++; else if (via == "field") fieldsEaten++; else afterStorage++;
        if (p.Id != grower) otherEaters++;
        if (p.Hunger >= Hungry && p.Hunger > fed.Hunger) hungryMeals++;
        if (f?.Delivery != null)
        {
            deliveredMeals++;
            if (p.Hunger >= Hungry && p.Hunger > fed.Hunger) hungryDelivered++;
        }
        var kind = f?.Delivery != null ? "transfer" : via;
        if (p.Hunger >= Hungry && p.Base?.Site == p.At && (!examples.ContainsKey(kind) || p.Id != grower && upgraded.Add(kind)))
            examples[kind] = new
            {
                site,
                grower,
                growerName = people[grower].Name,
                sown,
                ready,
                packed = f?.PackedAt,
                carrier = f?.Delivery?.Carrier,
                carrierName = f?.Delivery is { } d ? people[d.Carrier].Name : null,
                receiver = f?.Delivery?.Receiver,
                destination = f?.Delivery?.To,
                via,
                tick,
                eater = p.Id,
                eaterName = p.Name,
                p.At,
                before = p.Hunger,
                after = fed.Hunger,
                act = fed.Goal.Code.ToString()
            };
    }

    private string Run(int hours)
    {
        int founders = people.Length, liveHours = 0, hungry = 0, severe = 0, labor = 0, starved = 0, kept = 0, packed = 0, allLoss = 0, direct = 0;
        _ = BoatMaterials; _ = Fish;
        while (tick < hours)
        {
            events.Clear();
            Advance();
            foreach (var p in people)
                if (!p.Dead) { liveHours++; if (p.Hunger >= Hungry) hungry++; if (p.Hunger >= 100) severe++; }
            foreach (var e in events)
            {
                if (e.Code == Act.Starved) starved++;
                if (e.Code == Act.KeptSeed) kept++;
                if (e.Code is Act.Harvested or Act.AteFieldCrop) direct++;
                if (e.Code == Act.StoredCrop || e.Code == Act.HarvestedField && !e.Detail.StartsWith("Study:")) packed++;
                if (e.Code is Act.CampLoss or Act.LostGranaryFood) allLoss++;
                if (e.Code is Act.Sowed or Act.SowedField or Act.MadePlough or Act.PloughedField or Act.ThinnedRow or
                    Act.Replanted or Act.TendedCrop or Act.KeptSeed or Act.DugCanal or Act.OpenedCanal or Act.SowedClover or
                    Act.TurnedClover or Act.SpreadManure) labor++;
            }
        }
        // Follow the crop tag after storage, including non-meal uses.
        int pending = camps.Sum(c =>
            (c.Reserve?.Count(s => FromField(s.Food)) ?? 0) +
            (c.Granary?.Stock.Count(s => FromField(s.Food)) ?? 0) +
            (FromField(c.Pot?.Portion?.Food) ? 1 : 0));
        pending += people.Sum(p =>
            (FromField(p.Provision) ? 1 : 0) + (FromField(p.Wage?.Food) ? 1 : 0) +
            (FromField(p.Trek?.Food) ? 1 : 0) + (FromField(p.Cargo?.Food) ? 1 : 0));
        int unresolved = packed + sent - afterStorage - cropLoss - pending - resown - fedHerd;
        if (unresolved != 0) throw new InvalidDataException($"{seed} {arm}: {unresolved} unaccounted portions.");
        int standing = camps.Sum(c => (c.Field?.Portions ?? 0) + (c.Farmland?.Sum(f => f.Portions) ?? 0));
        if (possible != sent + noPole + noSpace + noTrader || direct != rowsEaten + fieldsEaten || ripe != direct + packed + sent + kept + standing + unpicked ||
            deliveredMeals + deliveredLoss > sent || afterStorage + cropLoss > packed + sent) throw new Exception($"ledger {seed} {arm} {ripe} {direct + packed + sent + kept + standing + unpicked}");
        int workerHours = labor + packed + sent * (arm == "market" ? 2 : 1);
        var living = people.Where(p => !p.Dead).ToArray();
        return JsonSerializer.Serialize(new
        {
            seed,
            arm,
            hours,
            founders,
            alive = living.Length,
            town = CountTownHomes(living),
            liveHours,
            hungry,
            severe,
            starved,
            ripe,
            rowsEaten,
            fieldsEaten,
            packed,
            kept,
            standing,
            unpicked,
            expired,
            cropLoss,
            cropExpired,
            allLoss,
            afterStorage,
            otherEaters,
            hungryMeals,
            priority,
            possible,
            noPole,
            noSpace,
            noTrader,
            hungryDelivered,
            sent,
            deliveredMeals,
            deliveredLoss,
            workerHours,
            examples,
            resown,
            fedHerd,
            pending,
            unresolved
        });
    }

    public static void Main()
    {
        foreach (int s in new[] { 2339, 1432, 2326, 94832131 })
            foreach (string a in new[] { "base", "grow", "market", "share" })
            {
                string Sim() => new World(s, true, RuleSet.TownCenters, null) { arm = a, DecisionWorkers = 1 }.Run(672);
                string row = Sim();
                if (s == 2339 && row != Sim()) throw new Exception("repeat");
                Console.WriteLine(row);
            }
    }
}
