namespace Firmament.Core;

// Home anchors the founding map and any roof built there. A base is a
// commitment to return to a particular bed, not a transfer of those assets.
public record CampBase(Cell Site, int PatchId, int Since)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RepairBy { get; init; }
}

public sealed partial class World
{
    private const int MaxWaterWalk = 4;
    private static bool UsesCamp(Act action) =>
        action is Act.Camped or Act.Adopt or Act.Sleep or Act.SleepUnderRoof or Act.Waycamp or Act.TimberStop;

    private Decision? SettleAfterMeal(Person person)
    {
        if (person.Goal is not { Code: Act.Ate, PatchId: int patch } || Frontier.InVale(person.At) ||
            !FreeToSettle(person) || !AllowsCamp(person.At) || rules.HasTownCenters && IsFarmland(person.At) ||
            person.Memory.FirstOrDefault(s => s.PatchId == patch && s.Tick == tick) is not { } food)
            return null;

        var (stay, why) = AssessBase(person, food);
        if (!stay) return null;
        var camp = FindCamp(person.At);
        if (camp?.Debris != null || camp?.LastClearance?.Tick == tick) return null;
        if (camp is null or { Uses: 0 } && people.Any(p => p.Home == person.At)) return null;
        var bed = camp == null ? frontier!.Bed(person.At) : camp.Shelter!;
        string prospect = "There's a shared roof here.";
        if (!bed.Covered)
        {
            bool beam = bed.Parts.Any(p => p.Kind == PartKind.Beam);
            if (person.Lesson == null && !beam && bed.Forks.Length < 2) return null;
            // Two supports, a beam and a covering. A stored pole can replace a lost covering.
            int wood = bed.Branches + (bed.Gathered ? 1 : 0);
            if (bed.Forks.Length + bed.Parts.Length + wood < 4 && !(beam && camp?.Woodpile is { Length: > 0 }))
                return null;
            prospect = person.Lesson != null ? "I know how to cover this bed and there's enough wood here." :
                beam ? "There's an old beam to study and enough wood to cover it." :
                "There are two tree forks to study and enough wood for a roof.";
        }

        return () => (AdoptBase(person, patch, $"I ate here last hour. My bed at home was open. {prospect} " +
            $"Spent an hour settling at ({person.At.X}, {person.At.Y}). {why}"), null);
    }

    private (bool Stay, string Why) AssessBase(Person person, Sighting food)
    {
        var patch = patches[food.PatchId];
        if (food.Portions == 0) return (false, $"{patch.Name} is empty.");

        var water = WaterRoute(person);
        if (water == null || water.Value.Distance > MaxWaterWalk)
            return (false, $"No known fresh water within {MaxWaterWalk} steps.");

        var home = Valley.Route(terrain, person, Residence(person), 0, Wraps);
        int distance = water.Value.Distance;
        if (home is { } walk && 2 * distance >= walk.Distance)
            return (false, "A round trip for water takes at least as long as walking home.");
        string source = distance == 0 ? "beside the bed" : $"{Steps(distance)} away";
        string returnTrip = home is { } route ? $"Home is {Steps(route.Distance)} away." : "I don't know a way home.";
        return (true, $"{Portions(food.Portions)} left at {patch.Name}. Fresh water {source}. " +
            $"{returnTrip} I'll come back here to sleep.");
    }

    private Person ChooseBase(Person person, int patch, string work)
    {
        if (!AllowsCamp(person.At))
            return SetGoal(person with { Trek = null }, Act.RestedOnTrail,
                $"I stopped on the bridge at {BoatPoint(person.At)}. There's no ground for a bed here.");
        if (rules.HasTownCenters && IsFarmland(person.At))
            return SetGoal(person, Act.Camped, "I rested at the edge of the field. I can't clear a bed here.",
                campSite: person.At);
        var (stay, why) = AssessBase(person, KnownFruit(person, patch));
        return stay ? AdoptBase(person, patch, $"{work} {why}") :
            SetGoal(person, Act.Camped, $"{work} One stop only. {why}", campSite: person.At);
    }

