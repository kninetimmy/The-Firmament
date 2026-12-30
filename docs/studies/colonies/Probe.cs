namespace Firmament.Core;

// Compile alongside the settlement census in a disposable Core archive.
public sealed partial class World
{
    private const int Year = Frontier.HoursPerYear;
    private sealed class VoyageLog(SeaCrossing ship, int boarded, Cell? prior)
    {
        public readonly SeaCrossing Ship = ship;
        public readonly int Boarded = boarded;
        public readonly Cell? Prior = prior;
        public int Meals, Catches;
        public string Outcome = "open";
        public string? Turn;
        public Cell? Landfall;
    }

    private sealed class Landing
    {
        public int Occupied, Last, Births, Residents;
        public int? Empty, Roof, FirstShelf;
        public readonly HashSet<int> Founders = [];
        public readonly HashSet<int> VisitedOrigin = [];
        public readonly HashSet<int> VisitedPlot = [];
    }

    private static string Point(Cell? c) => c is Cell site ? $"{site.X}/{site.Y}" : "-";

    // An end-of-hour inventory, not a claim that a neighbor knew or would share.
    private string Shore(Cell at)
    {
        var dryStores = camps.Where(c => c.Granary != null).ToArray();
        var here = camps.Where(c => c.Site.Distance(at, Wraps) <= 1).ToArray();
        int nearest = dryStores.Select(c => c.Site.Distance(at, Wraps)).DefaultIfEmpty(-1).Min();
        int bins = here.Sum(c => c.Granary?.Stock.Count ?? 0);
        int shelf = here.Sum(c => c.Reserve?.Length ?? 0);
        int adults = Residents.Living.Count(id => people[id] is { Crossing: null } p && Adult(p, tick) &&
            p.At.Distance(at, Wraps) <= 1 && p.Base?.Site == p.At);
        return $"nearestBin={nearest} binFood={bins} shelfFood={shelf} otherAdultsAtBase={adults}";
    }

