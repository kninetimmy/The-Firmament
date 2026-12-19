namespace Firmament.Core;

public sealed partial class World
{
    // Count arrivals at the salt shore separately from people who can still
    // live there at the census. A port needs residents, not just a landing.
    private object MeasureContinent(int years)
    {
        static int Edge(Cell c) => Math.Abs(c.X - Math.Clamp(c.X, 0, Valley.Width - 1)) +
            Math.Abs(c.Y - Math.Clamp(c.Y, 0, Valley.Height - 1));

        var census = new List<object>();
        var counts = new Dictionary<Act, int>();
        var first = new Dictionary<Act, object>();
        var occupied = new HashSet<Cell>();
        var coast = new HashSet<Cell>();
        var ports = new HashSet<Cell>();
        Dictionary<int, Cell> birthCamps = [];
        var successors = new List<object>();
        int reach = 0, founders = people.Length, portBirths = 0;
        int N(Act kind) => counts.GetValueOrDefault(kind);
        // This disposable census has no replay checkpoints. Prime the two
        // withdrawal indexes that can otherwise read past journal entries.
        // The simulation updates them as each fish or piece of wood is taken.
        _ = BoatMaterials;
        _ = Fish;
        for (int year = 1; year <= years; year++)
        {
            for (int hour = 0; hour < Year; hour++)
            {
                events.Clear();
                Advance();
                foreach (var e in events)
                {
                    if (e.Code == Act.Born && e.CampSite is { } birth)
                    {
                        birthCamps.Add(e.PersonId, birth);
                        if (ports.Contains(birth)) portBirths++;
                    }
                    if (e.Code is not (Act.Starved or Act.FeltCrowded or Act.Adopt or Act.DugWell or Act.DryWell or
                        Act.PlantedOrchard or Act.OrchardFruited or Act.TookRoad or Act.AbandonedRoad or
                        Act.MappedRoad or Act.LearnedRoad or Act.ExchangedGoods or Act.ReturnedFromTrade or
                        Act.ReachedCoast or Act.PlannedCrossing or Act.BoardedShip or Act.MadeLandfall or
                        Act.FoundedPort or Act.ReturnedShip or Act.FailedCrossing or Act.Shipwreck or
                        Act.FittedCasks or Act.MovedPlot or Act.CarriedCustom or Act.TaughtHeritage or
                        Act.DisputedClaim or Act.KeptCustom)) continue;
                    // Aboard and ashore both sailors speak. Count each crossing once.
                    if (e.Code is Act.BoardedShip or Act.MadeLandfall &&
                        people[e.PersonId].Crossing?.LeaderId != e.PersonId) continue;
                    if (e.Code == Act.FoundedPort) ports.Add(e.CampSite!.Value);
                    counts[e.Code] = N(e.Code) + 1;
                    if (counts[e.Code] == 1)
                    {
                        var p = people[e.PersonId];
                        first[e.Code] = new { tick, p.Name, p.At, e.Detail };
                    }
                }
                foreach (var p in people)
                {
                    if (p.Dead) continue;
                    // A return after a vacancy counts as succession, not continuous occupancy.
                    if (tick - p.BornAt == 18 * Year && p.Base is { } home &&
                        birthCamps.TryGetValue(p.Id, out var site) && site == home.Site &&
                        p.ParentId is int parent && birthCamps.TryGetValue(parent, out var birthplace) &&
                        birthplace == site && !RequiredCamp(site).IsRuin(tick))
                    {
                        var elder = people[parent];
                        successors.Add(new
                        {
                            tick,
                            site,
                            grandparent = people[elder.ParentId!.Value].Name,
                            parent = elder.Name,
                            parentBorn = elder.BornAt,
                            child = p.Name,
                            born = p.BornAt
                        });
                    }
                    int distance = Edge(p.At);
                    if (distance > reach && !Frontier.Water(frontier!.Terrain(p.At))) reach = distance;
                }
            }

            if (year != years && year is not (1 or 5 or 10 or 25) && year % 50 != 0) continue;
            occupied.Clear();
            int living = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                living++;
                if (p.Base != null && !camps[campIndexes[p.Base.Site]].IsRuin(tick))
                    occupied.Add(p.Base.Site);
            }
            foreach (var site in occupied)
                if (frontier!.Neighbors(site).Any(c => frontier.Terrain(c) is 'o' or 'O')) coast.Add(site);
            var sites = occupied.Select(s => camps[campIndexes[s]]).ToArray();
            census.Add(new
            {
                year,
                living,
                livingFounders = people.Take(founders).Count(p => !p.Dead),
                localSuccessors = successors.Count,
                births = people.Length - founders,
                hunger = N(Act.Starved),
                camps = sites.Length,
                roofs = sites.Count(c => c.Shelter!.Covered),
                branches = sites.Count(c => c.Origin != null),
                reach,
                edge = occupied.Select(Edge).DefaultIfEmpty().Max(),
                coastalCamps = occupied.Count(coast.Contains),
                wellsInUse = sites.Count(c => c.Well != null),
                crowding = N(Act.FeltCrowded),
                departures = N(Act.TookRoad),
                roads = N(Act.MappedRoad),
                lessons = N(Act.LearnedRoad),
                trades = N(Act.ExchangedGoods),
                coastVisits = N(Act.ReachedCoast),
                voyages = N(Act.BoardedShip),
                landings = N(Act.MadeLandfall),
                ports = ports.Count,
                inhabitedPorts = occupied.Count(ports.Contains),
                portBirths
            });
        }
        return new { seed, rules = rules.Label(), founders, census, counts, first, successors };
    }
}