    private Person AdoptBase(Person person, int patch, string reason)
    {
        if (person.Base is { } old)
            Record(person, Act.Leave, $"Left the bed at ({old.Site.X}, {old.Site.Y}) for the new food and water here.",
                old.PatchId, old.Site);
        var camp = new CampBase(person.At, patch, tick);
        return SetGoal(person with { Base = camp }, Act.Adopt, reason, patch, camp.Site);
    }

    private Person ReconsiderCamp(Person person, CampBase camp, ref List<Incident>? observations)
    {
        var sight = PriorSighting(person, camp.Site);
        var food = KnownFruit(person, camp.PatchId);
        bool empty = food.Portions == 0 && (food.Tick == tick || rules.HasSharedCamps);
        bool ruined = sight?.Ruins == true;
        if (rules.HasSharedCamps && person.At.Distance(camp.Site, Wraps) <= 1)
            ruined = RequiredCamp(camp.Site).IsRuin(tick);
        if (!ruined && (!empty || sight?.Roofed == true || WaitingForOrchard(camp)))
            return camp.RepairBy == null ? person : person with { Base = camp with { RepairBy = null } };

        if (rules.HasTowns && WaitForRepairs(person, camp) is { } repair)
        {
            if (camp.RepairBy == null)
                (observations ??= []).Add(new(tick, person.Id, Act.AwaitedRepair,
                    $"Our roof is open and I last saw the tree empty. I'll give the neighbors until hour {repair.RepairBy} to put things right.",
                    camp.PatchId)
                { CampSite = camp.Site });
            return person with { Base = repair };
        }

        string why = empty ? $"Found {patches[camp.PatchId].Name} empty." : "Only the stone ring remains.";
        if (rules.HasSharedCamps && ruined) why = "Only the stone ring remains.";
        else if (empty && food.Tick < tick) why = $"I last saw {patches[camp.PatchId].Name} empty and remember no roof.";
        (observations ??= []).Add(new(tick, person.Id, Act.Leave, $"{why} Giving up the bed at ({camp.Site.X}, {camp.Site.Y}). " +
            "I'll return to my old home for rest.", camp.PatchId)
        { CampSite = camp.Site });
        return person with { Base = null };
    }

    private bool WaitingForOrchard(CampBase camp) =>
        rules.HasOutposts && patches[camp.PatchId].Orchard is { } orchard && tick < orchard.RipeAt;

