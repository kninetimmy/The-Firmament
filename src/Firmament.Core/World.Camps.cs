namespace Firmament.Core;

// The observer keeps the founding record. Even a fresh sighting conveys
// neither the builder's identity nor a route to any other site.
public record Camp(Cell Site, int BuilderId, int Founded, int LastUsed, int Uses, int DecayHours)
{
    public bool IsRuin(int hour) => hour - LastUsed >= DecayHours;
}

public record CampSight(Cell Site, int Tick, bool Ruins);

public sealed partial class World
{
    private const int RememberCampHours = 48;
    private readonly List<Camp> camps = [];

    private Person MakeCamp(Person person)
    {
        var site = person.At;
        var camp = camps.Find(c => c.Site == site);
        bool cleared = camp != null && !camp.IsRuin(tick);
        string work = cleared ? "Reused the cleared bed" : "Cleared stones to the edge of a sleeping place";
        int rest = cleared ? 8 : 4;
        return SetGoal(person with { Fatigue = person.Fatigue - 1 - rest }, "Camped",
            $"Tired after eating far from home. {work} at ({site.X}, {site.Y}). " +
            $"Spent an hour here and recovered {rest} fatigue.", campSite: site);
    }

    private void UseCamp(Cell site, int personId, int hour)
    {
        int index = camps.FindIndex(c => c.Site == site);
        if (index < 0)
        {
            int decay = frontier!.Terrain(site) switch
            {
                'm' or 'f' => 48,
                'd' or 's' => 120,
                _ => 72
            };
            camps.Add(new(site, personId, hour, hour, 1, decay));
            return;
        }
        var camp = camps[index];
        camps[index] = camp with { LastUsed = hour, Uses = camp.Uses + 1 };
    }

    private void VisitCamps()
    {
        // Commit in person order. Two sleepers on the same ground leave one ring.
        foreach (var p in people)
            if (p.Goal.Action == "Camped" && p.Goal.Since == tick)
                UseCamp(p.At, p.Id, tick);

        if (camps.Count == 0) return;
        foreach (var p in people)
        {
            List<CampSight>? memories = null;
            foreach (var camp in camps)
            {
                var old = p.Sites?.FirstOrDefault(s => s.Site == camp.Site);
                if (p.At.Distance(camp.Site) <= 1)
                {
                    bool ruins = camp.IsRuin(tick);
                    if (old?.Ruins != ruins && !(p.Goal.Action == "Camped" && p.At == camp.Site))
                    {
                        string place = $"({camp.Site.X}, {camp.Site.Y})";
                        if (ruins)
                            Record(p, "Found ruins", $"Only a ring of stones at {place}. Who cleared this ground?", null);
                        else
                            Record(p, "Saw camp", $"A sleeping place edged with stones at {place}.", null);
                    }
                    (memories ??= []).Add(new(camp.Site, tick, ruins));
                }
                else if (old != null && tick - old.Tick < RememberCampHours)
                    (memories ??= []).Add(old);
            }
            if (memories != null || p.Sites != null)
                people[p.Id] = p with { Sites = memories?.ToArray() };
        }
    }

    private void RestoreCampUse(Incident use, Goal previous)
    {
        if (rules != Frontier.Rules || use.Kind != "Camped" || use.CampSite is not { } site ||
            !Frontier.Contains(site) || Frontier.InVale(site) || people[use.PersonId].Trail?.Contains(site) != true ||
            previous.Action != "Ate" || previous.Since != use.Tick - 1 || previous.PatchId is not int patch ||
            patches[patch].Site.Distance(site) > 1)
            throw new InvalidDataException($"Invalid camp use at hour {use.Tick}.");
        UseCamp(site, use.PersonId, use.Tick);
    }

    private void CheckCamps(Snapshot saved)
    {
        if ((rules == Frontier.Rules) != (saved.Camps != null) ||
            (saved.Camps != null && !camps.SequenceEqual(saved.Camps)))
            throw new InvalidDataException("Saved camps disagree with their history.");
        foreach (var p in people)
        {
            if (p.Sites == null) continue;
            var seen = new HashSet<Cell>();
            if (p.Sites.Length == 0) throw new InvalidDataException($"Empty list of camp sightings for {p.Name}.");
            foreach (var sight in p.Sites)
            {
                if (sight == null || !seen.Add(sight.Site) ||
                    camps.Find(c => c.Site == sight.Site) is not { } camp ||
                    sight.Tick < camp.Founded || saved.Tick - sight.Tick is < 0 or >= RememberCampHours ||
                    p.Trail?.Any(c => c.Distance(sight.Site) <= 1) != true ||
                    (sight.Tick >= camp.LastUsed && sight.Ruins != camp.IsRuin(sight.Tick)))
                    throw new InvalidDataException($"Invalid camp sighting for {p.Name}.");
            }
        }
    }
}
