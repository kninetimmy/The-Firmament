namespace Firmament.Core;

// An oral agreement belongs to one camp. Individual votes stay in the observer's journal.
public record Mandate(int KeeperId, int Since, int ForSharing, int Against)
{
    public bool Open => ForSharing > Against;
}

public sealed partial class World
{
    private const string Voted = "Voted for keeper";
    private const string Elected = "Elected keeper";
    private const string Released = "Released portion";
    private const string Protected = "Protected portion";
    private const string Dissolved = "Office ended";

    public static bool IsCouncilEvent(string kind) =>
        kind is Voted or Elected or Released or Protected or Dissolved or TaughtCustom or LearnedCustom;

    private void Convene(Person?[] partners)
    {
        for (int index = 0; index < camps.Count; index++)
        {
            var camp = camps[index];
            if (camp.Mandate != null || camp.Reserve is not { } stock) continue;
            var voters = people.Where(p => p.At == camp.Site && p.Base?.Site == camp.Site &&
                Adult(p, tick) && HasSpareHour(p) && partners[p.Id] == null &&
                p.TimberFrom == null && p.Ember == null && ChildOf(p.Id, tick) is not { Hunger: >= Hungry }).ToArray();
            if (voters.Length < 2) continue;

            // Voters can see the shelf and the tree beside it. Only the contributor
            // knows whether they expect to need their portion before it spoils.
            bool Keep(Person p) => p.Custom is { } custom ? !custom.ShareLast :
                stock.Length == 1 && stock[0].GathererId == p.Id &&
                patches[p.Base!.PatchId].Portions <= 1 && (long)tick + Hungry - p.Hunger - 1 < stock[0].Food.SpoilsAt;
            var protect = voters.Where(Keep).ToArray();
            var share = voters.Where(p => !Keep(p)).ToArray();
            // Each side puts forward a visible contributor, rotating equal candidates.
            Person Nominee(Person[] side)
            {
                int first = (int)(((long)seed + tick + camp.Founded) % side.Length);
                return side.Skip(first).Concat(side.Take(first))
                    .MaxBy(p => stock.Count(s => s.GathererId == p.Id))!;
            }
            var openCandidate = share.Length > 0 ? Nominee(share) : null;
            var closedCandidate = protect.Length > 0 ? Nominee(protect) : null;
            var keeper = (share.Length > protect.Length ? openCandidate : closedCandidate)!;
            string place = $"({camp.Site.X}, {camp.Site.Y})";
            foreach (var voter in voters)
            {
                bool keep = Keep(voter);
                var choice = (keep ? closedCandidate : openCandidate)!;
                string reason = voter.Custom is { } custom
                    ? $"{people[custom.TeacherId].Name} taught me this custom at hour {custom.LearnedAt}."
                    : keep ? "The tree is low. I'll need my portion before it spoils."
                    : stock.All(s => s.GathererId != voter.Id) ? "I may need a meal I didn't pick."
                    : stock.Length > 1 || patches[voter.Base!.PatchId].Portions > 1
                        ? "There is food to spare." : "My share would spoil before I need it.";
                string proposal = keep ? "protect the contributor's claim" : "share the last portion";
                people[voter.Id] = SetGoal(voter, Voted,
                    $"Spent an hour at {place}. I back {choice.Name} to {proposal}. {reason}", campSite: camp.Site);
            }

            var mandate = new Mandate(keeper.Id, tick, share.Length, protect.Length);
            camps[index] = camp.Use(tick) with { Mandate = mandate };
            string NamesOf(Person[] side) => side.Length == 0 ? "none" : string.Join(", ", side.Select(p => p.Name));
            string result = mandate.Open ? "passed" : "failed; the contributor keeps first claim";
            Record(keeper, Elected, $"At {place}, share the last portion? Motion {result}. " +
                $"For: {NamesOf(share)}. Against: {NamesOf(protect)}. " +
                $"{keeper.Name} will keep the rule here. Cost: {voters.Length} hours of work.", null, camp.Site);
        }
    }

    private void CloseOffices()
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Mandate is not { } mandate) continue;
            var keeper = people[mandate.KeeperId];
            if (camp.Shelter!.Covered && keeper.Base?.Site == camp.Site) continue;
            string reason = keeper.Dead ? "died" : keeper.Base?.Site != camp.Site ? "left the camp" : "lost the roof";
            Record(keeper, Dissolved, $"{keeper.Name} {reason}. The agreement at ({camp.Site.X}, {camp.Site.Y}) ended.",
                null, camp.Site);
            camps[i] = camp with { Mandate = null };
        }
    }

    // The keeper can apply a mandate only where both the request and stock are visible.
    private bool ShareLast(Camp camp, CampPortion portion, List<int> waiting, int first)
    {
        if (camp.Mandate is not { } mandate) return false;
        var keeper = people[mandate.KeeperId];
        if (keeper.At != camp.Site || keeper.Base?.Site != camp.Site ||
            keeper.Goal.Action is Sleep or "Resting" or "Out of leads") return false;
        var owner = people[portion.GathererId];
        var claimant = waiting.FirstOrDefault(id => id != owner.Id, -1);
        if (claimant < 0) return false;
        if (!mandate.Open)
            people[claimant] = RememberEncounter(people[claimant], keeper, "denied my request for food", refused: true);
        string ruling = mandate.Open ? $"Shared with {people[waiting[first]].Name}."
            : $"Kept for {owner.Name}, the contributor.";
        Record(keeper, mandate.Open ? Released : Protected,
            $"{people[claimant].Name} asked for the last portion at ({camp.Site.X}, {camp.Site.Y}). " +
            $"{owner.Name} stocked it at hour {portion.DepositedAt}. " +
            $"{keeper.Name} applied the vote of hour {mandate.Since}. {ruling}", null, camp.Site);
        return mandate.Open;
    }
}
