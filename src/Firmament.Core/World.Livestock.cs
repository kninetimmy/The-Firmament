namespace Firmament.Core;

// Keep the feeding that made this load possible, even if the herd is later lost.
public sealed record GoatPack(int KeeperId, int FedAt, int GrewAt);

public sealed partial class World
{
    private static bool IsLivestockEvent(Act code) => code is >= Act.LedPackGoat and <= Act.EmptyPack;

    // A breeding herd can spare the buck while the doe stays with the young.
    // Commit the work and fodder on sight, before meal claims settle.
    private Person LeadPackGoat(Person p, int patchId)
    {
        int index = LocalWorkCamp(p);
        if (index < 0 || camps[index] is not { Herd: { Count: >= 3 } herd } camp ||
            tick - herd.FedAt >= HerdFeedHours || (camp.Reserve?.Length ?? 0) > ReserveCapacity - 2 ||
            KnownFruit(p, patchId).Portions < 3 || p.At.Distance(patches[patchId].Site, Wraps) != 1)
            return p;

        var handler = p with { Fatigue = p.Fatigue + 1 };
        if (!biosphere!.Browse(p.At, 1))
        {
            Record(p, Act.EmptyPack, "No browse for the buck's work ration. I'll gather by hand.", patchId, p.At);
            return handler;
        }

        campWork.Add(index, camp.Shelter!);
        return SetGoal(handler, Act.LedPackGoat,
            $"A kid joined the herd at hour {herd.GrewAt}. {people[herd.KeeperId].Name} fed the herd at hour {herd.FedAt}. " +
            $"Gave the buck one extra ration of browse and led him to {patches[patchId].Name}.", patchId, p.At);
    }

    // Leave the gatherer's ordinary load and the last portion on the tree.
    private Patch LoadPackGoat(Person p, Patch patch)
    {
        if (patch.Portions < 3)
        {
            Record(p, Act.EmptyPack,
                $"After earlier claims only {Portions(patch.Portions)} remained at {patch.Name}. The buck came back empty.",
                patch.Id, p.At);
            return patch;
        }

        int index = CampIndex(p.At);
        var herd = camps[index].Herd!;
        var extra = new CampPortion(p.Id, new(patch.Id, tick, tick))
        {
            GoatPack = new(herd.KeeperId, herd.FedAt, herd.GrewAt)
        };
        Deposit(index, extra, workReserved: true);
        Record(p, Act.GoatHaul,
            $"The buck carried one portion from {patch.Name} to {BoatPoint(p.At)} alongside mine. " +
            $"Two portions in one hour. Left {Portions(patch.Portions - 2)} on the tree.", patch.Id, p.At);
        return patch with { Portions = patch.Portions - 1 };
    }
}
