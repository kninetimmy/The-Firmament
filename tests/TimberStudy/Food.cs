namespace Firmament.Core;

public sealed partial class World
{
    // A town field's FarmCrop survives on the provision, not the incident.
    // Count actions here; the access probe observes the actual portions.
    private object MeasureFood(int years)
    {
        int founders = people.Length;
        long incidents = events.Count, personHours = 0, hungryHours = 0;
        long expired = 0, roof = 0, ruins = 0, travellingMeals = 0, travellingLosses = 0;
        Dictionary<Act, long> counts = [];
        Dictionary<int, Provision> travelling = [];
        HashSet<int> teachers = [];
        HashSet<Cell> lost = [];
        int? firstFind = null, firstRow = null, firstLesson = null;
        int rediscoveries = 0;
        List<object> census = [];
        long Count(Act action) => counts.GetValueOrDefault(action);

        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            events.Clear();
            Advance();
            incidents += events.Count;
            foreach (var e in events)
            {
                counts[e.Code] = Count(e.Code) + 1;
                switch (e.Code)
                {
                    case Act.FoundSeedling:
                        firstFind ??= tick;
                        if (lost.Remove(e.CampSite!.Value)) rediscoveries++;
                        break;
                    case Act.Sowed:
                        firstRow ??= tick;
                        break;
                    case Act.TaughtSowing:
                        teachers.Add(e.PersonId);
                        firstLesson ??= tick;
                        break;
                    case Act.LostSowing:
                        lost.Add(e.CampSite!.Value);
                        break;
                    case Act.LostGranaryFood:
                        if (e.Detail.StartsWith("The food was too old.", StringComparison.Ordinal)) expired++;
                        else if (e.Detail.StartsWith("The roof gave way.", StringComparison.Ordinal)) roof++;
                        else if (e.Detail.StartsWith("The camp fell to ruin.", StringComparison.Ordinal)) ruins++;
                        else throw new InvalidDataException(e.Detail);
                        break;
                    case Act.LedParty or Act.JoinedFounders:
                        if (people[e.PersonId].Trek is not { March: not null, Food: { DriedAt: not null } food })
                            throw new InvalidDataException($"Missing founding ration for {e.PersonId} at H{tick}.");
                        travelling.Add(e.PersonId, food);
                        break;
                    // A marching parent may reserve a third instead of emitting AteRation.
                    case Act.AteRation or Act.SavedShare or Act.LostRation when travelling.Remove(e.PersonId, out var ration):
                        if (e.PatchId != ration.PatchId || e.Crop != ration.Crop)
                            throw new InvalidDataException($"Unexpected founding ration for {e.PersonId} at H{tick}.");
                        if (e.Code == Act.LostRation) travellingLosses++;
                        else travellingMeals++;
                        break;
                }
            }

            int living = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                living++;
                if (p.Hunger >= Hungry) hungryHours++;
            }
            personHours += living;
            if (tick % Year != 0) continue;
            int year = tick / Year;
            if (year != years && year is not (4 or 8 or 12 or 16 or 25) && year % 50 != 0) continue;

            long sown = Count(Act.Sowed), replanted = Count(Act.Replanted), sownFields = Count(Act.SowedField);
            long rowMeals = Count(Act.Harvested), fieldMeals = Count(Act.AteFieldCrop);
            long storedRows = Count(Act.StoredCrop), storedFields = Count(Act.HarvestedField);
            long starved = Count(Act.Starved);
            if (starved != people.Count(p => p.Goal.Code == Act.Starved) ||
                SuppressCropRows && (sown + replanted + sownFields + rowMeals + fieldMeals + storedRows + storedFields != 0 ||
                    camps.Any(c => c.Field != null || c.Farmland != null)))
                throw new InvalidDataException($"Inconsistent food census on seed {seed} at H{tick}.");

            long deposits = Count(Act.StockedGranary), meals = Count(Act.GranaryMeal);
            long packed = Count(Act.LedParty) + Count(Act.JoinedFounders);
            int remaining = camps.Sum(c => c.Granary?.Stock.Count ?? 0);
            if (expired + roof + ruins != Count(Act.LostGranaryFood) ||
                deposits != expired + roof + ruins + meals + packed + remaining ||
                packed != travellingMeals + travellingLosses + travelling.Count ||
                travelling.Count != people.Count(p => p.Trek is { March: not null, Food: not null }) ||
                travelling.Any(t => people[t.Key].Trek?.Food != t.Value))
                throw new InvalidDataException($"Unbalanced granaries on seed {seed} at H{tick}.");

            var survivors = people.Where(p => !p.Dead).ToArray();
            var homes = survivors.Select(p => p.Base?.Site).ToHashSet();
            var pupils = people.Where(p => p.Sowing?.Lesson != null).ToArray();
            if (pupils.Length != Count(Act.LearnedSowing) || pupils.Length != Count(Act.TaughtSowing) ||
                people.Count(p => p.Sowing?.Find != null) != Count(Act.FoundSeedling))
                throw new InvalidDataException($"Unbalanced sowing lessons on seed {seed} at H{tick}.");
            census.Add(new
            {
                year,
                living,
                starved,
                personHours,
                hungryHours,
                sown,
                replanted,
                sownFields,
                rowMeals,
                fieldMeals,
                storedRows,
                storedFields,
                launches = Count(Act.LaunchedBoat),
                orchards = Count(Act.PlantedOrchard),
                firstFind,
                firstRow,
                firstLesson,
                finds = Count(Act.FoundSeedling),
                teachers = teachers.Count,
                pupils = pupils.Length,
                pupilGrowers = pupils.Count(p => p.Farming is { Harvests: > 0 }),
                knowers = survivors.Count(p => p.Sowing != null),
                losses = Count(Act.LostSowing),
                rediscoveries,
                occupiedRoofs = camps.Count(c => c.Shelter?.Covered == true && !c.IsRuin(tick) && homes.Contains(c.Site)),
                towns = Count(Act.FoundedTown),
                ports = Count(Act.FoundedPort),
                townHomes = CountTownHomes(survivors),
                shelfLosses = Count(Act.CampLoss),
                walks = Count(Act.SoughtGranary),
                deposits,
                expired,
                roof,
                ruins,
                meals,
                packed,
                travellingMeals,
                travellingLosses,
                inTransit = travelling.Count,
                remaining,
                incidents
            });
        }
        return new { seed, rules = rules.Label(), rows = !SuppressCropRows, founders, census };
    }
}
