namespace Firmament.Core;

// An oral agreement belongs to one camp. Individual votes stay in the observer's journal.
public record Mandate(int KeeperId, int Since, int ForSharing, int Against)
{
    public bool Open => ForSharing > Against;
}

// A keeper can leave the count behind even after the agreement ends.
public record CouncilTally(int MarkedAt, Mandate Vote);

public sealed partial class World
{
    public static bool IsCouncilEvent(Act kind) =>
        IsTerritoryEvent(kind) ||
        kind is Act.BuiltTownHall or Act.BackedMainRoad or Act.ApprovedMainRoad or Act.LostTownHall ||
        kind is Act.Voted or Act.Elected or Act.Released or Act.Protected or Act.Dissolved or Act.TaughtCustom or
        Act.LearnedCustom or Act.MarkedTally or Act.ReadTally or Act.LostTally or
        Act.CarriedCustom or Act.KeptCustom or Act.DisputedClaim or Act.TaughtHeritage;

    private Decision? TallyDecision(Person p)
    {
        if (p.Fatigue >= Tired || p.TimberFrom != null ||
            p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof) return null;
        int index = LocalWorkCamp(p);
        if (index < 0) return null;
        var camp = camps[index];
        if (camp.Mandate is not { } vote || vote.KeeperId != p.Id || camp.Tally?.Vote == vote) return null;

        return () =>
        {
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Tally = new(tick, vote) };
            string rule = vote.Open ? "Share the last portion." : "The contributor has first claim.";
            return (SetGoal(p, Act.MarkedTally,
                $"Spent an hour cutting marks on a stick at ({camp.Site.X}, {camp.Site.Y}) for the vote at hour {vote.Since}. " +
                $"{vote.ForSharing} for sharing, {vote.Against} against. {rule}", campSite: camp.Site), null);
        };
    }

    private void Convene(Person?[] partners)
    {
        List<int> nearby = [];
        foreach (int index in campsToTend)
        {
            var camp = camps[index];
            if (camp.Mandate != null || MealStock(camp) is not { } stock) continue;
            var voters = ResidentsAtShelf(camp.Site, nearby).Where(p =>
                Adult(p, tick) && HasSpareHour(p) && partners[p.Id] == null &&
                p.TimberFrom == null && p.Ember == null && ChildOf(p.Id, tick) is not { Hunger: >= Hungry }).ToArray();
            if (voters.Length < 2) continue;

            // Voters can see the shelf and the tree beside it. Only the contributor
            // knows whether they expect to need their portion before it spoils.
            var tally = rules.HasTallies ? camp.Tally : null;
            var expiry = camp.Reserve == null ? camp.Pot!.SpoilsAt : stock[0].Food.SpoilsAt;
            bool Keep(Person p) => p.Custom is { } custom ? !custom.ShareLast :
                tally != null ? !tally.Vote.Open :
                stock.Length == 1 && stock[0].GathererId == p.Id &&
                patches[p.Base!.PatchId].Portions <= 1 && (long)tick + Hungry - p.Hunger - 1 < expiry;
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
                if (voter.Custom == null && tally != null)
                    Record(voter, Act.ReadTally,
                        $"Read the tally at {place} marked by {people[tally.Vote.KeeperId].Name} at hour {tally.MarkedAt} " +
                        $"for the vote at hour {tally.Vote.Since}.", null, camp.Site);
                string reason = voter.Custom is { } custom
                    ? $"{people[custom.TeacherId].Name} taught me this custom at hour {custom.LearnedAt}."
                    : tally != null ? $"I followed the marks here: {tally.Vote.ForSharing} for sharing, {tally.Vote.Against} against."
                    : keep ? "The tree is low. I'll need my portion before it spoils."
                    : stock.All(s => s.GathererId != voter.Id) ? "I may need a meal I didn't pick."
                    : stock.Length > 1 || patches[voter.Base!.PatchId].Portions > 1
                        ? "There is food to spare." : "My share would spoil before I need it.";
                string proposal = keep ? "protect the contributor's claim" : "share the last portion";
                people[voter.Id] = SetGoal(voter, Act.Voted,
                    $"Spent an hour at {place}. I back {choice.Name} to {proposal}. {reason}", campSite: camp.Site);
            }

            var mandate = new Mandate(keeper.Id, tick, share.Length, protect.Length);
            camps[index] = camp.Use(tick) with { Mandate = mandate };
            string NamesOf(Person[] side) => side.Length == 0 ? "none" : string.Join(", ", side.Select(p => p.Name));
            string result = mandate.Open ? "passed" : "failed; the contributor keeps first claim";
            Record(keeper, Act.Elected, $"At {place}, share the last portion? Motion {result}. " +
                $"For: {NamesOf(share)}. Against: {NamesOf(protect)}. " +
                $"{keeper.Name} will keep the rule here. Cost: {voters.Length} hours of work.", null, camp.Site);
        }
    }

    private void CloseOffices()
    {
        foreach (int i in campsToTend)
        {
            var camp = camps[i];
            if (camp.Mandate is not { } mandate) continue;
            var keeper = people[mandate.KeeperId];
            if (camp.Shelter!.Covered && keeper.Base?.Site == camp.Site) continue;
            string reason = keeper.Dead ? "died" : keeper.Base?.Site != camp.Site ? "left the camp" : "lost the roof";
            Record(keeper, Act.Dissolved, $"{keeper.Name} {reason}. The agreement at ({camp.Site.X}, {camp.Site.Y}) ended.",
                null, camp.Site);
            camps[i] = camp with { Mandate = null };
        }
    }

    // The keeper can apply a mandate only where both the request and stock are visible.
    private Person? AvailableKeeper(Camp camp, Mandate mandate)
    {
        var keeper = people[mandate.KeeperId];
        return keeper.At == camp.Site && keeper.Base?.Site == camp.Site &&
            keeper.Goal.Code is not (Act.Sleep or Act.SleepUnderRoof or Act.Resting or Act.OutOfLeads) ? keeper : null;
    }

    private bool ShareLast(Camp camp, CampPortion portion, List<int> waiting, int first)
    {
        if (camp.Mandate is not { } mandate || AvailableKeeper(camp, mandate) is not { } keeper) return false;
        var owner = people[portion.GathererId];
        var claimant = waiting.FirstOrDefault(id => id != owner.Id, -1);
        if (claimant < 0) return false;
        if (!mandate.Open)
            people[claimant] = RememberEncounter(people[claimant], keeper, Act.DeniedFood, refused: true);
        string ruling = mandate.Open ? $"Shared with {people[waiting[first]].Name}."
            : $"Kept for {owner.Name}, the contributor.";
        Record(keeper, mandate.Open ? Act.Released : Act.Protected,
            $"{people[claimant].Name} asked for the last portion at ({camp.Site.X}, {camp.Site.Y}). " +
            $"{owner.Name} stocked it at hour {portion.DepositedAt}. " +
            $"{keeper.Name} applied the vote of hour {mandate.Since}. {ruling}", null, camp.Site);
        return mandate.Open;
    }
}
