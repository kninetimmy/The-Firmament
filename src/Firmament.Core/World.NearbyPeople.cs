namespace Firmament.Core;

public sealed partial class World
{
    private readonly Dictionary<Cell, int> peopleAt = [];
    private int[] nextAtSite = [];
    private bool indexedLocations;

    // This index only covers the pre-movement phases. Store IDs so callers
    // still see any changes to lessons, goals or commitments this hour.
    private void IndexLocations()
    {
        if (indexedLocations) return;
        peopleAt.Clear();
        if (nextAtSite.Length < people.Length) nextAtSite = new int[people.Length];
        // Work backwards so each site's list starts with its first person.
        for (int i = people.Length - 1; i >= 0; i--)
        {
            var at = people[i].At;
            nextAtSite[i] = peopleAt.GetValueOrDefault(at, -1);
            peopleAt[at] = i;
        }
        indexedLocations = true;
    }

    private void FindPeopleWithinStep(Cell site, List<int> ids)
    {
        IndexLocations();
        Span<Cell> nearby = stackalloc Cell[5];
        Valley.FillNeighbors(site, Wraps, nearby);
        nearby[4] = site;
        ids.Clear();
        foreach (var cell in nearby)
            for (int id = peopleAt.GetValueOrDefault(cell, -1); id >= 0; id = nextAtSite[id])
                ids.Add(id);
        ids.Sort();
    }

    // Everyone standing on one cell, in person order.
    private IEnumerable<Person> PeopleAt(Cell site)
    {
        IndexLocations();
        for (int id = peopleAt.GetValueOrDefault(site, -1); id >= 0; id = nextAtSite[id])
            yield return people[id];
    }
}
