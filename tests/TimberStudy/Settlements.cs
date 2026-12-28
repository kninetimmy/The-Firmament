namespace Firmament.Core;

public sealed partial class World
{
    private sealed class PortStudy(int founded)
    {
        public int Founded { get; } = founded;
        public int Births { get; set; }
        public int CoveredHours { get; set; }
        public int CrewHours { get; set; }
        public int TimberHours { get; set; }
        public int ProvisionedHours { get; set; }
    }

    // Nested counts at the end of each hour. A candidate pair can still be
    // busy, unwilling or short of a hull when the next hour starts.
    private void ObservePorts(Dictionary<Cell, PortStudy> ports)
    {
        Span<int> visible = stackalloc int[5];
        foreach (var (site, study) in ports)
        {
            var camp = RequiredCamp(site);
            if (camp.Shelter?.Covered != true || camp.IsRuin(tick)) continue;
            study.CoveredHours++;
            int adults = 0;
            bool navigator = false;
            foreach (var p in PeopleAt(site))
            {
                if (p.Dead || p.Base?.Site != site || !Adult(p, tick) || ChildOf(p.Id, tick) != null) continue;
                adults++;
                navigator |= p.Seamanship >= 2;
            }
            if (!navigator || adults < 2) continue;
            study.CrewHours++;
            if (camp.Shelter.Branches == 0 && camp.Woodpile is not { Length: > 1 }) continue;
            study.TimberHours++;
            foreach (int id in VisiblePatches(site, visible))
            {
                if (patches[id].Portions < 3) continue;
                study.ProvisionedHours++;
                break;
            }
        }
    }

    // Match the observer's townPopulation: each home counts once, ties go to
    // the oldest active meeting place, and a dependent lives with the carer.
    private object CountTownHomes(Person[] living)
    {
        var centers = camps.Where(c => c.Commons != null && !c.IsRuin(tick)).OrderBy(c => c.Founded).ToArray();
        Dictionary<Cell, int> counts = [];
        foreach (var p in living)
        {
            var resident = Dependent(p, tick) && people[CarerId(p)] is { Dead: false } carer ? carer : p;
            var home = resident.Base?.Site ?? Residence(resident);
            int distance = 25;
            Camp? nearest = null;
            foreach (var center in centers)
            {
                int steps = home.Distance(center.Site, Wraps);
                if (steps >= distance) continue;
                distance = steps;
                nearest = center;
            }
            if (nearest != null) counts[nearest.Site] = counts.GetValueOrDefault(nearest.Site) + 1;
        }
        return new
        {
            populated = counts.Count,
            residents = counts.Values.Sum(),
            largest = counts.Values.DefaultIfEmpty().Max()
        };
    }

    // Count each address from its first group arrival, including reclaimed
    // sites. A later arrival at the same bed is a separate party.
    private object MeasureSettlements(int years)
    {
        var moves = new WorkMoves(people[0].Home);
        Dictionary<Cell, int> established = [];
        Dictionary<Cell, PortStudy> ports = [];
        Dictionary<(int Adult, Cell Site), int> stays = [];
        Dictionary<int, Cell> births = [];
        HashSet<Cell> grownHere = [];
        Dictionary<Act, int> actions = [];
        List<object> examples = [], journeys = [], departures = [], exits = [], unloading = [];
        List<object> watches = [];
        List<int> nearby = [];
        int expired = 0, roof = 0, ruins = 0, shortages = 0, born = 0;
        int Count(Act code) => actions.GetValueOrDefault(code);

