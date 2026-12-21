namespace Firmament.Core;

public sealed partial class World
{
    // Only this executable compiles the extra condition in CanPlant.
    private bool SuppressCropRows { get; init; }

    private object MeasureAgriculture(int years)
    {
        int founders = people.Length, groves = patches.Length;
        var occupied = new HashSet<Cell>();
        var stays = new Dictionary<Cell, (int Last, int Run, int Best)>();
        var previousBase = new Dictionary<int, Cell>();
        var fields = new Dictionary<Cell, FieldPlot>();
        var census = new List<object>();
        var storage = new List<object>();
        long deposited = 0, meals = 0, trailMeals = 0, losses = 0, fodder = 0, resown = 0;
        long personHours = 0, hungryHours = 0, seekingHours = 0, pickingHours = 0, fieldHours = 0;
        long shoreFruit = 0, wildFruit = 0, orchardFruit = 0, storedLosses = 0;
        long sown = 0, replanted = 0, failedBeforeRipening = 0;
        long ripened = 0, eaten = 0, keptSeed = 0, lostRipe = 0;
        int starved = 0, moves = 0, launches = 0, orchards = 0;
        long incidents = events.Count;

        // As in the continental census, initialise both withdrawal indexes before
        // discarding old incidents. Keep the previous hour's rows for the yield
        // even when somebody takes the last portion in the hour it ripens.
        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            fields.Clear();
            foreach (var camp in camps)
                if (camp.Field is { } field) fields.Add(camp.Site, field);
            events.Clear();
            Advance();
            incidents += events.Count;
            foreach (var e in events)
            {
                // A portion from a row still has the original seed patch ID.
                // Follow its source before classifying ordinary fruit meals.
                if (e.Crop != null)
                {
                    switch (e.Code)
                    {
                        case Act.StoredCrop: deposited++; fieldHours++; break;
                        case Act.CampMeal or Act.CampShare or Act.SavedForNeighbor: meals++; break;
                        case Act.AteRation: trailMeals++; break;
                        case Act.Sowed: resown++; sown++; break;
                        case Act.FedHerd: fodder++; break;
                        case Act.CampLoss: losses++; storedLosses++; break;
                        case Act.BrokePot or Act.LostRation: losses++; break;
                        default: throw new InvalidDataException($"Unexpected stored crop action {e.Code}.");
                    }
                    continue;
                }
                switch (e.Code)
                {
                    case Act.Starved: starved++; break;
                    case Act.LaunchedBoat: launches++; break;
                    case Act.PlantedOrchard: orchards++; break;
                    case Act.Adopt:
                        var site = e.CampSite!.Value;
                        if (previousBase.TryGetValue(e.PersonId, out var last) && last != site) moves++;
                        previousBase[e.PersonId] = site;
                        break;
                    case Act.Sowed: sown++; break;
                    case Act.Replanted: replanted++; break;
                    case Act.DepletedSoil: ripened += fields[e.CampSite!.Value].Yield; break;
                    case Act.CropFailed:
                        var lost = fields[e.CampSite!.Value];
                        if (lost.Portions == 0) failedBeforeRipening++;
                        else lostRipe += lost.Portions;
                        break;
                    case Act.KeptSeed: keptSeed++; break;
                    case Act.Harvested: eaten++; fieldHours++; break;
                    case Act.Spoiled or Act.CampLoss: storedLosses++; break;
                    // A share reserved from a row already has a Harvested entry.
                    // Count one original fruit per meal, never the later handoff.
                    case Act.SavedShare when e.CampSite != null: break;
                    case Act.Ate or Act.Offer or Act.SavedShare or Act.TrailMeal or
                         Act.AteStored or Act.StoredShare or Act.CampMeal or Act.CampShare or
                         Act.SavedForNeighbor or Act.RoadMeal or Act.AteTrail or Act.AteRation or
                         Act.AteSupplies or Act.SeaMeal:
                        if (e.Code == Act.SavedShare && people[e.PersonId].Trek?.Caravan == null) pickingHours++;
                        int patch = e.PatchId!.Value;
                        if (patch < groves) shoreFruit++;
                        else if (patches[patch].Orchard != null) orchardFruit++;
                        else wildFruit++;
                        break;
                }
            }

            occupied.Clear();
            int living = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                living++;
                if (p.Hunger >= Hungry) hungryHours++;
                if (p.Base != null) occupied.Add(p.Base.Site);
                // Walking decisions can last several hours with one incident.
                switch (p.Goal.Code)
                {
                    case Act.SeekFood or Act.CheckFood: seekingHours++; break;
                    case Act.Ate or Act.Offer or Act.TrailMeal or Act.MissedOut or Act.WaitForShare or
                         Act.Packed or Act.StockedCamp or Act.PackedTrail or Act.LoadedBoat:
                        pickingHours++;
                        break;
                    case Act.Sowed or Act.Replanted or Act.TendedCrop or Act.ThinnedRow or Act.DugCanal or
                         Act.OpenedCanal or Act.SpreadManure or Act.SowedClover or Act.TurnedClover or Act.KeptSeed:
                        fieldHours++;
                        break;
                }
            }
            personHours += living;
            TrackStays(occupied, stays);
            if (tick % Year != 0) continue;
            int year = tick / Year;
            if (year != years && year is not (4 or 8 or 12 or 16 or 25) && year % 50 != 0) continue;
            long standing = camps.Sum(c => (long)(c.Field?.Portions ?? 0));
            if (ripened != eaten + keptSeed + lostRipe + standing + deposited ||
                SuppressCropRows && (sown + replanted + ripened + fieldHours != 0) ||
                starved != people.Count(p => p.Goal.Code == Act.Starved))
                throw new InvalidDataException($"Inconsistent agriculture census on seed {seed} at hour {tick}.");
            if (rules.HasCropStorage)
            {
                long pending = camps.Sum(c => c.Reserve?.Count(s => s.Food.Crop != null) ?? 0) +
                    camps.Count(c => c.Pot?.Portion?.Food.Crop != null) +
                    people.Count(p => p.Wage?.Food.Crop != null) + people.Count(p => p.Trek?.Food?.Crop != null);
                if (deposited != meals + trailMeals + losses + fodder + resown + pending ||
                    camps.Any(c => c.Reserve?.Length > ReserveCapacity))
                    throw new InvalidDataException($"Unaccounted stored crop on seed {seed} at hour {tick}.");
                storage.Add(new { year, deposited, meals, trailMeals, losses, fodder, resown, pending });
            }
            census.Add(new
            {
                year,
                living,
                births = people.Length - founders,
                bornToNonFounders = people.Count(p => p.ParentId >= founders),
                starved,
                personHours,
                hungryHours,
                seekingHours,
                pickingHours,
                fieldHours,
                shoreFruit,
                wildFruit,
                orchardFruit,
                storedLosses,
                sown,
                replanted,
                failedBeforeRipening,
                ripened,
                eaten,
                keptSeed,
                lostRipe,
                standing,
                moves,
                sites = stays.Values.Count(s => s.Last == tick),
                decadeSites = stays.Values.Count(s => s.Best >= 10 * Year),
                longestStay = stays.Values.Select(s => s.Best).DefaultIfEmpty().Max(),
                launches,
                orchards,
                incidents
            });
        }
        if (rules.HasCropStorage) return new { seed, rules = rules.Label(), rows = true, founders, census, storage };
        return new { seed, rules = rules.Label(), rows = !SuppressCropRows, founders, census };
    }
}
