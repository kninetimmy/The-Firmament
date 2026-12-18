namespace Firmament.Core;

// Home anchors the founding map and any roof built there. A base is a
// commitment to return to a particular bed, not a transfer of those assets.
public record CampBase(Cell Site, int PatchId, int Since);

public sealed partial class World
{
    private const int MaxWaterWalk = 4;
    private const string Adopt = "Adopted camp";
    private const string Leave = "Left camp";
    private const string Sleep = "Resting at camp";
    private static bool UsesCamp(string action) => action is "Camped" or Adopt or Sleep or Waycamp or TimberStop;

    private Person ChooseBase(Person person, int patch, string work)
    {
        Person Pass(string reason) => SetGoal(person, "Camped", $"{work} One stop only. {reason}", campSite: person.At);
        var food = person.Memory.Single(s => s.PatchId == patch);
        if (food.Portions == 0) return Pass($"{patches[patch].Name} is empty.");

        var water = Valley.ToWater(terrain, person, frontier);
        if (water == null || water.Value.Distance > MaxWaterWalk)
            return Pass($"No known fresh water within {MaxWaterWalk} steps.");

        var home = Valley.Route(terrain, person, Residence(person), 0, Wraps)
            ?? throw new InvalidOperationException($"No route back to {person.Name}'s cover.");
        int distance = water.Value.Distance;
        if (2 * distance >= home.Distance) return Pass("A round trip for water takes at least as long as walking home.");

        if (person.Base is { } old)
            Record(person, Leave, $"Left the bed at ({old.Site.X}, {old.Site.Y}) for the new food and water here.",
                old.PatchId, old.Site);
        var camp = new CampBase(person.At, patch, tick);
        string source = distance == 0 ? "beside the bed" : $"{Steps(distance)} away";
        return SetGoal(person with { Base = camp }, Adopt,
            $"{work} {Portions(food.Portions)} left at {patches[patch].Name}. Fresh water {source}. " +
            $"Home is {Steps(home.Distance)} away. I'll come back here to sleep.", patch, camp.Site);
    }

    private Incident? ReconsiderCamp(Person person, CampBase camp)
    {
        var sight = person.Sites?.FirstOrDefault(s => s.Site == camp.Site);
        var food = person.Memory.Single(s => s.PatchId == camp.PatchId);
        bool empty = food.Portions == 0 && (food.Tick == tick || rules.HasSharedCamps);
        bool ruined = sight?.Ruins == true;
        if (rules.HasSharedCamps && person.At.Distance(camp.Site, Wraps) <= 1)
            ruined = camps.Single(c => c.Site == camp.Site).IsRuin(tick);
        if (!ruined && (!empty || sight?.Roofed == true)) return null;

        string why = empty ? $"Found {patches[camp.PatchId].Name} empty." : "Only the stone ring remains.";
        if (rules.HasSharedCamps && ruined) why = "Only the stone ring remains.";
        else if (empty && food.Tick < tick) why = $"I last saw {patches[camp.PatchId].Name} empty and remember no roof.";
        return new Incident(tick, person.Id, Leave, $"{why} Giving up the bed at ({camp.Site.X}, {camp.Site.Y}). " +
            "I'll return to my old home for rest.", camp.PatchId)
        { CampSite = camp.Site };
    }

    private Person ReturnToCamp(Person person, CampBase camp)
    {
        var site = camp.Site;
        var food = person.Memory.Single(s => s.PatchId == camp.PatchId);
        bool forRoof = rules.HasSharedCamps && food.Portions == 0;
        if (person.At != site)
        {
            var walk = Valley.Route(terrain, person, site, 0, Wraps)
                ?? throw new InvalidOperationException($"No known route to {person.Name}'s camp.");
            string why = forRoof ? $"I last saw the tree empty at hour {food.Tick}. I'm going back for the roof." :
                $"I remember fruit at {patches[camp.PatchId].Name} and water nearby.";
            return SetGoal(person with { At = walk.Step }, forRoof ? "Returning to the roof" : "Returning to camp",
                $"Heading back to ({site.X}, {site.Y}), {Steps(walk.Distance)} along my trail. {why}", camp.PatchId);
        }

        int index = camps.FindIndex(c => c.Site == site);
        if (rules.HasSharedCamps && WorkAtCamp(person, index) is { } working) return working;
        if (person.Fatigue < Tired && person.Goal.Action != Sleep)
            return forRoof ? SetGoal(person, "Under the roof", "The tree was empty. The roof is still here.") :
                SetGoal(person, "At camp", $"Staying near {patches[camp.PatchId].Name} and fresh water.");

        bool covered = camps[index].Shelter?.Covered == true;
        int fatigue = Math.Max(0, person.Fatigue - 1 - (covered ? 12 : 8));
        var rested = person with { Fatigue = fatigue };
        if (covered)
            return fatigue == 0
                ? SetGoal(rested, "Rested", "Woke under the shared roof with no fatigue.")
                : SetGoal(rested, Sleep, $"Under the shared roof at ({site.X}, {site.Y}). Recovering twelve fatigue per hour.",
                    camp.PatchId, site);
        return fatigue == 0
            ? SetGoal(rested, "Rested", "Woke at the cleared bed with no fatigue.")
            : SetGoal(rested, Sleep, $"Sleeping on the cleared ground at ({site.X}, {site.Y}). " +
                "Recovering eight fatigue per hour.", camp.PatchId, site);
    }

    private void RestoreMigration(Incident e, Cell site, CampBase?[] bases)
    {
        var person = people[e.PersonId];
        if (!rules.CanMigrate || e.PatchId is not int patch ||
            !person.Memory.Any(s => s.PatchId == patch))
            throw new InvalidDataException($"Invalid migration at hour {e.Tick}.");

        if (e.Kind == Adopt)
        {
            // Later exploration can shorten this walk. Reject a claim that
            // even the complete recorded trail cannot support.
            var water = Valley.ToWater(terrain, person with { At = site }, frontier);
            if (water == null || water.Value.Distance > MaxWaterWalk)
                throw new InvalidDataException($"No known water for {person.Name}'s camp.");
            bases[e.PersonId] = new(site, patch, e.Tick);
            return;
        }
        if (e.Kind is not (Leave or Sleep) || bases[e.PersonId] is not { } camp ||
            camp.Site != site || camp.PatchId != patch || camp.Since >= e.Tick)
            throw new InvalidDataException($"Unknown base for {person.Name} at hour {e.Tick}.");
        if (e.Kind == Leave) bases[e.PersonId] = null;
    }
}
