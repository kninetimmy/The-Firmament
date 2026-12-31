using System.Text.Json;

namespace Firmament.Core;

public sealed partial class World
{
    // A town field's FarmCrop survives on the provision, not the incident.
    // Count actions here; the access probe observes the actual portions.
    private object MeasureFood(int years, bool sowing = false)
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

        if (sowing && rules.HasCooling) activeWraps = [];
        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            events.Clear();
            Advance();
            if (activeWraps != null) ObserveOutcomes();
            incidents += events.Count;
            foreach (var e in events)
            {
                counts[e.Code] = Count(e.Code) + 1;
                if (sowing && rules.HasSowingDiscovery &&
                    e.Code is Act.Sowed or Act.Replanted or Act.SowedField or Act.SowedClover or Act.PlantedOrchard &&
                    (people[e.PersonId].Sowing is not { } skill || skill.Tick >= e.Tick))
                    throw new InvalidDataException($"Ungated {e.Code} by {e.PersonId} on seed {seed} at H{tick}.");
                switch (e.Code)
                {
                    case Act.FoundSeedling when sowing:
                        firstFind ??= tick;
                        if (lost.Remove(e.CampSite!.Value)) rediscoveries++;
                        break;
                    case Act.Sowed when sowing:
                        firstRow ??= tick;
                        break;
                    case Act.TaughtSowing when sowing:
                        teachers.Add(e.PersonId);
                        firstLesson ??= tick;
                        break;
                    case Act.LostSowing when sowing:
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

            // The granary access probe compares the original agriculture JSON byte for byte.
            var foodCensus = new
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
            };
            if (!sowing)
            {
                census.Add(foodCensus);
                continue;
            }

            var survivors = people.Where(p => !p.Dead).ToArray();
            var homes = survivors.Select(p => p.Base?.Site).ToHashSet();
            var pupils = people.Where(p => p.Sowing?.Lesson != null).ToArray();
            if (pupils.Length != Count(Act.LearnedSowing) || pupils.Length != Count(Act.TaughtSowing) ||
                people.Count(p => p.Sowing?.Find != null) != Count(Act.FoundSeedling))
                throw new InvalidDataException($"Unbalanced sowing lessons on seed {seed} at H{tick}.");
            var report = JsonSerializer.SerializeToNode(foodCensus)!.AsObject();
            report["firstFind"] = firstFind;
            report["firstRow"] = firstRow;
            report["firstLesson"] = firstLesson;
            report["finds"] = Count(Act.FoundSeedling);
            report["teachers"] = teachers.Count;
            report["pupils"] = pupils.Length;
            report["pupilGrowers"] = pupils.Count(p => p.Farming is { Harvests: > 0 });
            report["knowers"] = survivors.Count(p => p.Sowing != null);
            report["losses"] = Count(Act.LostSowing);
            report["rediscoveries"] = rediscoveries;
            report["occupiedRoofs"] = camps.Count(c => c.Shelter?.Covered == true && !c.IsRuin(tick) && homes.Contains(c.Site));
            report["towns"] = Count(Act.FoundedTown);
            report["ports"] = Count(Act.FoundedPort);
            report["townHomes"] = JsonSerializer.SerializeToNode(CountTownHomes(survivors));
            if (rules.HasCooling)
            {
                report["outcomes"] = JsonSerializer.SerializeToNode(TechnologyOutcomes(Count));
                var skills = people.SelectMany(p => p.Practices ?? []).ToArray();
                if (skills.Count(c => c.Lesson != null) != Count(Act.LearnedPractice) ||
                    Count(Act.LearnedPractice) != Count(Act.TaughtPractice))
                    throw new InvalidDataException($"Unbalanced craft lessons on seed {seed} at H{tick}.");
                report["practices"] = JsonSerializer.SerializeToNode(Enum.GetValues<Act>()
                    .Where(code => EnabledPractice(rules, code))
                    .ToDictionary(code => code.ToString(), code => new
                    {
                        uses = Count(code),
                        discoveries = skills.Count(c => c.Method == code && c.Lesson == null),
                        pupils = skills.Count(c => c.Method == code && c.Lesson != null),
                        pupilsWhoUsed = skills.Count(c => c.Method == code && c.Lesson != null && c.FirstUse != null),
                        living = survivors.Count(p => KnowsPractice(p, code))
                    }));
            }
            census.Add(report);
        }
        return new { seed, rules = rules.Label(), rows = !SuppressCropRows, founders, census };
    }
}
