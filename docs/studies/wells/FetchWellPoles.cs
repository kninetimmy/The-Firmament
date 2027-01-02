namespace Firmament.Core;

public sealed partial class World
{
    private bool studyFetch;

    // Borrow the remembered-stem route planner, not the ruin or a reservation on the tree.
    private sealed class Fetch(RebuildTrip route, Well hole, int gatherer)
    {
        public RebuildTrip Route { get; } = route;
        public Well Hole { get; } = hole;
        public int Gatherer { get; } = gatherer;
        public StemSight Stem => Route.Stem!;
        public int WorkedAt = route.Since, CutAt, ReturnedAt;

        public bool Walking(Person p, int hour) => WorkedAt == hour && CutAt == 0 &&
            p.Goal.Code is Act.SeekWood or Act.Discover or Act.RestedOnTrail;
    }

    private readonly Dictionary<int, Fetch> fetches = [];

    private Decision? FetchPole(Person p, Well well)
    {
        if (p.Lesson == null || p.Lesson.Tick >= tick || p.Provision != null || ChildOf(p.Id, tick) != null ||
            !Valley.OnTrail(p, p.At)) return null;
        var route = new RebuildTrip(p.At, well.DugAt, tick);
        if (RememberedStem(p, route) is not { } walk || p.At.Distance(walk.Stem.Site, Wraps) <= 1 ||
            tick + 2 * walk.Distance + (p.WedgeAt == null ? 2 : 1) >= well.Deadline) return null;

        return () =>
        {
            var dig = studySites[p.At];
            if (dig.Hour != well.DugAt || dig.Stone != well.StoneAt || dig.Stone >= tick || dig.NoPole == 0 ||
                p.TimberFrom != null || walk.Stem.Tick >= tick)
                throw new InvalidOperationException($"Unverified well pole departure: {p.Id} at {tick}.");
            var stones = events.Last(e => e.Tick == well.StoneAt && e.Code == Act.GatheredWellStone && e.CampSite == p.At);
            fetches[p.Id] = new(route with { Stem = walk.Stem }, well, stones.PersonId);
            var walker = SetGoal(p with { At = walk.Step }, Act.SeekWood,
                $"The stones at {BoatPoint(p.At)} need a pole. I'll check the stem I saw at " +
                $"{BoatPoint(walk.Stem.Site)} at hour {walk.Stem.Tick}.", campSite: p.At);
            return (WinterTimber(p, walker), null);
        };
    }

    private Person FollowStem(Person p, Fetch trip)
    {
        // WellWork is after urgent needs. A different duty cancels the outward walk.
        trip.WorkedAt = tick;
        var tree = trip.Stem.Site;
        if (p.Base?.Site != trip.Route.Site || tick >= trip.Hole.Deadline ||
            p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane ||
            StemWalk(p, trip.Route, tree) is not { } walk)
            return EndSearch(p, "I can't keep looking for a well pole.");
        if (p.Fatigue >= Tired) return RestOnRebuildTrip(p, trip.Route);
        if (p.At != tree) return WinterTimber(p, SetGoal(p with { At = walk.Step }, Act.SeekWood,
            $"Following my trail to the stem at {BoatPoint(tree)} for the well."));
        if (!CanCut(p, tree, beforeClaims: false))
            return SetGoal(p, Act.MissedTimber, $"No stem remains at {BoatPoint(tree)}.");

        var worker = WinterTimber(p, CutTimber(p));
        if (worker.Goal.Code == Act.Fell)
        {
            if (worker.TimberFrom != tree || fellings[^1] != new Felling(tree, tick, p.Id))
                throw new InvalidOperationException($"Missing cut for {p.Id} at {tick}.");
            trip.CutAt = tick; // Ordinary hauling and WellWork decide what happens to the load.
        }
        return worker;
    }

    private StreamWriter OpenFetchTrace()
    {
        var trace = new StreamWriter($"{seed}-fetch.csv");
        trace.WriteLine("seed,resident,leftAt,homeX,homeY,dugAt,stoneAt,gatherer,treeX,treeY,seenAt,hour,x,y,action,thirst,hunger,fatigue,wedgeAt,cutAt,carrying,returnedAt,lined");
        return trace;
    }

    private void TraceFetches(TextWriter trace, int before)
    {
        foreach (var (id, trip) in fetches)
        {
            var p = people[id];
            var home = trip.Route.Site;
            var tree = trip.Stem.Site;
            bool carrying = trip.CutAt != 0 && p.TimberFrom == tree;
            if (carrying && p.At == home && trip.ReturnedAt == 0) trip.ReturnedAt = tick;
            bool lined = false;
            if (trip.ReturnedAt != 0 && !carrying && studySites[home].Hour == trip.Hole.DugAt)
                for (int i = before; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.PersonId == id && e.Code == Act.LinedWell && e.Tree == tree && e.CampSite == home)
                        lined = true;
                }
            trace.WriteLine(string.Join(",", seed, id, trip.Route.Since, home.X, home.Y, trip.Hole.DugAt,
                trip.Hole.StoneAt, trip.Gatherer, tree.X, tree.Y, trip.Stem.Tick, tick, p.At.X, p.At.Y, p.Goal.Code,
                p.Thirst, p.Hunger, p.Fatigue, p.WedgeAt, trip.CutAt, carrying, trip.ReturnedAt, lined));
            if (p.Dead || !carrying && !trip.Walking(p, tick)) fetches.Remove(id);
        }
    }
}
