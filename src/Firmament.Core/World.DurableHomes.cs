namespace Firmament.Core;

public sealed record Joinery(int PersonId, int Tick, CampPole? Pole);
public sealed record Dwelling(BankClayLoad? Mud = null, Joinery? Brace = null, Joinery? Door = null);

public sealed partial class World
{
    // In cold weather keep out the wind. Repeated repairs or a shared
    // sleeping space justify spending spare timber even without clay.
    private Decision? ImproveShelter(Person p, ShelterPlot bed, int index)
    {
        if (bed.Dwelling?.Door != null || RoofDue(bed) || !Adult(p, tick) || p.Provision != null ||
            p.Fatigue + 1 >= Tired || MealDue(p) || p.Illness != null) return null;
        bool cold = CurrentSeason == Season.Winter || p.LocalWeather == WeatherKind.Snow;
        bool repaired = bed.Parts[^1].Pole != null || index >= 0 && camps[index].LastDamage?.RoofLost == true;
        bool shared = ChildOf(p.Id, tick) != null || index >= 0 &&
            PeopleAt(bed.Site).Any(q => !q.Dead && q.Id != p.Id && q.Base?.Site == bed.Site);
        if (index >= 0 && shared && PeopleAt(bed.Site).Any(q => !q.Dead && q.Base?.Site == bed.Site && MealDue(q)))
            return null;

        if (!bed.Walled && (cold || shared) && BankClay(bed.Site) is { } bank)
        {
            return () =>
            {
                var home = (bed.Dwelling ?? new()) with { Mud = new(p.Id, bank, tick) };
                var reason = cold ? "The cold gets under the roof." : "We share this sleeping place.";
                return (Fit(p, bed, index, home, Act.PackedMud, $"{reason} Packed mud from {BoatPoint(bank)} " +
                    $"between the supports at {BoatPoint(bed.Site)} to keep the wind out.", null), null);
            };
        }

        bool door = bed.Dwelling?.Brace != null;
        if (door ? !bed.Walled || !cold && !shared : !repaired && !shared) return null;
        // Keep a repair piece. A private plot has only its own loose wood.
        bool loose = bed.Branches > 1 || bed.Branches > 0 && index >= 0 && camps[index].Woodpile != null;
        if (!loose && (index < 0 || !HasSpare(index))) return null;
        return () =>
        {
            var pole = loose ? null : RemoveSpare(index);
            var joint = new Joinery(p.Id, tick, pole);
            var home = bed.Dwelling ?? new();
            string work = door ? $"Hung a door from the brace fitted at hour {home.Brace!.Tick}. The walls now close against the wind." :
                (repaired ? "This roof has needed repairs." : "We sleep here together.") +
                $" Braced the beam at {BoatPoint(bed.Site)} so the covering lasts longer.";
            string material = pole == null ? "Used a fallen bough." : $"Used a spare pole. {Origin(pole)}";
            home = door ? home with { Door = joint } : home with { Brace = joint };
            var after = loose ? bed with { Branches = bed.Branches - 1 } : bed;
            return (Fit(p, after, index, home, door ? Act.HungDoor : Act.BracedHome, $"{work} {material}", pole), null);
        };
    }

    private Person Fit(Person p, ShelterPlot bed, int index, Dwelling home, Act action, string detail, CampPole? pole)
    {
        var after = bed with { Dwelling = home };
        if (index < 0) shelters![p.PlotId] = after;
        else campWork[index] = after;
        if (pole != null) return PoleWork(p, action, detail, bed.Site, pole);
        return SetGoal(p with { Fatigue = p.Fatigue + 1 }, action, detail, campSite: index < 0 ? null : bed.Site);
    }

    private static void ValidateHomes(Snapshot state)
    {
        var level = state.Level;
        bool Invalid(int id, int hour) => (uint)id >= state.People.Length || hour < 1 || hour > state.Tick ||
            state.People[id] is not { } p || !Adult(p, hour) || p.Dead && p.Goal.Since <= hour;
        bool InvalidJoint(Joinery joint) => Invalid(joint.PersonId, joint.Tick) || joint.Pole is { } pole &&
            (pole.StoredAt >= joint.Tick || (uint)pole.SupplierId >= state.People.Length);
        void Check(ShelterPlot? bed, bool shared = false)
        {
            if (bed?.ClaimReleasedAt is int left && (!level.HasAgingHomes || shared || left < 1 || left > state.Tick))
                throw new InvalidDataException($"Invalid claim release at {BoatPoint(bed.Site)}.");
            if (bed?.Dwelling is not { } home) return;
            if (!level.HasDurableHomes || home.Mud == null && home.Brace == null ||
                home.Mud is { } mud && (Invalid(mud.DiggerId, mud.DugAt) || !Frontier.Contains(mud.Bank, level.Wraps) ||
                    mud.Bank.Distance(bed.Site, level.Wraps) > 1) ||
                home.Brace is { } brace && InvalidJoint(brace) ||
                home.Door is { } door && (InvalidJoint(door) || !bed.Walled ||
                    home.Brace == null || door.Tick <= home.Brace.Tick || door.Tick <= home.Mud?.DugAt))
                throw new InvalidDataException($"Invalid dwelling at {BoatPoint(bed.Site)}.");
        }
        foreach (var bed in state.ShelterRows ?? []) Check(bed);
        foreach (var camp in state.CampRows ?? []) Check(camp?.Shelter, shared: true);
    }
}
