namespace Firmament.Core;

public sealed partial class World
{
    private const int HomelandDistance = 10;

    private static string ReserveRule(bool share) =>
        share ? "share the last portion" : "let the contributor claim the last portion first";

    private static string CustomVote(CampCustom custom) =>
        $"At ({custom.Origin.X}, {custom.Origin.Y}) the vote at hour {custom.VoteAt} was to {ReserveRule(custom.ShareLast)}.";

    private void RememberHomelands()
    {
        foreach (var p in people)
        {
            if (p.Base?.Site != p.At || p.Goal.Since != tick) continue;
            var camp = camps[campIndexes[p.At]];

            // A departing resident can read the keeper's marks here, not
            // consult the old camp's current agreement after arriving.
            if (p.Custom == null && p.Trek?.Since == tick && p.Trek.From == p.At &&
                camp.Tally is { } tally && tally.Vote.KeeperId != p.Id && camp.Shelter!.Covered)
            {
                var vote = tally.Vote;
                var custom = new CampCustom(vote.KeeperId, tick, p.At, vote.KeeperId, vote.Since, p.At, vote.Open);
                people[p.Id] = p with { Custom = custom };
                Record(p, Act.ReadTally, $"Before leaving I read the tally {people[vote.KeeperId].Name} marked " +
                    $"at hour {tally.MarkedAt}. {CustomVote(custom)}", null, p.At);
            }
            if (p.Custom is { } carried && carried.Site.Distance(p.At, Wraps) >= HomelandDistance)
            {
                if (p.Goal.Code == Act.Adopt)
                    Record(p, Act.CarriedCustom, $"I brought the rule I learned at hour {carried.LearnedAt}. " +
                        CustomVote(carried), null, p.At);
                if (p.Goal.Code == Act.Voted && camp.Mandate is { } local && local.Open != carried.ShareLast)
                    Record(p, Act.KeptCustom, $"{CustomVote(carried)} I voted for that here. " +
                        $"{local.ForSharing} for sharing, {local.Against} against. Here we {ReserveRule(local.Open)}.", null, p.At);
            }
            if (p.Goal.Code == Act.Refused && camp.Mandate is { Open: false } mandate &&
                Recall(p, mandate.KeeperId) is { Code: Act.DeniedFood } refusal && refusal.Tick == tick)
                DisputeClaim(p, camp, mandate);
        }
    }

    private void DisputeClaim(Person claimant, Camp camp, Mandate mandate)
    {
        var keeper = people[mandate.KeeperId];
        if (keeper.Base!.Since >= claimant.Base!.Since || keeper.Pressure != null ||
            keeper.Trek != null || keeper.Expedition != null || keeper.Voyage != null || keeper.Crossing != null ||
            keeper.Trip is { EndedAt: null } || tick - keeper.LastTrekAt < ReconsiderDays * 24) return;

        // The keeper saw the refusal too. Count only mouths and food in
        // sight, even when the newcomer remembers a shortage elsewhere.
        int nearby = people.Count(q => q.Id != keeper.Id && !q.Dead && !Dependent(q, tick) &&
            q.At.Distance(keeper.At, Wraps) <= 1);
        int portions = camp.Reserve?.Length ?? 0;
        foreach (int id in VisiblePatches(keeper.At, stackalloc int[5])) portions += patches[id].Portions;
        if (portions > nearby) return;
        people[keeper.Id] = keeper with { Pressure = new(keeper.At, tick, nearby, portions) };
        Record(keeper, Act.DisputedClaim, $"{claimant.Name} asked for the last portion. I turned them away " +
            $"under the vote of hour {mandate.Since}. I see {NeighborsSeen(nearby)} and " +
            $"{Portions(portions)}. I'll look for room elsewhere.", null, keeper.At);
    }
}
