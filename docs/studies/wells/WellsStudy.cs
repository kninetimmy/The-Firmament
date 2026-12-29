namespace Firmament.Core;

public sealed partial class World
{
    private bool sharing;
    private int urgentDigs, landingDigs, partyShares, caravanShares, wellPlans, walked, drank, drankWell;
    private readonly Dictionary<int, (Cell Bed, int Since, bool Walked)> watching = [];
    private string first = "-";

    // Each adult needs their own route. Party needs are from the start of this hour.
    private bool Walkable(Person p, int beforeRise) =>
        WaterRoute(p, []) is { Distance: > 0 and <= MaxWaterWalk } route &&
        Safe(p.Thirst, beforeRise + route.Distance + 2);

    private static bool Safe(int thirst, int hours) => thirst + 5 * hours < Thirsty - 4;

    private void NoteShare(Person p, bool party)
    {
        List<Cell> path = [];
        var route = WaterRoute(p, path)!.Value;
        if (path.Count != route.Distance || route.Distance > MaxWaterWalk || p.Thirst >= Thirsty - 4)
            throw new Exception("Unsafe walk");
        bool well = !p.KnownWells.IsDefault && p.KnownWells.Contains(path[^1]);
        if (well) wellPlans++;
        if (party) { if (p.Id == p.Trek!.LeaderId) partyShares++; }
        else caravanShares++;
        watching[p.Id] = (p.At, tick, false);
        if (first == "-") first = $"{tick}:{p.Id}:{p.At.X}/{p.At.Y}>{path[^1].X}/{path[^1].Y}:{route.Distance}:{(well ? "well" : "bank")}";
    }

    private void Track(Person p)
    {
        if (!watching.TryGetValue(p.Id, out var watch)) return;
        if (tick - watch.Since > 48) { watching.Remove(p.Id); return; }
        if (p.Base?.Site != watch.Bed) return;
        if (!watch.Walked && p.Goal.Code == Act.SeekWater && p.At != watch.Bed)
        {
            walked++;
            watching[p.Id] = (watch.Bed, watch.Since, true);
        }
        if (watch.Walked && p.Goal.Code == Act.Drank && p.At != watch.Bed && p.Goal.Since == tick)
        {
            drank++;
            if (WellAt(p.At)) drankWell++;
            watching.Remove(p.Id);
        }
    }

