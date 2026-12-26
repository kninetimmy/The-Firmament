namespace Firmament.Core;

public sealed partial class World
{
    private readonly Dictionary<Cell, int> homeSites = [];
    private int indexedHomes;

    // Find the last person to call a site home, dead or alive. Rebuild the
    // index each hour and after a move. Newborns join it when next read.
    private int LastHomeAt(Cell site)
    {
        if (indexedHomes == 0) homeSites.Clear();
        for (; indexedHomes < people.Length; indexedHomes++)
            homeSites[people[indexedHomes].Home] = indexedHomes;
        return homeSites.GetValueOrDefault(site, -1);
    }
}