        // Prime the withdrawal indexes. Like the trade study, keep only
        // the current hour of journal entries in these disposable worlds.
        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            events.Clear();
            Advance();
            foreach (var e in events)
            {
                int id = e.PersonId;
                actions[e.Code] = Count(e.Code) + 1;
                if (e.Code > Act.OpenedDoor && Count(e.Code) == 1)
                    examples.Add(new { tick, e.Code, id, people[id].Name, e.CampSite, e.Detail });
                if (e.CampSite is not Cell site) continue;
                if (e.Code is Act.MovedForWork or Act.PreservedStock or Act.ShapedPot) moves.Observe(this, e, site);
                switch (e.Code)
                {
                    case Act.FoundedPort:
                        ports.TryAdd(site, new(tick));
                        break;
                    case Act.RequestedUpkeep:
                    case Act.TendedLanding:
                        FindPeopleWithinStep(site, nearby);
                        watches.Add(new
                        {
                            tick,
                            id,
                            site,
                            e.Code,
                            e.Detail,
                            people[id].Hunger,
                            people[id].Fatigue,
                            households = nearby.Where(n => !people[n].Dead && people[n].Crossing == null &&
                                people[n].Base?.Site == people[n].At && Adult(people[n], tick)).ToArray()
                        });
                        break;
                    case Act.SuppliedPort:
                    case Act.LostShipment when people[id].Goal.Code == Act.ReturnedShip:
                        // A ship can unload next door. Keep the condition of its own landing separately.
                        var landing = RequiredCamp(people[id].At);
                        unloading.Add(new
                        {
                            tick,
                            id,
                            e.Code,
                            site,
                            landing = landing.Site,
                            landing.LastUsed,
                            landing.DecayHours,
                            ruin = landing.IsRuin(tick),
                            covered = landing.Shelter?.Covered == true,
                            onShelf = landing.Reserve?.Length ?? 0,
                            e.Detail
                        });
                        break;
                    case Act.LostGranaryFood:
                        if (e.Detail.StartsWith("The food was too old.", StringComparison.Ordinal)) expired++;
                        else if (e.Detail.StartsWith("The roof gave way.", StringComparison.Ordinal)) roof++;
                        else if (e.Detail.StartsWith("The camp fell to ruin.", StringComparison.Ordinal)) ruins++;
                        else throw new InvalidDataException(e.Detail);
                        break;
                    case Act.LedParty:
                        var march = people[id].Trek!.March!;
                        var source = RequiredCamp(site);
                        var yard = march.Cart?.Yard ?? source.Freight;
                        string cart = march.Cart != null ? "loaded" : yard?.BuiltAt == null ? "absent" :
                            yard.Loads < CartLife ? "ready" : "worn";
                        departures.Add(new
                        {
                            tick,
                            id,
                            site,
                            adults = march.Adults!.Count,
                            cart,
                            polesLeft = source.Woodpile?.Length ?? 0,
                            prior = established.GetValueOrDefault(site),
                            e.Detail
                        });
                        break;
                    case Act.FoundedTown:
                        var camp = RequiredCamp(site);
                        var journey = camp.LastClearance?.Party ?? camp.Origin!;
                        if (journey.SettledAt != tick || journey.LeaderId != id || journey.Founders == null)
                            throw new InvalidDataException($"No matching founding roll at H{tick}.");
                        int prior = established.GetValueOrDefault(journey.From);
                        journeys.Add(new
                        {
                            tick,
                            id,
                            site,
                            journey.From,
                            journey.DepartedAt,
                            adults = journey.Founders.Count,
                            reclaimed = camp.LastClearance?.Party != null,
                            second = prior > 0 && prior < journey.DepartedAt,
                            prior,
                            bornAtSource = journey.Founders.Count(a => births.TryGetValue(a, out var bed) && bed == journey.From)
                        });
                        established.TryAdd(site, tick);
                        foreach (int adult in journey.Founders) stays.Add((adult, site), tick);
                        break;
                    case Act.Leave when stays.Remove((id, site), out int since):
                        exits.Add(new { tick, id, site, since, e.Detail });
                        break;
                    case Act.FeltCrowded when established.ContainsKey(site):
                        shortages++;
                        break;
                    case Act.Born:
                        if (ports.TryGetValue(site, out var port)) port.Births++;
                        if (!established.ContainsKey(site)) break;
                        births.Add(id, site);
                        born++;
                        break;
                    case Act.Adopt when births.TryGetValue(id, out var bed) && bed == site && Adult(people[id], tick):
                        grownHere.Add(site);
                        break;
                }
            }
            moves.Anniversary(this);
            if (ports.Count != 0) ObservePorts(ports);
        }

        var living = people.Where(p => !p.Dead).ToArray();
        int occupied = living.Select(p => p.Base?.Site ?? p.Home).Distinct().Count(established.ContainsKey);
        int remaining = camps.Sum(c => c.Granary?.Stock.Count ?? 0);
        int packed = Count(Act.LedParty) + Count(Act.JoinedFounders);
        if (Count(Act.StockedGranary) != expired + roof + ruins + Count(Act.GranaryMeal) + packed + remaining ||
            Count(Act.FoundedTown) != journeys.Count || Count(Act.LedParty) != departures.Count)
            throw new InvalidDataException($"Unbalanced stores or journeys at H{tick}.");
        foreach (var (adult, site) in stays.Keys)
            if (!people[adult].Dead && people[adult].Base?.Site != site)
                throw new InvalidDataException($"Missing exit from {site} for {adult}.");
        return new
        {
            seed,
            rules = rules.Label(),
            years,
            living = living.Length,
            townHomes = CountTownHomes(living),
            employment = moves.Summary(this, living),
            shiftsNextDoor = Count(Act.WorkedNextDoor),
            sites = established.Count,
            occupied,
            born,
            adultReturns = grownHere.Count,
            shortages,
            unloading,
            watches,
            ports = ports.Select(pair => new
            {
                site = pair.Key,
                observation = pair.Value,
                residents = living.Count(p => (p.Base?.Site ?? p.Home) == pair.Key),
                covered = RequiredCamp(pair.Key).Shelter?.Covered == true
            }),
            pressure = new
            {
                food = Count(Act.FeltCrowded),
                plots = Count(Act.NoFamilyPlot),
                water = Count(Act.CrowdedCommons),
                illness = Count(Act.FellIll),
                hungerDeaths = Count(Act.Starved),
                births = Count(Act.Born),
                searches = Count(Act.SoughtRoom) + Count(Act.FormedParty),
                landings = Count(Act.MadeLandfall),
                ports = Count(Act.FoundedPort)
            },
            stayed = stays.Keys.Count(key => !people[key.Adult].Dead),
            stores = new { deposits = Count(Act.StockedGranary), expired, roof, ruins, meals = Count(Act.GranaryMeal), packed, remaining },
            works = actions.Where(pair => pair.Key > Act.OpenedDoor).ToDictionary(),
            examples,
            journeys,
            departures,
            exits
        };
    }
}
