namespace Firmament.Core;

public sealed record SteamTrial(int WorkerId, int Tick, CampPole Fuel);

public sealed partial class World
{
    // The lid is loose. This experiment shows motion, not a working engine.
    private bool TryLiftLid(int index, Camp camp, Person worker)
    {
        if (camp.Pot is not { FiredAt: int fired, Portion: null, Trial: null } pot || fired >= tick ||
            camp.Workshop?.Kiln == null || RoofDue(camp.Shelter!) ||
            pot.MakerId != worker.Id && !KnowsPractice(worker, Act.LiftedLid) ||
            FreshAtLaunch(camp.Site) is not { } water ||
            PeopleAt(camp.Site).Any(p => !p.Dead && p.Base?.Site == camp.Site && MealDue(p)) ||
            camp.Workshop.Kiln.Fuel == null && !HasSpare(index)) return false;

        var pole = KilnFuel(index, out int? savedAt);
        camps[index] = camps[index] with { Pot = pot with { Trial = new(worker.Id, tick, pole) } };
        string fuel = savedAt is int saved ? $"charcoal saved at hour {saved}" : "a spare pole";
        FinishPractice(index, worker, Act.LiftedLid,
            $"I spent an hour heating water from {BoatPoint(water)} in the empty pot fired at hour {fired}. " +
            $"Steam lifted the loose lid. It fell when I took the pot off the fire. I used {fuel}. {Origin(pole)}");
        return true;
    }

    private static void ValidateSteam(Snapshot state)
    {
        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.Pot is not { Trial: { } trial } pot) continue;
            if (!state.Level.HasSteamTrials || pot.FiredAt is not int fired || fired >= trial.Tick ||
                trial.Tick > state.Tick || trial.Tick >= pot.SealedAt ||
                trial.Fuel == null || trial.Fuel.StoredAt >= trial.Tick ||
                (uint)trial.Fuel.SupplierId >= state.People.Length || (uint)trial.WorkerId >= state.People.Length ||
                state.People[trial.WorkerId] is not { } worker || worker.Dead && worker.Goal.Since <= trial.Tick ||
                PracticeOf(worker, Act.LiftedLid)?.FirstUse is not int first || first > trial.Tick)
                throw new InvalidDataException($"Invalid steam trial at hour {trial.Tick}.");
        }
    }
}
