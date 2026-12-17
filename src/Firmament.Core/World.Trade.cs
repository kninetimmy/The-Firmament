namespace Firmament.Core;

public record Exchange(int BuyerId, int SellerId, Cell From, Cell To, Provision Food, CampPole? Pole);

public sealed partial class World
{
    private const string Bought = "Bought a pole";
    private const string Sold = "Sold a pole";
    private const string NoDeal = "Trade refused";

    // Only a visitor already here with trail food can make an offer. Both
    // parties commit the hour, even when the resident keeps the last pole.
    private bool TryTrade(Person buyer, Person seller, int index, TimberExpedition trip, Provision food)
    {
        var camp = camps[index];
        if (camp.IsRuin(tick) || !camp.Shelter!.Covered || camp.Woodpile == null ||
            campWork.ContainsKey(index) || food.SpoilsAt <= tick + 1) return false;

        var prior = Recall(seller, buyer.Id);
        string? refusal = camp.Woodpile.Length == 1 ? "We need our last pole for the roof."
            : camp.Reserve?.Length >= ReserveCapacity ? "There's no room for more food."
            : prior is { Refused: true } ? $"{Account(prior)} I won't trade with them."
            : null;
        var pole = refusal == null ? TakeSpare(index) : null;
        var exchange = new Exchange(buyer.Id, seller.Id, trip.From, camp.Site, food, pole);
        string offer = $"{buyer.Name} from ({trip.From.X}, {trip.From.Y}) offered a portion picked at hour " +
            $"{food.PackedAt} for a pole at ({camp.Site.X}, {camp.Site.Y}).";
        void Finish(Person actor, string action, string detail)
        {
            events.Add(new Incident(tick, actor.Id, action, detail, food.PatchId)
            {
                CampSite = camp.Site,
                Tree = pole?.Tree,
                Exchange = exchange
            });
            people[actor.Id] = actor with { Goal = new(action, detail, tick), Fatigue = actor.Fatigue + 1 };
        }

        if (refusal != null)
        {
            string why = $"{offer} {seller.Name} declined: {refusal} Both spent an hour. Nothing changed hands.";
            buyer = RememberEncounter(buyer, seller, "refused my offer", refused: true);
            Finish(buyer with { Expedition = trip with { Offered = true } }, NoDeal, why);
            Finish(seller, NoDeal, why);
            return true;
        }
        if (pole == null) throw new InvalidOperationException("Missing the agreed spare pole.");

        // Keep the original harvest hour and expiry. The reserve can lose
        // this meal to spoilage just like any other deposit.
        Deposit(index, new CampPortion(buyer.Id, food) { TradedAt = tick });
        var carrier = RememberEncounter(buyer, seller, "traded me a pole");
        var supplier = RememberEncounter(seller, buyer, "traded me food");
        Finish(carrier with { TimberFrom = pole.Tree, Expedition = null }, Bought,
            $"{offer} {seller.Name} agreed. I'll carry it home. {Origin(pole)}");
        Finish(supplier, Sold, $"{offer} We kept one pole. The fruit spoils at hour {food.SpoilsAt}. {Origin(pole)}");
        return true;
    }
}
