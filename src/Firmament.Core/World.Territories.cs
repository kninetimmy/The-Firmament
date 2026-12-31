using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

// The meeting place is the enduring identity. A ruined seat retains its name
// and the two original votes, so that a traveller can still name their home.
public sealed record Territory(string Name, int FoundedAt, int FounderId, int WitnessId,
    ImmutableList<BoundaryMark> Claims);
public sealed record BoundaryMark(Cell Site, int MarkedAt, int PersonId, int SecondId);
public sealed record Allegiance(Cell Seat, int Since);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Territory? Territory { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Allegiance? Allegiance { get; init; }
}

public sealed partial class World
{
    // A name on the map must distinguish even two villages that have never
    // met. Only the local landscape and the speakers supply the words.
    private HashSet<string>? territoryNames;

    private string TerritoryName(Camp camp, Person speaker, Person witness)
    {
        territoryNames ??= camps.Where(c => c.Territory != null)
            .Select(c => c.Territory!.Name).ToHashSet(StringComparer.Ordinal);
        string[] endings = frontier!.Neighbors(camp.Site).Any(s => frontier.Terrain(s) is 'o' or 'O') ?
            ["haven", "port", "strand", "shore"] :
            camp.Well != null ? ["well", "water", "spring", "wells"] :
            frontier.Shore(camp.Site) != null ? ["bank", "mouth", "bend", "side"] :
            ["stead", "wick", "hold", "field"];
        int choice = frontier.Sample(camp.Site.X, camp.Site.Y, camp.Commons!.OpenedAt);
        string root = choice % 2 == 0 ? speaker.Name[(speaker.Name.LastIndexOf(' ') + 1)..] : speaker.Name.Split(' ')[0];
        string name = root + endings[choice / 2 % endings.Length];
        if (territoryNames.Add(name)) return name;
        name = $"{witness.Name.Split(' ')[0]}’s {name}";
        if (territoryNames.Add(name)) return name;
        for (int n = 2; ; n++)
        {
            string distinct = FormattableString.Invariant($"{name} {n}");
            if (territoryNames.Add(distinct)) return distinct;
        }
    }

    private Camp LapseTerritory(Camp camp, Territory territory)
    {
        Record(people[territory.FounderId], Act.LapsedTerritory,
            $"The meeting place at {BoatPoint(camp.Site)} fell to ruin. " +
            $"The claims of {territory.Name} lapsed. Marks lost: {territory.Claims.Count}.",
            null, camp.Site);
        return camp with { Territory = territory with { Claims = [] } };
    }

    // The two residents must each be able to trace the proposed ground.
    // They have no access to other councils' maps. Their claims may overlap.
    private (Act Vote, Cell Site, string Why)? BoundaryVote(Camp camp, Person first, Person second)
    {
        if (camp.Territory is not { Claims.Count: > 0 } territory)
            return AllowsCamp(camp.Site)
                ? (Act.NamedTerritory, camp.Site, $"We share the meeting place opened at hour {camp.Commons!.OpenedAt}.")
                : null;

        var marks = territory.Claims;
        var last = marks[^1];
        var a = new TrailLookup(first.Trail, buildIndex: true);
        var b = new TrailLookup(second.Trail, buildIndex: true);
        // Review from the newest edge inward. Earlier marks always form a
        // connected territory even if a new generation gives up the last step.
        if (marks.Count > 1 && tick - last.MarkedAt >= Frontier.HoursPerYear / 4 &&
            !a.Contains(last.Site) && !b.Contains(last.Site))
            return (Act.WithdrewBoundary, last.Site,
                $"Neither of us knows the ground marked at hour {last.MarkedAt}.");

        var claimed = marks.Select(m => m.Site).ToHashSet();
        Span<Cell> around = stackalloc Cell[4];
        foreach (var mark in marks)
        {
            int count = frontier!.Neighbors(mark.Site, around);
            foreach (var site in around[..count])
            {
                if (claimed.Contains(site) || !a.Contains(site) || !b.Contains(site) ||
                    Frontier.Water(frontier.Terrain(site))) continue;
                if (!rules.HasCommonGround)
                    return (Act.ExtendedBoundary, site, $"We both walked this ground beside {BoatPoint(mark.Site)}.");
                if (first.Memory.Any(m => patches[m.PatchId].Site == site) &&
                    second.Memory.Any(m => patches[m.PatchId].Site == site))
                    return (Act.ExtendedBoundary, site, $"We both remember fruit here beside {BoatPoint(mark.Site)}.");
                if (PriorSighting(first, site) is { Roofed: true, Ruins: false } &&
                    PriorSighting(second, site) is { Roofed: true, Ruins: false })
                    return (Act.ExtendedBoundary, site, $"We both remember a roof here beside {BoatPoint(mark.Site)}.");
            }
        }
        return null;
    }

