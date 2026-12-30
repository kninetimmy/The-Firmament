using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record ClayPot(int MakerId, Cell Clay, int ShapedAt, int? FiredAt = null, CampPole? Fuel = null,
    int? SealedAt = null, CampPortion? Portion = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PotteryJob? Job { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CharcoalAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SteamTrial? Trial { get; init; }

    public long? SpoilsAt => Portion is { } stock ? (long)stock.Food.FreshFrom + 14 * 24 : null;
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClayPot? Pot { get; init; }
}

public sealed partial class World
{
    private static bool IsPotEvent(Act code) =>
        code is Act.ShapedPot or Act.FiredPot or Act.SealedPot or Act.BrokePot or
            Act.OpenedWorkshop or Act.DugClay or Act.LostWorkshop;

    private Cell? BankClay(Cell site)
    {
        foreach (var bank in frontier!.Neighbors(site).Prepend(site))
            if (!Frontier.Water(frontier.Terrain(bank)) && FreshAtLaunch(bank) != null) return bank;
        return null;
    }

    private void ArrangePottery(IEnumerable<Person> available, List<int> nearby)
    {
        if (rules.HasWorkshops) ArrangeWorkshops(available, nearby);
        foreach (var p in available)
        {
            int index = LocalWorkCamp(p);
            if (index < 0) continue;
            var camp = camps[index];
            var pot = camp.Pot;
            if (pot?.Portion != null || camp.Reserve is not { Length: >= 2 } shelf ||
                RoofDue(camp.Shelter!) || pot?.FiredAt == null && !HasSpare(index) && camp.Workshop?.Kiln?.Fuel == null) continue;
            int spare = Array.FindLastIndex(shelf, s => s.Food.DriedAt == null);
            if (spare < 0 || ResidentsAtShelf(camp.Site, nearby).Any(MealDue)) continue;

            Act action;
            string detail;
            if (pot == null)
            {
                if (BankClay(camp.Site) is not { } clay) continue;
                campWork.Add(index, camp.Shelter!);
                pot = new(p.Id, clay, tick);
                action = Act.ShapedPot;
                detail = $"The spare fruit will spoil at hour {shelf[spare].Food.SpoilsAt}. Spent an hour shaping " +
                    $"a pot from bank clay at ({clay.X}, {clay.Y}). It needs a full hour to dry before firing.";
            }
            else if (pot.FiredAt == null)
            {
                if (pot.MakerId != p.Id || tick - pot.ShapedAt < 2) continue;
                var fuel = KilnFuel(index, out int? savedAt);
                camp = camps[index];
                pot = pot with { FiredAt = tick, Fuel = fuel, CharcoalAt = savedAt };
                action = Act.FiredPot;
                string firing = savedAt != null
                    ? $"Lit shavings by friction and used the charcoal banked at hour {savedAt}. "
                    : camp.Workshop?.Kiln != null
                        ? "Lit shavings by friction and banked charcoal from the spare pole in the kiln. "
                        : "I shaved the spare pole, lit the shavings by friction and burned the rest in a pit. ";
                detail = $"Spent an hour firing the pot I shaped at hour {pot.ShapedAt}. " + firing + Origin(fuel);
            }
            else
            {
                var portion = shelf[spare];
                campWork.Add(index, camp.Shelter!);
                camp = camp with { Reserve = [.. shelf[..spare], .. shelf[(spare + 1)..]] };
                pot = pot with { SealedAt = tick, Portion = portion };
                action = Act.SealedPot;
                string source = portion.GathererId == p.Id ? "I" : people[portion.GathererId].Name;
                string maker = pot.MakerId == p.Id ? "I" : people[pot.MakerId].Name;
                detail = $"Spent an hour sealing the fruit {source} stored at hour {portion.DepositedAt} " +
                    $"in the pot {maker} fired at hour {pot.FiredAt}. " +
                    (portion.TradedAt != null ? $"Picked at hour {portion.Food.PackedAt}. " : "") +
                    $"It will keep until hour {pot.SpoilsAt} instead of hour {portion.Food.SpoilsAt}.";
            }

            camps[index] = camp with { Pot = pot };
            RecordPot(p.Id, camp.Site, action, pot, detail);
            people[p.Id] = p with
            {
                Goal = new(action, detail, tick, pot.Portion?.Food.PatchId),
                Fatigue = p.Fatigue + 1,
                LastPotFiredAt = rules.HasWorkshops && action == Act.FiredPot ? tick : p.LastPotFiredAt
            };
        }
    }

    private void RecordPot(int id, Cell site, Act action, ClayPot pot, string detail, CropSource? lost = null) =>
        events.Add(new Incident(tick, id, action, detail, pot.Portion?.Food.PatchId)
        {
            CampSite = site,
            Pot = pot,
            Crop = lost,
            Tree = action == Act.FiredPot ? pot.Fuel!.Tree : null
        });

    private Camp BreakPot(Camp camp, Person? eater = null)
    {
        var pot = camp.Pot!;
        string cause = eater != null ? "The shelf was empty. I cracked the pot open for a meal."
            : camp.IsRuin(tick) ? "The camp fell to ruin and the pot broke."
            : !camp.Shelter!.Covered ? "The roof gave way and the pot broke."
            : $"The pot cracked and the fruit spoiled at hour {pot.SpoilsAt}.";
        string fruit = pot.Portion is { } portion
            ? $" Fruit picked at hour {portion.Food.PackedAt}, sealed at hour {pot.SealedAt}." +
                (eater == null ? " Lost it uneaten." : "") : "";
        string maker = eater?.Id == pot.MakerId ? "I" : people[pot.MakerId].Name;
        RecordPot(eater?.Id ?? pot.MakerId, camp.Site, Act.BrokePot, pot,
            $"{cause} {maker} shaped it at hour {pot.ShapedAt}.{fruit}", eater == null ? pot.Portion?.Food.Crop : null);
        return camp with { Pot = null };
    }
}