    private Person ReturnToCamp(Person person, CampBase camp)
    {
        var site = camp.Site;
        var food = KnownFruit(person, camp.PatchId);
        bool waiting = WaitingForOrchard(camp);
        bool forRoof = rules.HasSharedCamps && food.Portions == 0 && !waiting;
        if (person.At != site)
        {
            if (Valley.Route(terrain, person, site, 0, Wraps) is not { } walk)
                return RestAwayFromHome(person, site);
            var action = forRoof ? Act.ReturnToRoof : Act.ReturnToCamp;
            var walker = person with { At = walk.Step };
            if (KeepsGoal(walker, action, camp.PatchId)) return walker;
            string why = waiting ? "The orchard is still growing beside the bed." :
                forRoof ? $"I last saw the tree empty at hour {food.Tick}. I'm going back for the roof." :
                $"I remember fruit at {patches[camp.PatchId].Name} and water nearby.";
            return SetGoal(walker, action,
                $"Heading back to ({site.X}, {site.Y}), {Steps(walk.Distance)} along my trail. {why}", camp.PatchId);
        }

        int index = CampIndex(site);
        if (rules.HasSharedCamps && WorkAtCamp(person, index) is { } working) return working;
        if (person.Fatigue < Tired && person.Goal.Code is not (Act.Sleep or Act.SleepUnderRoof))
        {
            if (KeepsGoal(person, forRoof ? Act.UnderRoof : Act.AtCamp)) return person;
            return waiting ? SetGoal(person, Act.AtCamp, "Waiting for the first fruit in the orchard.") :
                forRoof ? SetGoal(person, Act.UnderRoof, "The tree was empty. The roof is still here.") :
                SetGoal(person, Act.AtCamp, $"Staying near {patches[camp.PatchId].Name} and fresh water.");
        }

        bool covered = camps[index].Shelter?.Covered == true;
        if (rules.HasConstruction && covered && camps[index].Windbreak?.Fitted is { } seal &&
            seal.Tick < tick && seal.Tick >= camps[index].Shelter!.Parts[^1].Tick)
        {
            var sheltered = person with { Fatigue = Math.Max(0, person.Fatigue - 1 - 16) };
            return sheltered.Fatigue == 0
                ? SetGoal(sheltered, Act.Rested, "Woke behind the glazed brick wall with no fatigue.")
                : SetGoal(sheltered, Act.SleepUnderRoof, $"Behind the brick wall glazed at hour {seal.Tick}. " +
                    "Recovering sixteen fatigue per hour.", camp.PatchId, site, glazedAt: seal.Tick);
        }
        bool warm = covered && rules.HasHouseholdCrafts && CurrentSeason == Season.Winter && WarmBed(site);
        var walls = covered ? camps[index].Shelter?.Dwelling : null;
        int recovery = warm || walls?.Door != null ? 16 : walls?.Mud != null ? 14 : covered ? 12 : 8;
        int fatigue = Math.Max(0, person.Fatigue - 1 - recovery);
        var rested = person with { Fatigue = fatigue };
        if (covered)
            return fatigue == 0
                ? SetGoal(rested, Act.Rested, "Woke under the shared roof with no fatigue.")
                : SetGoal(rested, Act.SleepUnderRoof, warm
                    ? $"Beside the winter hearth at {BoatPoint(site)}. Recovering sixteen fatigue per hour."
                    : walls?.Door != null ? $"Behind the door at {BoatPoint(site)}. Recovering sixteen fatigue per hour."
                    : walls?.Mud != null ? $"Inside the mud walls at {BoatPoint(site)}. Recovering fourteen fatigue per hour."
                    : $"Under the shared roof at ({site.X}, {site.Y}). Recovering twelve fatigue per hour.",
                    camp.PatchId, site);
        return fatigue == 0
            ? SetGoal(rested, Act.Rested, "Woke at the cleared bed with no fatigue.")
            : SetGoal(rested, Act.Sleep, $"Sleeping on the cleared ground at ({site.X}, {site.Y}). " +
                "Recovering eight fatigue per hour.", camp.PatchId, site);
    }

    private void RestoreMigration(Incident e, Cell site, CampBase?[] bases)
    {
        var person = people[e.PersonId];
        if (!rules.CanMigrate || e.PatchId is not int patch ||
            !person.Memory.Any(s => s.PatchId == patch))
            throw new InvalidDataException($"Invalid migration at hour {e.Tick}.");

        if (e.Code == Act.Adopt)
        {
            // Later exploration can shorten this walk. Reject a claim that
            // even the complete recorded trail cannot support.
            var water = WaterRoute(person with { At = site });
            if (water == null || water.Value.Distance > MaxWaterWalk)
                throw new InvalidDataException($"No known water for {person.Name}'s camp.");
            bases[e.PersonId] = new(site, patch, e.Tick);
            return;
        }
        if (e.Code is not (Act.Leave or Act.Sleep or Act.SleepUnderRoof) || bases[e.PersonId] is not { } camp ||
            camp.Site != site || camp.PatchId != patch || camp.Since >= e.Tick)
            throw new InvalidDataException($"Unknown base for {person.Name} at hour {e.Tick}.");
        if (e.Code == Act.Leave) bases[e.PersonId] = null;
    }
}
