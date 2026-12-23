namespace Firmament.Core;

public sealed partial class World
{
    private void SharePoles(Person?[] partners)
    {
        bool Free(Person p) => p.Lesson != null && Adult(p, tick) && p.Goal.Since != tick &&
            partners[p.Id] == null && p.TimberFrom == null && p.Ember == null &&
            p.Provision is not { StoredAt: null } && HasSpareHour(p) && ChildOf(p.Id, tick) == null;

        // The seeker remembers the uncovered bed. Only the resident at the
        // other woodpile can see whether there's a pole to spare.
        List<int> nearby = [];
        foreach (var seeker in people)
        {
            if (seeker.Expedition is not { } trip || seeker.Base?.Site != trip.From ||
                trip.Food != null && (!rules.HasTrade || trip.Offered || seeker.Hunger + 1 >= Hungry - 4) ||
                seeker.Goal.Code == Act.TrailMeal || seeker.Goal.Code == Act.TimberStop && seeker.Fatigue > 0 ||
                seeker.Sites?.Any(s => s.Site == trip.From && s.Tick >= trip.Since && !s.Ruins && !s.Roofed) != true)
                continue;

            // The handoff can replace a search, but cannot interrupt a meal or a rest.
            var returning = seeker with { Expedition = null };
            if (!Free(returning)) continue;
            FindPeopleWithinStep(seeker.At, nearby);
            foreach (int id in nearby)
            {
                var resident = people[id];
                var site = resident.At;
                if (resident.Base?.Site != site || site == trip.From || !Free(resident)) continue;
                int index = CampIndex(site);
                if (trip.Food is { } food)
                {
                    if (TryTrade(seeker, resident, index, trip, food)) break;
                    continue;
                }
                if (TakeSpare(index) is not { } pole) continue;

                string place = $"({site.X}, {site.Y})";
                people[resident.Id] = PoleWork(resident, Act.GavePole,
                    $"Gave {seeker.Name} the spare at {place}. Kept one pole for our roof. {Origin(pole)}", site, pole);
                returning = RememberEncounter(returning, resident, Act.GiftedPole);
                people[seeker.Id] = PoleWork(returning with { TimberFrom = pole.Tree }, Act.GotPole,
                    $"Asked {resident.Name} at {place} for a pole. I'll carry it back to ({trip.From.X}, {trip.From.Y}). " +
                    Origin(pole), site, pole);
                break;
            }
        }
    }
}