    private string Measure(int years)
    {
        long hours = 0, thirsty = 0, capped = 0, seeking = 0;
        int land = 0, ports = 0, dry = 0, waterFail = 0, deaths = 0, starts = people.Length;
        var sites = new HashSet<Cell>();
        var pending = new HashSet<int>();
        var firstAdopt = new Dictionary<Cell, int>();
        var due = new Queue<(Cell Site, int Hour)>();
        var drySites = new HashSet<Cell>();
        int eligible = 0, held = 0;
        for (int h = 0; h < years * Frontier.HoursPerYear; h++)
        {
            int before = events.Count;
            Advance();
            foreach (var p in people)
            {
                if (p.Dead) continue;
                hours++;
                if (p.Thirst >= Thirsty) thirsty++;
                if (p.Thirst == 100) capped++;
                if (p.Goal.Code == Act.SeekWater) seeking++;
                if (watching.Count > 0) Track(p);
                if (p.Crossing is { SupplyShore: null } ship && ship.LeaderId == p.Id && ship.LandedAt == tick)
                {
                    if (!pending.Add(p.Id)) throw new Exception("Repeated landing");
                    land++;
                }
            }
            for (int i = before; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Code)
                {
                    case Act.DryWell: dry++; drySites.Add(e.CampSite!.Value); break;
                    case Act.Adopt:
                        if (firstAdopt.TryAdd(e.CampSite!.Value, tick))
                            due.Enqueue((e.CampSite.Value, tick + Frontier.HoursPerYear));
                        break;
                    case Act.Starved: deaths++; pending.Remove(e.PersonId); break;
                    case Act.FoundedTown: sites.Add(e.CampSite!.Value); break;
                    case Act.FoundedPort:
                        if (!pending.Remove(e.PersonId)) throw new Exception("Port without landing");
                        ports++;
                        break;
                    case Act.Died or Act.TurnedShip when pending.Remove(e.PersonId):
                        if (e.Detail.Contains("no drinking water")) waterFail++;
                        break;
                }
            }
            while (due.TryPeek(out var bed) && bed.Hour == tick)
            {
                eligible++;
                if (people.Any(p => !p.Dead && (p.Base?.Site ?? p.Home) == bed.Site)) held++;
                due.Dequeue();
            }
        }
        var wells = camps.Where(c => c.Well != null).Select(c => c.Site).ToArray();
        int pairs = 0, close = 0;
        HashSet<Cell> clustered = [];
        for (int i = 0; i < wells.Length; i++)
            for (int j = 0; j < i; j++)
            {
                int d = wells[i].Distance(wells[j], true);
                if (d > MaxWaterWalk) continue;
                pairs++;
                if (d <= 2) close++;
                clustered.Add(wells[i]);
                clustered.Add(wells[j]);
            }
        int living = people.Count(p => !p.Dead);
        var homes = people.Where(p => !p.Dead).Select(p => p.Base?.Site ?? p.Home).ToHashSet();
        return string.Join(",", seed, sharing ? "walk" : "base", tick, starts, wells.Length, pairs, close, clustered.Count,
            dry, urgentDigs, landingDigs, hours, thirsty, capped, seeking, land, land - ports - pending.Count,
            waterFail, pending.Count, ports, sites.Count, sites.Count(homes.Contains), living, deaths,
            partyShares, caravanShares, wellPlans, walked, drank, drankWell, first, drySites.Count, eligible, held);
    }

    private static void Controls()
    {
        foreach (bool candidate in new[] { false, true })
        {
            foreach (var scenario in new[] { "ordinary", "forgot", "urgent" })
            {
                if (!candidate && scenario != "ordinary") continue;
                var w = new World(2339, true, RuleSet.SettlementStreets, null) { DecisionWorkers = 1, sharing = candidate };
                while (w.tick < 201) w.Advance();
                var p = w.people[209];
                if (p.Trek is not { Caravan: { } caravan } trek || w.WaterRoute(p, [])?.Distance != 2)
                    throw new Exception("Missing observed decision");
                if (scenario == "forgot") w.people[209] = p with { KnownWells = default };
                if (scenario == "urgent") w.people[209] = p with
                {
                    Thirst = 44, Trek = trek with { Caravan = caravan with { Drinks = 0 } }
                };
                Console.WriteLine($"2339 share={candidate} {scenario} {p.Name} at H201: thirst={w.people[209].Thirst}, skins={w.people[209].Trek!.Caravan!.Drinks}, known water={w.WaterRoute(w.people[209], [])?.Distance}");
                do
                {
                    w.Advance();
                    p = w.people[209];
                    if (w.tick == 202 || p.Goal.Code is Act.Adopt or Act.SeekWater or Act.Drank)
                        Console.WriteLine($"H{w.tick} {p.Goal.Code} {p.At.X}/{p.At.Y} thirst={p.Thirst} {p.Goal.Reason}");
                    if (w.tick == 202 && (candidate && scenario == "ordinary") != (w.caravanShares == 1))
                        throw new Exception("Unexpected change of decision");
                    if (w.tick == 202 && w.caravanShares == 0 && p.Goal.Code is not (Act.DugWell or Act.DryWell))
                        throw new Exception("Digging unavailable");
                } while (scenario == "ordinary" && w.tick < 250 && p.Goal.Code != Act.Drank);
            }

            // Stage the first shore inspection, using generated coastal ground on seed 1422.
            foreach (bool wet in new[] { false, true })
            {
                var w = new World(1422, true, RuleSet.SettlementStreets, null) { DecisionWorkers = 1, sharing = candidate };
                Cell coast = (from y in Enumerable.Range(-2015, 65)
                              from x in Enumerable.Range(3860, 65)
                              let site = new Cell(x, y)
                              where w.Arable(site) && w.FreshAtLaunch(site) == null && w.CanSinkWell(site) == wet &&
                                  w.frontier!.Neighbors(site).Any(c => w.frontier.Terrain(c) is 'o' or 'O')
                              select site).First();
                var ship = new SeaCrossing(1, 0, 1, new(3850, -1983), 0, new(3850, -1984), new(0, 1), LandedAt: 40);
                w.tick = 41;
                var leader = w.people[0] with { At = coast, Crossing = ship, Thirst = 44 };
                var dug = w.InspectShore(leader, ship);
                if (dug.Goal.Code != (wet ? Act.DugWell : Act.DryWell)) throw new Exception("Unexpected shore dig");
                w.tick++;
                var next = w.InspectShore(dug, ship);
                if (!wet && (next.Goal.Code != Act.TurnedShip || !next.Goal.Reason.Contains("no drinking water")))
                    throw new Exception("Dry landing should fail");
                Console.WriteLine($"1422 share={candidate} {coast.X}/{coast.Y}: {dug.Goal.Code}, {next.Goal.Code}: {next.Goal.Reason}");
            }
        }
    }

    public static void Main(string[] args)
    {
        if (Safe(44, 1) || Safe(24, 4) || !Safe(23, 4)) throw new Exception("Emergency cutoff");
        if (args[1] == "controls") { Controls(); return; }
        Console.WriteLine("seed,arm,hour,start,wells,pairs4,pairs2,clustered,dry,urgentDigs,landingDigs,hours,thirst48,thirst100,seeking,landings,failed,noWater,pending,ports,groupSites,occupied,living,starved,parties,caravans,knownWellPlans,walked,drank,drankWell,first,drySites,bedsWithYear,occupiedAtYear");
        foreach (int seed in args[1].Split(',').Select(int.Parse))
            foreach (bool candidate in new[] { false, true })
            {
                var w = new World(seed, true, RuleSet.SettlementStreets, null) { DecisionWorkers = 1, sharing = candidate };
                Console.WriteLine(w.Measure(int.Parse(args[0])));
            }
    }
}