    private Person Pledge(Person p, Cell seat, string name)
    {
        if (p.Allegiance?.Seat == seat) return p;
        if (p.Allegiance is { } old)
            Record(p, Act.LeftTerritory, $"I left {RequiredCamp(old.Seat).Territory!.Name} to join {name}. " +
                $"I had pledged there at hour {old.Since}.", null, old.Seat);
        return p with { Allegiance = new(seat, tick) };
    }

    // Two consenting adults can speak for the shared roof. Newcomers can
    // keep their old allegiance until they choose to pledge at another seat.
    private void MeetAtBoundary(int index, Person?[] partners, List<int> nearby)
    {
        var camp = camps[index];
        var seat = camp.Site;
        var old = camp.Territory;
        var rule = camp.Mandate is { } voteHere && people[voteHere.KeeperId].At == seat
            ? voteHere : camp.Tally?.Vote;
        Person? first = null;
        foreach (var p in ResidentsAtShelf(seat, nearby))
        {
            if (!FreeForPractice(p, partners) || ChildOf(p.Id, tick) is { Hunger: >= ShareSize }) continue;
            bool local = p.Allegiance?.Seat == seat;
            if (p.Custom is { } custom && rule != null && custom.ShareLast != rule.Open)
            {
                if (!local) continue;
                people[p.Id] = SetGoal(p with { Allegiance = null }, Act.LeftTerritory,
                    $"I left {old!.Name}. The vote here at hour {rule.Since} conflicts with the rule I learned " +
                    $"at {BoatPoint(custom.Origin)}: {ReserveRule(custom.ShareLast)}.", campSite: seat);
                return;
            }

            if (!local && tick - p.Base!.Since < 24) continue;
            if (!local && old is { Claims.Count: > 0 })
            {
                people[p.Id] = SetGoal(Pledge(p, seat, old.Name), Act.JoinedTerritory,
                    $"I have shared this roof since hour {p.Base!.Since}. I pledged to {old.Name} at {BoatPoint(seat)}.",
                    campSite: seat);
                return;
            }

            if (first == null)
            {
                first = p;
                continue;
            }
            if (Recall(first, p.Id)?.Refused == true || Recall(p, first.Id)?.Refused == true) continue;
            if (BoundaryVote(camp, first, p) is not { } vote) continue;

            var territory = old ?? new Territory(TerritoryName(camp, first, p), tick, first.Id, p.Id, []);
            var marks = territory.Claims;
            var updated = vote.Vote == Act.WithdrewBoundary ? marks.RemoveAt(marks.Count - 1) :
                marks.Add(new(vote.Site, tick, first.Id, p.Id));
            camps[index] = camp.Use(tick) with { Territory = territory with { Claims = updated } };
            string motion = vote.Vote switch
            {
                Act.NamedTerritory => old == null ? $"name our home {territory.Name} and mark" :
                    $"restore {territory.Name} at",
                Act.ExtendedBoundary => $"extend {territory.Name} to",
                _ => $"withdraw the claim of {territory.Name} at"
            };
            string proposal = $"{motion} {BoatPoint(vote.Site)}";
            people[first.Id] = SetGoal(Pledge(first, seat, territory.Name), vote.Vote,
                $"{p.Name} and I voted to {proposal}. {vote.Why}", campSite: seat);
            people[p.Id] = SetGoal(Pledge(p, seat, territory.Name), Act.BackedBoundary,
                $"I seconded {first.Name}’s proposal to {proposal}. {vote.Why}", campSite: seat);
            return;
        }
    }