    private void TracePorts(int until)
    {
        var village = people[0].Home;
        Dictionary<Cell, PortStudy> ports = [];
        Dictionary<Cell, Landing> historyBySite = [];
        Dictionary<(int, int), string> packed = [];
        List<VoyageLog> voyages = [];
        Dictionary<int, VoyageLog> aboard = [];
        HashSet<int> founders = [];
        long incidents = events.Count;
        int boardings = 0, returns = 0, deaths = 0, outOfRange = 0, starved = 0;
        Console.WriteLine($"{seed} {rules.Label()} village={Point(village)} founders={people.Length}");
        _ = BoatMaterials;
        _ = Fish;
        while (tick < until)
        {
            events.Clear();
            Advance();
            incidents += events.Count;
            foreach (var e in events)
            {
                int id = e.PersonId;
                var p = people[id];
                if (e.Code == Act.Starved) starved++;
                if (e.Code == Act.BeyondFoodRange) outOfRange++;
                if (e.Code == Act.BoardedShip)
                {
                    boardings++;
                    var ship = p.Crossing!;
                    if (id != ship.LeaderId) continue;
                    Cell? prior = ports.Where(x => x.Value.Founded < ship.Since && ship.Launch.Distance(x.Key, Wraps) <= 24)
                        .OrderBy(x => ship.Launch.Distance(x.Key, Wraps)).Select(x => (Cell?)x.Key).FirstOrDefault();
                    var trip = new VoyageLog(ship, tick, prior);
                    voyages.Add(trip);
                    aboard.Add(id, trip);
                    aboard.Add(ship.MateId, trip);
                    if (prior != null || founders.Contains(id) || founders.Contains(ship.MateId))
                    {
                        var chart = FindCamp(ship.Launch)?.Origin;
                        int bearings = Valley.Neighbors(ship.Launch, Wraps).Count(c =>
                            Frontier.Contains(c, Wraps) && frontier!.Terrain(c) is 'o' or 'O');
                        Console.WriteLine($"H{tick} sailed {id}+{ship.MateId} from={Point(ship.Launch)} near={Point(prior)} " +
                            $"bases={Point(p.Base?.Site)},{Point(people[ship.MateId].Base?.Site)} supply={ship.SupplyShore != null} " +
                            $"reverse={chart?.ReturnHeading == ship.Heading} saltNeighbors={bearings}");
                    }
                }
                if (aboard.TryGetValue(id, out var v))
                {
                    var s = v.Ship;
                    switch (e.Code)
                    {
                        case Act.SeaMeal: v.Meals++; break;
                        case Act.Fished: v.Catches++; break;
                        case Act.MadeLandfall: v.Landfall = p.At; break;
                        case Act.TurnedShip: v.Turn ??= e.Detail; break;
                        case Act.Starved or Act.Died:
                            aboard.Remove(id);
                            deaths++;
                            if (id == s.LeaderId) v.Outcome = "died";
                            break;
                        case Act.ReturnedShip:
                            if (p.At != s.Launch) throw new InvalidDataException("Return missed the launch.");
                            aboard.Remove(id);
                            returns++;
                            if (id == s.LeaderId) v.Outcome = $"returned H{tick}";
                            break;
                        case Act.FoundedPort:
                            var site = e.CampSite!.Value;
                            var chart = RequiredCamp(site).Origin!;
                            if (chart.SettledAt != tick || chart.DepartedAt != s.Since || chart.From != s.Launch ||
                                chart.LeaderId != id || id != s.LeaderId || chart.PartnerId != s.MateId ||
                                v.Landfall != site || s.SupplyShore != null || v.Meals != 2)
                                throw new InvalidDataException("Chart and crew disagree.");
                            v.Outcome = $"founded H{tick}";
                            var row = new Landing();
                            ports.Add(site, new(tick));
                            historyBySite.Add(site, row);
                            int fast = PassageHours(site.Distance(s.Launch, Wraps), SailingSpeed);
                            var food = patches[e.PatchId!.Value];
                            Console.WriteLine($"H{tick} port={Point(site)} distance={site.Distance(village, Wraps)} " +
                                $"from={Point(s.Launch)} packed={s.Since} boarded={v.Boarded} crew={id}+{s.MateId} " +
                                $"rig={s.OceanRig} drinks={s.Drinks} meals={v.Meals} catch={v.Catches} " +
                                $"food={food.Name} portions={food.Portions} fast={fast}");
                            Console.WriteLine($"  origin {packed[(s.Since, id)]}");
                            foreach (int adult in new[] { id, s.MateId })
                            {
                                var person = people[adult];
                                if (!aboard.Remove(adult) || person.Base?.Site != site || person.Home.Distance(site, Wraps) != 1)
                                    throw new InvalidDataException("Missing founder.");
                                founders.Add(adult);
                                row.Founders.Add(adult);
                                Console.WriteLine($"  {adult} {person.Name} plot={Point(person.Home)} hunger={person.Hunger}");
                            }
                            break;
                    }
                }
                if (e.Code == Act.TriedSkill && p.Crossing is { SupplyShore: null } packing &&
                    packing.Since == tick && packing.LeaderId == id)
                    packed.Add((tick, id), $"{Shore(p.At)} {e.Detail}");
                if (e.Code is Act.NoSurplus or Act.LoadedShip && p.Crossing?.SupplyShore != null)
                    Console.WriteLine($"H{tick} {id} {e.Code} at={Point(p.At)} {Shore(p.At)} {e.Detail}");
                if (e.Code is Act.StartedFreighter or Act.FittedHull or Act.ProvisionedShip or Act.RequestedUpkeep
                    or Act.LostShipment or Act.SuppliedPort or Act.BeyondFoodRange ||
                    founders.Contains(id) && e.Code is Act.Leave or Act.Adopt or Act.Died or Act.Starved or Act.OutOfLeads ||
                    e.CampSite is Cell bed && ports.ContainsKey(bed) && e.Code is Act.Born or Act.OrchardFruited or Act.LedParty)
                    Console.WriteLine($"H{tick} {id} {e.Code} at={Point(p.At)} {e.Detail}");
                if (e.Code == Act.Born && e.CampSite is Cell home && historyBySite.TryGetValue(home, out var born)) born.Births++;
            }
            ObservePorts(ports);
            foreach (var (site, row) in historyBySite)
            {
                var camp = RequiredCamp(site);
                if (camp.Shelter!.Covered && !camp.IsRuin(tick)) row.Roof ??= tick;
                if (camp.Reserve?.Length > 0) row.FirstShelf ??= tick;
                row.Residents = 0;
                foreach (int n in Residents.Living)
                    if (people[n].Base?.Site == site) row.Residents++;
                if (row.Residents > 0)
                {
                    row.Occupied++;
                    row.Last = tick;
                }
                else row.Empty ??= tick;
                foreach (int n in row.Founders)
                {
                    var person = people[n];
                    if (person.Dead) continue;
                    if (person.At == camp.Origin!.From && row.VisitedOrigin.Add(n))
                        Console.WriteLine($"H{tick} {n} reached old launch {Point(person.At)}");
                    if (person.At == person.Home && person.Home.Distance(site, Wraps) == 1 && row.VisitedPlot.Add(n))
                        Console.WriteLine($"H{tick} {n} reached own plot {Point(person.At)}");
                }
            }
            if (tick % 6720 == 0 || tick == until)
                Console.WriteLine($"H{tick} incidents={incidents} living={Residents.Living.Count} starved={starved} ships={voyages.Count} ports={ports.Count}");
        }

        if (boardings != 2 * voyages.Count || boardings != returns + deaths + 2 * ports.Count + aboard.Count ||
            ports.Count != voyages.Count(v => v.Outcome.StartsWith("founded")) ||
            outOfRange != ports.Count(x => PassageHours(x.Key.Distance(RequiredCamp(x.Key).Origin!.From, Wraps), SailingSpeed) >= Provision.DriedHours))
            throw new InvalidDataException("Unbalanced crossings or range warnings.");
        foreach (var trip in voyages)
        {
            var s = trip.Ship;
            Console.WriteLine($"H{trip.Boarded} {s.LeaderId}+{s.MateId} launch={Point(s.Launch)} near={Point(trip.Prior)} " +
                $"land={Point(trip.Landfall)} supply={s.SupplyShore != null} {trip.Outcome}" + (trip.Turn == null ? "" : $" {trip.Turn}"));
        }
        Console.WriteLine($"crew={boardings} returned={returns} settled={2 * ports.Count} died={deaths} aboard={aboard.Count}");
        foreach (var (site, row) in historyBySite)
        {
            var study = ports[site];
            int nearby = Residents.Living.Count(n => (people[n].Base?.Site ?? Residence(people[n])).Distance(site, Wraps) <= 24);
            Console.WriteLine($"port={Point(site)} founded={study.Founded} firstEmpty={row.Empty} last={row.Last} occupied={row.Occupied} " +
                $"births={row.Births} residents={row.Residents} nearby={nearby} roof={row.Roof} shelf={row.FirstShelf} " +
                $"coveredHours={study.CoveredHours} crewHours={study.CrewHours} timberHours={study.TimberHours} provisionedHours={study.ProvisionedHours}");
            foreach (int id in row.Founders)
            {
                var p = people[id];
                Console.WriteLine($"  {id} {p.Goal.Code} since={p.Goal.Since} base={Point(p.Base?.Site)} plot={Point(Residence(p))} at={Point(p.At)}");
            }
        }
        var far = camps.Where(c => c.Site.Distance(village, Wraps) > 1000).ToArray();
        var bases = Residents.Living.Select(id => people[id].Base?.Site).ToHashSet();
        Console.WriteLine($"far={far.Length} neverUsed={far.Count(c => c.Uses == 0)} withBase={far.Count(c => bases.Contains(c.Site))}");
    }

    public static void Main(string[] args)
    {
        var world = new World(int.Parse(args[0]), true, RuleSets.Parse(args[1]), null) { DecisionWorkers = 1 };
        world.TracePorts(int.Parse(args[2]));
    }
}
