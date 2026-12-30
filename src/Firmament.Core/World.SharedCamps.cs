namespace Firmament.Core;

public sealed partial class World
{
    // One pair of hands can work on the span in an hour. The first eligible
    // resident in decision order reserves it; all decisions see the old bed.
    private readonly Dictionary<int, ShelterPlot> campWork = [];

    private int LocalWorkCamp(Person p)
    {
        if (p.Base?.Site != p.At || !Adult(p, tick)) return -1;
        int index = CampIndex(p.At);
        if (index < 0 || campWork.ContainsKey(index)) return -1;
        var camp = camps[index];
        return camp.Shelter?.Covered == true && !camp.IsRuin(tick) ? index : -1;
    }

    private Person? WorkAtCamp(Person person, int index)
    {
        if (person.Fatigue >= 2 * Tired || person.Goal.Code is Act.Sleep or Act.SleepUnderRoof ||
            campWork.ContainsKey(index) || camps[index].IsRuin(tick) || camps[index].Shelter is not { } bed) return null;
        if (camps[index].Debris != null) return null;
        if (person.Lesson == null)
            return rules.HasHomesteads && !bed.Covered && FamilyNeedsMet(person)
                ? StudyShelter(person, bed, shared: true) : null;
        if (bed.Work(person.Id, tick, shared: true) is not { } work) return null;
        campWork.Add(index, work.After);
        return SetGoal(person with { Fatigue = person.Fatigue + 1 }, work.Action, work.Detail, campSite: person.At);
    }

    private void DecayShelters(int hour)
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Shelter is not { } bed) continue;
            if (!camp.IsRuin(hour))
            {
                if (rules.HasAgingHomes && bed.Walled && hour - camp.LastUsed >= bed.WallHours)
                    camps[i] = camp with { Shelter = LoseWalls(bed, camp.Site) };
                continue;
            }
            if (rules.HasTerritories && camp.Territory is { Claims.Count: > 0 } territory)
                camps[i] = camp = LapseTerritory(camp, territory);
            if (rules.HasReclamation && (bed.Gathered || bed.Parts.Length > 0))
                camp = Collapse(camp, bed, hour);
            if (camp.Woodpile != null) LoseWoodpile(camp);
            if (camp.Freighter is { } ship)
            {
                Record(people[ship.BuilderId], Act.LostFreighter,
                    $"The port at {BoatPoint(camp.Site)} fell to ruin. Lost the frame started at hour {ship.StartedAt}.",
                    null, camp.Site);
                camps[i] = camp = camp with { Freighter = null };
            }
            if (camp.Windbreak is { } job)
                Record(people[job.Clay.DiggerId], Act.LostWindbreak,
                    $"The camp fell to ruin. Lost the windbreak work begun at hour {job.Clay.DugAt}.", null, camp.Site);
            if (camp.Blade is { } blade)
                events.Add(new Incident(hour, blade.Made.PersonId, Act.LostBlade,
                    $"The camp fell to ruin. Lost the copper blade made at hour {blade.Made.Tick}.")
                { CampSite = camp.Site, Blade = blade });
            if (!camp.Ore.IsDefaultOrEmpty)
                foreach (var load in camp.Ore)
                    Record(people[load.DiggerId], Act.LostRock,
                        $"Lost the load delivered at hour {load.DeliveredAt} when the workshop fell to ruin.", null, camp.Site);
            if (camp.Workshop is { } workshop)
                Record(people[workshop.BuilderId], Act.LostWorkshop,
                    $"The camp fell to ruin. Lost the pottery workshop opened at hour {workshop.BuiltAt}.", null, camp.Site);
            if (camp.Rack is { } rack)
                Record(people[rack.MakerId], Act.LostRack,
                    $"The camp fell to ruin. Lost the drying rack built at hour {rack.BuiltAt}.", null, camp.Site);
            if (camp.Tally is { } tally)
                Record(people[tally.Vote.KeeperId], Act.LostTally,
                    $"The camp at ({camp.Site.X}, {camp.Site.Y}) fell to ruin. The tally marked at hour {tally.MarkedAt} was lost.",
                    null, camp.Site);
            if (bed.Gathered || bed.Parts.Length > 0 || camp.Woodpile != null || camp.Tally != null ||
                camp.Rack != null || camp.Workshop != null || camp.Blade != null || camp.Windbreak != null)
                camps[i] = camp with
                {
                    Shelter = bed with { Gathered = false, Parts = [], Dwelling = null },
                    Woodpile = null,
                    Tally = null,
                    Rack = null,
                    Workshop = null,
                    Windbreak = null,
                    Blade = null,
                    Ore = default
                };
        }
    }

    private void RestoreCampWork(Incident e, Cell site, CampBase? camp, int last)
    {
        int index = camps.FindIndex(c => c.Site == site);
        if (!rules.HasSharedCamps || camp?.Site != site || camp.Since >= e.Tick ||
            last == 0 || last >= e.Tick || e.PatchId != null || index < 0 || camps[index].IsRuin(e.Tick) ||
            camps[index].Shelter?.Work(e.PersonId, e.Tick, shared: true) is not { } work ||
            e.Code != work.Action || e.Detail != work.Detail || !campWork.TryAdd(index, work.After))
            throw new InvalidDataException($"Invalid shared shelter work at hour {e.Tick}.");
        camps[index] = camps[index].Use(e.Tick) with { Shelter = work.After };
    }
}