    private static void ValidateTerritories(Snapshot state, bool allowLegacyHistory)
    {
        var seats = new Dictionary<Cell, Territory>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        Frontier? land = null;
        bool Voter(int id, int at) => (uint)id < state.People.Length && state.People[id] is { } p &&
            p.Id == id && Adult(p, at) && (!p.Dead || p.Goal.Since > at);
        bool Pair(int a, int b, int at) => a != b && Voter(a, at) && Voter(b, at);

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp.Territory is not { } territory) continue;
            InvalidDataException Error() => new($"Invalid territory at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            if (!state.Level.HasTerritories || !Frontier.Contains(camp.Site, true) || state.Seed < 0 ||
                !seats.TryAdd(camp.Site, territory) || string.IsNullOrWhiteSpace(territory.Name) ||
                territory.Name.Length > 100 || territory.Name.Any(char.IsControl) || !names.Add(territory.Name) ||
                territory.FoundedAt <= 0 || territory.FoundedAt <= camp.Founded || territory.FoundedAt > state.Tick ||
                !Pair(territory.FounderId, territory.WitnessId, territory.FoundedAt) ||
                territory.Claims == null || territory.Claims.Count > 0 && (camp.Commons == null || camp.IsRuin(state.Tick)))
                throw Error();

            var seen = new HashSet<Cell>();
            int previous = territory.FoundedAt - 1;
            land ??= new(state.Seed, true, true);
            foreach (var mark in territory.Claims)
            {
                if (mark == null || !Frontier.Contains(mark.Site, true) ||
                    Frontier.Water(land.Terrain(mark.Site)) && !LegacyBridgeSeat() ||
                    mark.MarkedAt <= previous || mark.MarkedAt > state.Tick ||
                    !Pair(mark.PersonId, mark.SecondId, mark.MarkedAt) ||
                    mark.MarkedAt == territory.FoundedAt &&
                        (mark.PersonId != territory.FounderId || mark.SecondId != territory.WitnessId) ||
                    (seen.Count == 0 ? mark.Site != camp.Site : !land.Neighbors(mark.Site).Any(seen.Contains)) ||
                    !seen.Add(mark.Site)) throw Error();
                previous = mark.MarkedAt;
            }

            // Before dry-land camps a council could mark its own bridge deck.
            // Only authenticated checkpoints or a full replay can attest to it.
            bool LegacyBridgeSeat() => allowLegacyHistory && !state.Level.HasDryLandCamps && seen.Count == 0 &&
                Frontier.Fresh(land.Terrain(camp.Site)) &&
                state.CampRows!.Any(bank => bank.Roadworks?.Bridge is { } span && span.Deck == camp.Site &&
                    span.BuiltAt < camp.Founded && bank.Site != span.Landing &&
                    bank.Site.Distance(span.Deck, true) == 1 && span.Landing.Distance(span.Deck, true) == 1);
        }

        foreach (var person in state.People)
        {
            if (person.Allegiance is { } oath && (!seats.TryGetValue(oath.Seat, out var territory) ||
                oath.Since < territory.FoundedAt || oath.Since > state.Tick || !Voter(person.Id, oath.Since)))
                throw new InvalidDataException($"Invalid allegiance for {person.Name} at hour {state.Tick}.");
        }
    }
}
