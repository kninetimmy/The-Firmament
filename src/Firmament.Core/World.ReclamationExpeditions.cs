using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record StemSight(Cell Site, int Tick);

// Remember the fallen frame, not a reservation on the site or the tree.
public sealed record RebuildTrip(Cell Site, int FallenAt, int Since)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StemSight? Stem { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RebuildTrip? Rebuild { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<StemSight> KnownStems { get; init; }
}

public sealed partial class World
{
    private const int RememberStemHours = 5 * Frontier.HoursPerYear;
    private static int RebuildLimit(RuleSet level) => level.HasRememberedTimber ? 96 : RememberCampHours;

    // Like a timber seeker, the walker can see this cell and its four neighbors.
    // Movement settles after cuts. A stump replaces the earlier sighting only in this view.
    private Person ObserveStems(Person p)
    {
        Span<Cell> view = stackalloc Cell[5];
        int count = frontier!.Neighbors(p.At, view);
        view[count] = p.At;
        var old = p.KnownStems;
        ImmutableArray<StemSight>.Builder? seen = null;
        foreach (var site in view[..(count + 1)])
            if (p.AllowsBridgeStep(p.At, site) && CanCut(p, site, beforeClaims: false))
                (seen ??= ImmutableArray.CreateBuilder<StemSight>()).Add(new(site, tick));

        // Most steps change no distant memories. Copy only on a new sighting or a loss.
        var prior = old.AsSpan();
        for (int i = 0; i < prior.Length; i++)
        {
            var sight = prior[i];
            if (tick - sight.Tick < RememberStemHours && p.At.Distance(sight.Site, Wraps) > 1)
                seen?.Add(sight);
            else if (seen == null)
            {
                seen = ImmutableArray.CreateBuilder<StemSight>();
                seen.AddRange(prior[..i]);
            }
        }
        if (seen == null) return p;
        return p with { KnownStems = seen.Count == 0 ? default : seen.ToImmutable() };
    }

    private bool CanKeepRebuilding(Person p, RebuildTrip trip) =>
        p.Base == null && p.Claim == null && !p.SawHomeRoof && p.Provision == null && p.Ember == null &&
        p.Wage == null && p.Trek == null && p.Crossing == null && ChildOf(p.Id, tick) == null &&
        tick - trip.Since < RebuildLimit(rules);

    private (Cell Step, int Distance)? StemWalk(Person p, RebuildTrip trip, Cell tree)
    {
        int left = RebuildLimit(rules) - (tick - trip.Since);
        // The last step can be onto a stem seen beside the trail. Planning it
        // doesn't add the cell to the resident's actual walk.
        if (!Valley.OnTrail(p, tree)) p = p with { Trail = [.. p.Trail!, tree] };
        if (Valley.Route(terrain, p, tree, 0, Wraps) is not { } there ||
            Valley.Route(terrain, p with { At = tree }, trip.Site, 0, Wraps) is not { } back) return null;
        // A wedge, a cut and clearance are separate hours. Allow for the needs
        // that will come due on both legs, not another full day after every stop.
        int hours = there.Distance + back.Distance + (p.WedgeAt == null ? 3 : 2);
        int stops = (p.Fatigue + hours) / Tired + (p.Hunger + hours) / Hungry +
            (p.Thirst + hours * HourlyThirst(frontier!.Terrain(p.At))) / Thirsty;
        return hours + stops <= left ? there : null;
    }

    private (StemSight Stem, Cell Step, int Distance)? RememberedStem(Person p, RebuildTrip trip)
    {
        (StemSight Stem, Cell Step, int Distance)? best = null;
        foreach (var stem in p.KnownStems.AsSpan())
        {
            if (stem.Site == trip.Stem?.Site || tick - stem.Tick >= RememberStemHours ||
                StemWalk(p, trip, stem.Site) is not { } walk || walk.Distance > 20 || walk.Distance >= best?.Distance) continue;
            best = (stem, walk.Step, walk.Distance);
        }
        return best;
    }

