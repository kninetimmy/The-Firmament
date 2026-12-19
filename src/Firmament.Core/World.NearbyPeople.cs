namespace Firmament.Core;

public sealed partial class World
{
    private readonly Dictionary<Cell, int> peopleAt = [];
    private int[] nextAtSite = [];
    private bool indexedLocations;

    // This index only covers the pre-movement phases. Store IDs so callers
    // still see any changes to lessons, goals or commitments this hour.
    private void FindPeopleWithinStep(Cell site, List<int> ids)
    {
        if (!indexedLocations)
        {
            peopleAt.Clear();
            if (nextAtSite.Length < people.Length) nextAtSite = new int[people.Length];
            for (int i = 0; i < people.Length; i++)
            {
                var at = people[i].At;
                nextAtSite[i] = peopleAt.GetValueOrDefault(at, -1);
                peopleAt[at] = i;
            }
            indexedLocations = true;
        }

        Span<Cell> nearby = stackalloc Cell[5];
        Valley.FillNeighbors(site, Wraps, nearby);
        nearby[4] = site;
        ids.Clear();
        foreach (var cell in nearby)
            for (int id = peopleAt.GetValueOrDefault(cell, -1); id >= 0; id = nextAtSite[id])
                ids.Add(id);
        ids.Sort();
    }
}
