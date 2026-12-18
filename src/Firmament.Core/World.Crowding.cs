using System.Text.Json.Serialization;

namespace Firmament.Core;

// A remembered shortage belongs to the witness, not to everybody in the valley.
public sealed record Crowding(Cell Site, int Since, int Witnesses, int Portions);
public sealed record Trek(int Since, Cell From, int LeaderId, int? PartnerId, Provision? Food,
    int Heading, Cell? Previous = null, int? LastWater = null, Cell? Bank = null);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Crowding? Pressure { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Trek? Trek { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LastTrekAt { get; init; }
}

public sealed partial class World
{
    private const int ReconsiderDays = 14;
    private readonly Dictionary<Cell, int> occupancy = [];

    public static bool IsExpansionEvent(Act code) =>
        code is >= Act.TaughtSkill and <= Act.LostRation or Act.SurveyedSite or Act.WonderedAboutRiver;

    private static string NeighborsSeen(int count) => count == 1 ? "one other person" : $"{count} other people";

    private void NoticeCrowding(Person p)
    {
        if (!Adult(p, tick) || p.Dead || p.Voyage != null || p.Expedition != null || p.Trip is { EndedAt: null }) return;
        if (p.Pressure != null)
        {
            if (tick - p.Pressure.Since >= ReconsiderDays * 24 || p.Goal.Code == Act.Adopt)
                people[p.Id] = p with { Pressure = null };
            return;
        }
        if (tick - p.LastTrekAt < ReconsiderDays * 24 || p.Goal.Code == Act.Adopt) return;
        bool lost = p.Goal.Since == tick && p.Goal.Code is Act.MissedOut or Act.Refused;
        // Once a day at the bed, or immediately after losing a claim. Nobody
        // sees through a distant roof or counts people beyond one step.
        if (!lost && ((tick + p.Id) % 24 != 0 || p.At != (p.Base?.Site ?? Residence(p)))) return;
        // Everyone has moved. Count independent people once, on the first
        // observation this hour, and leave the observer out of their own count.
        if (occupancy.Count == 0)
            foreach (var other in people)
                if (!other.Dead && !Dependent(other, tick))
                    occupancy[other.At] = occupancy.GetValueOrDefault(other.At) + 1;
        int nearby = occupancy[p.At] - 1;
        foreach (var site in Valley.Neighbors(p.At, Wraps)) nearby += occupancy.GetValueOrDefault(site);
        if (nearby < (lost ? 1 : 2)) return;
        int portions = 0;
        foreach (int id in VisiblePatches(p.At, stackalloc int[5])) portions += patches[id].Portions;
        if (p.Base?.Site == p.At) portions += camps.Single(c => c.Site == p.At).Reserve?.Length ?? 0;
        if (!lost && portions > nearby) return;

        people[p.Id] = p with { Pressure = new(p.At, tick, nearby, portions) };
        string reason = lost ? "I came away empty-handed." : "There isn't a portion apiece.";
        Record(p, Act.FeltCrowded, $"At ({p.At.X}, {p.At.Y}) I see {NeighborsSeen(nearby)} and {Portions(portions)}. " +
            $"{reason} I'll look for room once I can pack food.", null, p.Base?.Site == p.At ? p.At : null);
    }

    // Set aside the hour, never the fruit. Ordinary claims and previously
    // promised stores are settled before the party knows whether it can go.
    private void ArrangeTreks(Person?[] partners)
    {
        bool Ready(Person p) => p.Goal.Since != tick && partners[p.Id] == null && p.Trek == null &&
            p.Provision == null && p.TimberFrom == null && p.Ember == null && p.Goal.Code != Act.TrailMeal &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) &&
            (p.LastTrekAt == null || tick - p.LastTrekAt >= ReconsiderDays * 24) &&
            Adult(p, tick) && p.Hunger < 30 && p.Fatigue < 16 && p.Thirst < 32 && HasSpareHour(p) &&
            p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane) &&
            ChildOf(p.Id, tick) is not { Hunger: >= ShareSize };

        Span<int> visible = stackalloc int[5];
        foreach (var p in people)
        {
            bool curious = rules.HasExpeditionParties && (p.Detour > 0 || p.Pursuit!.WillTry(Ambition.Explore));
            if (p.Pressure == null && !curious || !Ready(p)) continue;
            Patch? patch = null;
            foreach (int id in VisiblePatches(p.At, visible))
                if (patches[id].Portions > (patch?.Portions ?? 1)) patch = patches[id];
            if (patch == null) continue;
            var companion = rules.HasExpeditionParties && patch.Portions >= 3 && ChildOf(p.Id, tick) == null
                ? people.FirstOrDefault(q => q.Id != p.Id && q.At.Distance(p.At, Wraps) <= 1 &&
                    Ready(q) && ChildOf(q.Id, tick) == null &&
                    Recall(q, p.Id)?.Refused != true && Recall(p, q.Id)?.Refused != true &&
                    (q.Pressure != null || q.Detour > 0 || q.Pursuit!.WillTry(Ambition.Explore) ||
                        q.Pursuit.WillTry(Ambition.Build) || q.Base == null && q.Lesson != null))
                : null;
            if (p.Pressure == null && companion == null) continue;
            int heading = frontier!.Sample(p.Home.X, p.Home.Y, 80 + tick / 24) % 4;
            var trek = new Trek(tick, p.At, p.Id, companion?.Id, new(patch.Id, tick), heading);
            people[p.Id] = p with { Trek = trek };
            if (companion != null) people[companion.Id] = companion with { Trek = trek with { PartnerId = p.Id } };
        }
    }

    private void PackForTrek(Person leader, Trek trek)
    {
        var companion = trek.PartnerId is int id ? people[id] : null;
        int size = companion == null ? 1 : 2;
        var patch = patches[trek.Food!.PatchId];
        bool enough = patch.Portions > size;
        if (enough) patches[patch.Id] = patch = patch with { Portions = patch.Portions - size };
        string why = leader.Pressure is { } pressure
            ? $"At hour {pressure.Since} I saw {NeighborsSeen(pressure.Witnesses)} at ({pressure.Site.X}, {pressure.Site.Y})."
            : leader.Pursuit!.WillTry(Ambition.Explore) ? Motivation(leader.Pursuit, Ambition.Explore)
            : "I'm willing to go farther for a better food supply.";

        void Pack(Person p, Act code, string reason)
        {
            // The organizer picks the fruit. A companion can wrap the two
            // portions without having seen the tree on the other side.
            bool inSight = p.At.Distance(patch.Site, Wraps) <= 1;
            var ready = (inSight ? Remember(p, patch) : p) with { LastTrekAt = tick };
            string remains = inSight ? $" {Portions(patch.Portions)} left." : "";
            people[p.Id] = enough
                ? SetGoal(ready with { Pressure = null }, code,
                    $"{reason} Packed a portion from {patch.Name}.{remains} " +
                    $"Eat before hour {trek.Food.SpoilsAt}.", patch.Id, p.Base?.Site == p.At ? p.At : null)
                : SetGoal(ready with { Trek = null }, Act.NoSurplus,
                    $"Only {Portions(patch.Portions)} left at {patch.Name}. We couldn't take {size} and leave one. " +
                    "I'll stay here.", patch.Id);
        }

        if (companion == null) Pack(leader, Act.SoughtRoom, $"{why} I'll seek a new place to live.");
        else
        {
            Pack(leader, Act.FormedParty, $"{why} {companion.Name} and I will look for a new home together.");
            Pack(companion, Act.JoinedParty, $"While {leader.Name} gathered fruit, I wrapped our rations.");
        }
    }

    private void FinishTrekHour()
    {
        occupancy.Clear();
        foreach (var p in people)
        {
            if (p.Trek is not { } trek)
            {
                NoticeCrowding(p);
                continue;
            }
            if (trek.Since == tick)
            {
                if (trek.LeaderId == p.Id) PackForTrek(p, trek);
                continue;
            }
            if (p.Goal.Since == tick && p.Goal.Code is Act.Adopt or Act.Camped)
            {
                if (p.Goal.Code == Act.Adopt && trek.LeaderId == p.Id && trek.PartnerId is int id &&
                    people[id].Base is { } home && home.Since == tick && home.Site == p.At)
                    Record(p, Act.SettledTogether,
                        $"{people[id].Name} and I settled at ({p.At.X}, {p.At.Y}). We left together at hour {trek.Since}.",
                        p.Goal.PatchId, p.At);
                people[p.Id] = p with { Trek = null };
                continue;
            }
            // An ordinary claim can lose, or result in an offer to a hungry
            // stranger. Honor the meal exchange even though the search failed.
            if (p.Goal.Since == tick && p.Goal.Code is Act.MissedOut or Act.Offer or Act.WaitForShare)
            {
                Record(p, Act.AbandonedTrek, "There wasn't enough fruit left to settle here.", p.Goal.PatchId);
                people[p.Id] = p with { Trek = null };
            }
        }
    }
}
