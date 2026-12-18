namespace Firmament.Core;

public partial record Person
{
    // Replay rebuilds this sighting. A storm at home is news only on return.
    internal bool SawHomeRoof { get; init; }
}

public sealed partial class World
{
    private bool FreeToSettle(Person p) =>
        p.Goal.Since == tick - 1 && p.Base == null && p.TimberFrom == null && p.Boat is not { WorkLeft: > 0 } &&
        p.Fatigue < Tired && Adult(p, tick) && ChildOf(p.Id, tick) == null &&
        !(rules.HasHomesteads ? p.SawHomeRoof : shelters![p.PlotId].Covered);

    private Decision? JoinFamilyCamp(Person person)
    {
        if (person.Goal.Code is not (Act.Ate or Act.Rested or Act.VisitFamily) ||
            person.BornAt is not > 0 || person.ParentId == null || !FreeToSettle(person))
            return null;

        // A new caregiver takes over only after the previous one dies.
        var kin = people[CarerId(person)];
        if (kin.Dead || kin.Base?.Site != kin.At || kin.At.Distance(person.At, Wraps) > 1) return null;

        // A replay fork rebuilds the site index at the end of its first hour.
        var camp = campIndexes.TryGetValue(kin.At, out int index) ? camps[index] :
            camps.Single(c => c.Site == kin.At);
        if (camp.IsRuin(tick) || camp.Shelter?.Covered != true) return null;

        // Waking up next door is a reason to go and look. Food on the far
        // side of the roof only becomes visible after the walk.
        if (person.Goal.Code == Act.Rested && person.At == Residence(person) && person.At != kin.At)
            return () => (SetGoal(person with { At = kin.At }, Act.VisitFamily,
                $"My bed is uncovered. I see {kin.Name} under the roof next door. I'll check for food and water there.",
                campSite: kin.At), null);
        if (person.At != kin.At || person.Goal.Code == Act.Rested) return null;

        var fruit = person.Goal.Code == Act.VisitFamily ? FruitInReach(person) :
            person.Memory.FirstOrDefault(s => s.PatchId == person.Goal.PatchId && s.Tick == tick);
        if (fruit is not { Portions: > 0 } ||
            Valley.ToWater(terrain, person, frontier) is not { Distance: <= MaxWaterWalk } water) return null;

        int patch = fruit.PatchId;
        string visit = person.Goal.Code == Act.VisitFamily ? "I walked over from my uncovered bed." : "I ate here last hour.";
        string relation = person.Caregiver == null ? "my parent" : "my former caregiver";
        string source = water.Distance == 0 ? "beside the bed" : $"{Steps(water.Distance)} away";
        var home = new CampBase(person.At, patch, tick);
        return () => (SetGoal(person with { Base = home }, Act.Adopt,
            $"Joined {kin.Name}, {relation}, under the shared roof at ({home.Site.X}, {home.Site.Y}). " +
            $"{visit} {Evidence(patches[patch], fruit)} Fresh water {source}.",
            patch, home.Site), null);
    }
}
