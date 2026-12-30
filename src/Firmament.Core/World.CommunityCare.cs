namespace Firmament.Core;

public sealed partial class World
{
    private bool TryProtectWater(int index, Camp camp, Person worker)
    {
        if (camp.Commons is not { CrowdedAt: int waste, CleanupDueSince: null } square ||
            tick - waste >= 24 || square.CleanedAt >= waste ||
            square.CleanedAt == null && !KnowsPractice(worker, Act.ProtectedWater) ||
            WaterRoute(worker) is not { Distance: 0 }) return false;

        string history = square.SickAt is int sick ? $"Someone fell ill here at hour {sick}. " :
            square.CleanedAt is int last ? $"We cleared this spot at hour {last}. " : "";
        camps[index] = camp with { Commons = square with { CleanedAt = tick, CrowdedAt = null } };
        FinishPractice(index, worker, Act.ProtectedWater,
            $"{history}Waste collected by the water at hour {waste}. " +
            "I spent an hour clearing it away before the next drink.");
        return true;
    }

    private bool TryNurseNeighbor(int index, Camp camp, Person worker)
    {
        // Leave the first free hour for the ordinary cleanup after a drinker falls ill.
        if (camp.Commons?.CleanupDueSince != null) return false;
        bool known = KnowsPractice(worker, Act.NursedNeighbor);
        int? cleaned = camp.Commons?.CleanedAt;
        if (!known && (cleaned == null || tick - cleaned >= IllnessHours)) return false;

        const int relief = 6;
        foreach (var patient in PeopleAt(camp.Site))
        {
            // A shortened illness has already had its hour of care.
            if (patient.Dead || patient.Illness is not { } illness ||
                illness.Until - illness.Since != IllnessHours || illness.Until - tick <= relief ||
                !known && (illness.Site != camp.Site || illness.Since >= cleaned)) continue;

            people[patient.Id] = patient with { Illness = illness with { Until = illness.Until - relief } };
            string evidence = known ? "" : $" Clearing the water at hour {cleaned} wasn't enough.";
            FinishPractice(index, worker, Act.NursedNeighbor,
                $"{patient.Name} has been sick since hour {illness.Since}.{evidence} " +
                $"I spent an hour tending {patient.Name} under the roof. Recovery is {relief} hours nearer.");
            return true;
        }
        return false;
    }
}
