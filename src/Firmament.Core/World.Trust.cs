namespace Firmament.Core;

// The last direct experience with each person can replace an earlier grievance.
public record Encounter(int OtherId, int Tick, Act Code, bool Refused)
{
    public Act Code { get; } = Code;
    public string Action { get; init; } = Code.Label();
}

public sealed partial class World
{
    private Person RememberEncounter(Person p, Person other, Act action, bool refused = false)
    {
        if (!rules.HasTrust || p.Id == other.Id) return p;
        var prior = p.Encounters ?? [];
        return p with
        {
            Encounters = [.. prior.Where(e => e.OtherId != other.Id), new(other.Id, tick, action, refused)]
        };
    }

    private static Encounter? Recall(Person p, int other) =>
        p.Encounters?.FirstOrDefault(e => e.OtherId == other);

    private string Account(Encounter e) => $"{people[e.OtherId].Name} {e.Action} at hour {e.Tick}.";

    // A past refusal by the keeper can cost the claimant a meal even if a
    // later election has changed the rule. They can see who is at the bed.
    private Encounter? RememberedRefusal(Person p, Camp camp, CampPortion[] stock)
    {
        if (stock is not [var portion] || portion.GathererId == p.Id ||
            camp.Mandate is not { } office || people[office.KeeperId].At != camp.Site ||
            Recall(p, office.KeeperId) is not { Refused: true } memory) return null;
        return memory;
    }
}
