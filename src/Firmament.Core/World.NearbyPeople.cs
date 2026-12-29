namespace Firmament.Core;

public sealed partial class World
{
    private readonly Dictionary<Cell, int> peopleAt = [];
    private int[] nextAtSite = [];
    private bool indexedLocations;

    // Only the living move. Keep their chains in person order so decision
    // groups and nearby searches can share the same start-of-hour positions.
    private void IndexLocations()
    {
        var living = Residents.Living;
        if (indexedLocations) return;
        peopleAt.Clear();
        if (nextAtSite.Length < people.Length) nextAtSite = new int[people.Length];
        for (int i = living.Count - 1; i >= 0; i--)
        {
            int id = living[i];
            var at = people[id].At;
            nextAtSite[id] = peopleAt.GetValueOrDefault(at, -1);
            peopleAt[at] = id;
        }
        indexedLocations = true;
    }

    private void FindPeopleWithinStep(Cell site, List<int> ids) => FindNearby(site, ids, includeDead: true);

    private void FindNearby(Cell site, List<int> ids, bool includeDead = false)
    {
        IndexLocations();
        Span<Cell> nearby = stackalloc Cell[5];
        Valley.FillNeighbors(site, Wraps, nearby);
        nearby[4] = site;
        ids.Clear();
        var former = includeDead && Residents.Dead.Count != 0 ? Residents.DeadAt : null;
        foreach (var cell in nearby)
        {
            for (int id = peopleAt.GetValueOrDefault(cell, -1); id >= 0; id = nextAtSite[id])
                ids.Add(id);
            if (former != null && former.TryGetValue(cell, out var dead)) ids.AddRange(dead);
        }
        ids.Sort();
    }

    // Some callers inspect the first person before checking availability.
    // Merge the two ordered lists rather than dropping a former resident.
    private IEnumerable<Person> PeopleAt(Cell site)
    {
        IndexLocations();
        var dead = Residents.DeadAt.GetValueOrDefault(site);
        int i = 0;
        for (int id = peopleAt.GetValueOrDefault(site, -1); id >= 0; id = nextAtSite[id])
        {
            while (i < dead?.Count && dead[i] < id) yield return people[dead[i++]];
            yield return people[id];
        }
        while (i < dead?.Count) yield return people[dead[i++]];
    }
}