    private Decision? SeekRebuildTimber(Person p, FallenTimber ruin, Sighting food)
    {
        if (ChildOf(p.Id, tick) != null || IsFarmland(p.At)) return null;
        var trip = new RebuildTrip(p.At, ruin.Tick, tick);
        Cell step;
        string plan;
        if (rules.HasRememberedTimber)
        {
            if (!Valley.OnTrail(p, p.At) || RememberedStem(p, trip) is not { } walk) return null;
            trip = trip with { Stem = walk.Stem };
            step = walk.Step;
            plan = $"I saw a straight stem at {BoatPoint(walk.Stem.Site)} at hour {walk.Stem.Tick}. I'll check it.";
        }
        else
        {
            if ((CanCut(p, p.At) ? p.At : TimberStep(p)) is not { } next) return null;
            step = next;
            plan = step == p.At ? "I see a straight stem here." : "I'll look for a straight stem and bring it back.";
        }
        return () => (SetGoal(p with { At = step, Rebuild = trip }, Act.SoughtRebuildTimber,
            $"I inspected the ruin at {BoatPoint(p.At)}. Even with {Pieces(ruin.Pieces)} under the stones, " +
            $"I'm one pole short of a roof. {plan}", food.PatchId, p.At), null);
    }

    private Person RestOnRebuildTrip(Person p, RebuildTrip trip) => SetGoal(RestOnRoad(p), Act.RestedOnTrail,
        $"Stopped to rest on the timber trail for {BoatPoint(trip.Site)}.");

    private Person FindRebuildTimber(Person p, RebuildTrip trip, bool canCut)
    {
        var worker = SearchForTimber(p, new(trip.Since, trip.Site), canCut);
        if (worker.Goal.Code is not (Act.MissedTimber or Act.EndedSearch)) return WinterTimber(p, worker);
        Record(worker, Act.AbandonedRebuild, $"No pole for the ruin at {BoatPoint(trip.Site)}.", null, trip.Site);
        return worker with { Rebuild = null };
    }

    private Person ContinueRebuild(Person p, RebuildTrip trip)
    {
        Person Stop(string why) => SetGoal(p with { Rebuild = null }, Act.AbandonedRebuild,
            $"I gave up rebuilding at {BoatPoint(trip.Site)}. {why}", campSite: trip.Site);

        if (p.TimberFrom == null && trip.Stem is { } stem)
        {
            if (p.Fatigue >= Tired) return RestOnRebuildTrip(p, trip);
            if (StemWalk(p, trip, stem.Site) is not { } route) return Stop("I can't get the pole back in time.");
            if (p.At != stem.Site)
            {
                var walker = p with { At = route.Step };
                return WinterTimber(p, KeepsGoal(p, Act.SeekWood) ? walker : SetGoal(walker, Act.SeekWood,
                    $"Following my trail to the stem I saw at {BoatPoint(stem.Site)} at hour {stem.Tick}."));
            }
            if (!CanCut(p, p.At))
            {
                if (RememberedStem(p, trip) is { } other)
                    return SetGoal(p with { Rebuild = trip with { Stem = other.Stem } }, Act.MissedTimber,
                        $"Only a stump remains at {BoatPoint(p.At)}. I'll try the stem I saw at " +
                        $"{BoatPoint(other.Stem.Site)} at hour {other.Stem.Tick}.");
                Record(p, Act.MissedTimber, $"Only a stump remains at {BoatPoint(p.At)}.", null);
                return Stop("Someone else cut the stem I remembered.");
            }
        }

        if (p.At != trip.Site)
        {
            if (p.Fatigue >= Tired) return RestOnRebuildTrip(p, trip);
            if (p.TimberFrom is not { } tree) return FindRebuildTimber(p, trip, CanCut(p, p.At));
            if (Valley.Route(terrain, p, trip.Site, 0, Wraps) is not { } walk) return Stop("I can't find a way back.");
            var carrier = p with { At = walk.Step };
            if (walk.Step != trip.Site)
                return KeepsGoal(p, Act.HaulingTimber) ? carrier : SetGoal(carrier, Act.HaulingTimber,
                    $"Carrying one pole from {BoatPoint(tree)} back to the ruin at {BoatPoint(trip.Site)}.",
                    campSite: trip.Site);
            return SetGoal(carrier, Act.ReturnedToRuin,
                $"I carried one pole from {BoatPoint(tree)} back to {BoatPoint(trip.Site)}. " +
                "I'll check the ground again before clearing it.", campSite: trip.Site);
        }

        if (FindCamp(p.At)?.Debris?.Tick != trip.FallenAt) return Stop("The fallen frame I saw is gone.");
        if (IsFarmland(p.At)) return Stop("The ground is under cultivation.");
        return ReclaimSite(p)?.Invoke().Person ?? Stop(p.TimberFrom == null ? "I came back without a pole." :
            "I need unclaimed ground, fresh water and food in reach before I can clear this bed.");
    }

