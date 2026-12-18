namespace Firmament.Core;

public sealed partial class World
{
    private const string Offer = "Offered a share";
    private const string WaitForShare = "Waiting for a share";
    private const string Gave = "Shared food";
    private const string Received = "Received a share";

    // Only the last winner has a reason to offer. A claim can also be for
    // a hungry child, so the other adult must want food for themselves.
    private Person? FindRecipient(Person winner, Person[] claims, int first, int taken, int patchId)
    {
        if (!Adult(winner, tick)) return null;
        Person? candidate = null;
        for (int i = taken; i < claims.Length; i++)
        {
            var other = claims[(first + i) % claims.Length];
            if (!Adult(other, tick) || other.Hunger < Hungry || winner.At.Distance(other.At, Wraps) > 1) continue;
            if (!Frontier.HasTrust(rules)) return other;
            if (Recall(winner, other.Id) is not { } memory)
            {
                candidate ??= other;
                continue;
            }
            Record(winner, memory.Refused ? "Declined a share" : "Returned a favor",
                $"{Account(memory)} " + (memory.Refused ? "I won't offer a third." : "I'll offer a third."), patchId);
            if (!memory.Refused) return other;
        }
        return candidate;
    }

    private static string Offering(Person recipient, Patch patch) =>
        $"Took the last portion at {patch.Name}. Set aside a third for {recipient.Name}.";

    private static string Waiting(Person giver, Patch patch) =>
        $"{giver.Name} took the last portion at {patch.Name} and offered me a third. I'll wait here.";

    private static string Giving(Person recipient) =>
        $"Spent this hour giving {recipient.Name} the third of a portion I saved.";

    private static string Receiving(Person giver) => $"{giver.Name} shared a third of a portion.";

    private Person MealGoal(Person person, string action, Person other, int patchId, string reason)
    {
        events.Add(new Incident(tick, person.Id, action, reason, patchId) { MealPartnerId = other.Id });
        return person with { Goal = new Goal(action, reason, tick, patchId) { MealPartnerId = other.Id } };
    }

    private Person HandOver(Person person, Person other)
    {
        int patch = person.Goal.PatchId!.Value;
        if (person.Goal.Action == Offer) return MealGoal(person, Gave, other, patch, Giving(other));
        int hunger = person.Hunger - ShareSize;
        person = RememberEncounter(person, other, "shared a meal with me");
        return MealGoal(person with { Hunger = hunger }, Received, other, patch,
            $"{Receiving(other)} Hunger fell from {person.Hunger} to {hunger}.");
    }

    // The winner speaks first at harvest, but either person can act first
    // next hour. Match accounts by identity, not by order or displayed name.
    private void CheckExchanges(Dictionary<(int Hour, int Person), Incident> exchanges, int hour)
    {
        foreach (var e in exchanges.Values)
        {
            var person = people[e.PersonId];
            if (!Frontier.HasFoodSharing(rules) || !Adult(person, e.Tick) || e.PatchId is not int patch ||
                e.MealPartnerId is not int id || id == person.Id ||
                !exchanges.TryGetValue((e.Tick, id), out var other) ||
                other.MealPartnerId != person.Id || other.PatchId != patch)
                throw new InvalidDataException($"Unpaired food share for {person.Name} at hour {e.Tick}.");

            var partner = people[id];
            bool Matches(int when, string kind) => exchanges.TryGetValue((when, person.Id), out var entry) &&
                entry.Kind == kind && entry.MealPartnerId == id && entry.PatchId == patch;
            bool interrupted = partner.Dead && partner.Goal.Since == e.Tick + 1 ||
                person.Dead && person.Goal.Since == e.Tick + 1;
            bool valid = e.Kind switch
            {
                Offer => other.Kind == WaitForShare && (e.Tick == hour || interrupted || Matches(e.Tick + 1, Gave)) &&
                    e.Detail.StartsWith(Offering(partner, patches[patch]), StringComparison.Ordinal),
                WaitForShare => other.Kind == Offer && e.Detail == Waiting(partner, patches[patch]),
                Gave => other.Kind == Received && Matches(e.Tick - 1, Offer) && e.Detail == Giving(partner),
                Received => other.Kind == Gave && e.Detail.StartsWith(Receiving(partner), StringComparison.Ordinal),
                _ => false
            };
            if (!valid || e.Tick == hour && (person.Goal.Action != e.Kind || person.At.Distance(partner.At, Wraps) > 1 ||
                person.At.Distance(patches[patch].Site, Wraps) > 1 || e.Kind == WaitForShare && person.Hunger < Hungry ||
                e.Kind == Offer && person.Hunger >= Hungry))
                throw new InvalidDataException($"Invalid food share for {person.Name} at hour {e.Tick}.");
        }
    }
}
