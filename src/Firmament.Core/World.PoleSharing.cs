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
        foreach (var seeker in people)
        {
            if (seeker.Expedition is not { } trip || seeker.Base?.Site != trip.From ||
                trip.Food != null && (!Frontier.HasTrade(rules) || trip.Offered || seeker.Hunger + 1 >= Hungry - 4) ||
                seeker.Goal.Action == TrailMeal || seeker.Goal.Action == TimberStop && seeker.Fatigue > 0 ||
                seeker.Sites?.Any(s => s.Site == trip.From && s.Tick >= trip.Since && !s.Ruins && !s.Roofed) != true)
                continue;

            // The handoff can replace a search, but cannot interrupt a meal or a rest.
            var returning = seeker with { Expedition = null };
            if (!Free(returning)) continue;
            foreach (var resident in people)
            {
                var site = resident.At;
                if (resident.Base?.Site != site || site == trip.From ||
                    seeker.At.Distance(site, Wraps) > 1 || !Free(resident)) continue;
                int index = camps.FindIndex(c => c.Site == site);
                if (trip.Food is { } food)
                {
                    if (TryTrade(seeker, resident, index, trip, food)) break;
                    continue;
                }
                if (TakeSpare(index) is not { } pole) continue;

                string place = $"({site.X}, {site.Y})";
                people[resident.Id] = PoleWork(resident, GavePole,
                    $"Gave {seeker.Name} the spare at {place}. Kept one pole for our roof. {Origin(pole)}", site, pole);
                returning = RememberEncounter(returning, resident, "gave me a pole");
                people[seeker.Id] = PoleWork(returning with { TimberFrom = pole.Tree }, GotPole,
                    $"Asked {resident.Name} at {place} for a pole. I'll carry it back to ({trip.From.X}, {trip.From.Y}). " +
                    Origin(pole), site, pole);
                break;
            }
        }
    }
}