    // Rules 107–109 replaced both sailors' trails but kept their earlier sightings.
    // The chart and the first two steps survive losing the bed, ruin and death.
    private static int? LegacyPortDeparture(Snapshot state, Person p)
    {
        if (p.Trail is not [var site, var plot, ..] || plot != p.Home ||
            !Frontier.Contains(site, true) || !Frontier.Contains(plot, true) || site.Distance(plot, true) != 1 ||
            (uint)p.Id >= state.People.Length || !ReferenceEquals(state.People[p.Id], p)) return null;

        var port = state.CampRows?.FirstOrDefault(c => c?.Site == site);
        if (port is not { Uses: > 0, Origin: { ReturnHeading: int heading, PartnerId: int mate, Founders: null } chart } ||
            chart.LeaderId == mate || p.Id != chart.LeaderId && p.Id != mate ||
            chart.DepartedAt <= 0 || chart.DepartedAt >= port.Founded || chart.SettledAt != port.Founded ||
            port.Founded > state.Tick || !Frontier.Contains(chart.From, true))
            return null;

        // The crossing is straight, with at least six sea cells between the shores.
        int distance = site.Distance(chart.From, true);
        if (heading is < 0 or > 3 || distance < 7 || site.X != chart.From.X && site.Y != chart.From.Y ||
            Valley.Neighbors(site, true)[heading].Distance(chart.From, true) != distance - 1) return null;

        // A shipmate may have founded another port since settling here.
        bool Sailed(int id) => (uint)id < state.People.Length &&
            state.People[id] is { BirthHome: not null, LastTrekAt: int last, Goal: not null } sailor &&
            sailor.Id == id && Adult(sailor, chart.DepartedAt) && last >= port.Founded && last <= state.Tick &&
            (last > port.Founded || sailor.Trail is [var at, var home, ..] && at == site && home == sailor.Home) &&
            (!sailor.Dead || last < sailor.Goal.Since && sailor.Goal.Since <= state.Tick);

        return Sailed(chart.LeaderId) && Sailed(mate) ? chart.DepartedAt : null;
    }

    private static void ValidateReclamationExpeditions(Snapshot state, bool allowLegacyPortMemories)
    {
        var level = state.Level;
        Frontier? land = null;
        foreach (var p in state.People)
        {
            int? departure = null;
            bool Valid(StemSight sight, bool memory = false)
            {
                if (sight is not { Tick: > 0 } || sight.Tick > state.Tick || p.BornAt is not int born ||
                    sight.Tick <= born || p.Goal == null || p.Dead && sight.Tick >= p.Goal.Since ||
                    state.Seed < 0 || !(land ??= new(state.Seed, true, true)).HasTimber(sight.Site)) return false;
                if (new TrailLookup(p.Trail, buildIndex: true).WithinStep(sight.Site)) return true;
                if (!memory || !allowLegacyPortMemories || level.HasPortMemories) return false;
                departure ??= LegacyPortDeparture(state, p);
                return sight.Tick < departure;
            }

            if (!p.KnownStems.IsDefault && (!level.HasRememberedTimber || p.KnownStems.IsEmpty ||
                p.KnownStems.Any(s => !Valid(s, memory: true)) ||
                p.KnownStems.DistinctBy(s => s.Site).Count() != p.KnownStems.Length))
                throw new InvalidDataException($"Invalid stem sightings for {p.Name} at hour {state.Tick}.");
            if (p.Rebuild is not { } trip) continue;
            if (!level.HasReclamationExpeditions || p.Dead || p.Lesson == null || p.Base != null ||
                trip.FallenAt < 1 || trip.FallenAt > trip.Since || trip.Since > state.Tick ||
                state.Tick - trip.Since >= RebuildLimit(level) ||
                level.HasRememberedTimber != (trip.Stem != null) ||
                trip.Stem is { } stem && (!Valid(stem) || trip.Since - stem.Tick >= RememberStemHours ||
                    p.TimberFrom != null && p.TimberFrom != stem.Site) ||
                !Frontier.Contains(trip.Site, true) || p.Trail?.Contains(trip.Site) != true ||
                p.Sites?.Any(s => s.Site == trip.Site && s.Tick >= trip.Since && s.Tick <= state.Tick) != true ||
                p.Goal.Code == Act.ReturnedToRuin && p.At != trip.Site ||
                p.Goal.Code is Act.Fell or Act.HaulingTimber or Act.ReturnedToRuin && p.TimberFrom == null ||
                p.TimberFrom is { } tree && state.Fellings?.Any(f => f.PersonId == p.Id && f.Site == tree &&
                    f.Tick > trip.Since && f.Tick <= state.Tick) != true)
                throw new InvalidDataException($"Invalid rebuilding trip for {p.Name} at hour {state.Tick}.");
        }
    }
}
