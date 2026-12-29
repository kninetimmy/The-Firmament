using System.Text.Json;
namespace Firmament.Core;

public sealed partial class World
{
    private const int Year = Frontier.HoursPerYear;
    private readonly Dictionary<int, CampSight> mail = [];
    private int direct, messages, over24, maxReach, maxDirect, maxAge;
    private readonly HashSet<int> informed = [];

    // Only the search reads this mailbox. The shelf and every other decision still use personal sightings.
    private IEnumerable<CampSight> StudyNews(Person p) =>
        mail.TryGetValue(p.Id, out var news) ? p.Sites!.Append(news) : p.Sites!;

    private void Hear(bool relay)
    {
        foreach (var (id, news) in mail)
            if (people[id].Dead || tick - news.Tick >= RememberCampHours - 1 ||
                PriorSighting(people[id], news.Site)?.Tick >= news.Tick)
                mail.Remove(id);

        Dictionary<Cell, List<Person>>? listeners = null;
        if (relay)
        {
            listeners = [];
            foreach (var p in people)
            {
                if (p.Dead || !Adult(p, tick) || p.Crossing != null || p.Voyage != null ||
                    !(Practiced(p, TownTrade.Drying) || Practiced(p, TownTrade.Pottery))) continue;
                if (!listeners.TryGetValue(p.At, out var list)) listeners[p.At] = list = [];
                list.Add(p);
            }
        }
        foreach (var teller in people)
        {
            if (teller.Dead || teller.Sites == null || !Adult(teller, tick) ||
                teller.Crossing != null || teller.Voyage != null) continue;
            foreach (var sight in teller.Sites)
            {
                if (sight.Work == TownTrade.None) continue;
                int gap = teller.At.Distance(sight.Site, Wraps);
                if (sight.Tick == tick && Practiced(teller, sight.Work))
                {
                    direct++;
                    maxDirect = Math.Max(maxDirect, gap);
                    if (gap > 1) throw new InvalidDataException("Direct sight outside earshot");
                }
                if (gap <= 1 || tick - sight.Tick >= RememberCampHours - 1 ||
                    listeners == null || !listeners.TryGetValue(teller.At, out var hearers)) continue;
                foreach (var p in hearers)
                {
                    if (teller.Id == p.Id || !Practiced(p, sight.Work) ||
                        (p.Base?.Site ?? Residence(p)) == sight.Site ||
                        PriorSighting(p, sight.Site) is { } own && (own.Tick >= sight.Tick || own.Work == sight.Work) ||
                        mail.TryGetValue(p.Id, out var previous) && previous.Tick >= sight.Tick) continue;
                    mail[p.Id] = new(sight.Site, sight.Tick, false) { Work = sight.Work };
                    messages++;
                    informed.Add(p.Id);
                    if (gap > 24) over24++;
                    maxReach = Math.Max(maxReach, gap);
                    maxAge = Math.Max(maxAge, tick - sight.Tick);
                }
            }
        }
    }

    private sealed class Move(int id, int hour, int change, int fromOrigin, bool linked)
    {
        public int Id => id;
        public int Hour => hour;
        public int Change => change;
        public int FromOrigin => fromOrigin;
        public bool Linked => linked;
        public bool Repeat { get; set; }
        public bool? Stayed { get; set; }
    }

    private object Run(int years, bool relay)
    {
        var origin = people[0].Home;
        var moves = new WorkMoves(origin);
        int starved = 0, shifts = 0, steps = 0, relayedSteps = 0, walks = 0, relayedWalks = 0;
        int maxStart = 0, relayedMoves = 0, movesPast100 = 0, movesPast24 = 0;
        int? firstUse = null;
        int distantWalks = 0;
        Dictionary<int, int> receiptGap = [];
        Dictionary<int, (int Hour, Cell Site, bool Relay)> last = [];
        List<Move> paid = [];
        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            events.Clear();
            var before = (Person[])people.Clone();
            Advance();
            foreach (var e in events)
            {
                if (e.Code == Act.Starved) starved++;
                if (e.Code == Act.WorkedNextDoor) shifts++;
                if (e.CampSite is not Cell site) continue;
                int id = e.PersonId;
                if (e.Code is Act.MovedForWork or Act.PreservedStock or Act.ShapedPot)
                    moves.Observe(this, e, site);
                if (e.Code == Act.SoughtWork)
                {
                    steps++;
                    bool via = mail.TryGetValue(id, out var letter) && letter.Site == site;
                    if (via) { relayedSteps++; firstUse ??= tick; }
                    bool continuing = last.TryGetValue(id, out var prev) && prev.Hour == tick - 1 && prev.Site == site;
                    if (!continuing)
                    {
                        walks++;
                        if (via)
                        {
                            relayedWalks++;
                            if (receiptGap[id] > 24) distantWalks++;
                        }
                        maxStart = Math.Max(maxStart, before[id].At.Distance(site, Wraps));
                    }
                    last[id] = (tick, site, via || continuing && prev.Relay);
                }
                if (e.Code == Act.MovedForWork)
                {
                    int fromOrigin = origin.Distance(site, Wraps);
                    int change = (events.FirstOrDefault(a => a.PersonId == id && a.Code == Act.Leave)?.CampSite
                        ?? Residence(people[id])).Distance(site, Wraps);
                    if (fromOrigin > 100) movesPast100++;
                    if (fromOrigin > 24) movesPast24++;
                    bool linked = last.TryGetValue(id, out var prev) && prev.Site == site && prev.Hour == tick - 1 && prev.Relay;
                    if (linked) relayedMoves++;
                    paid.Add(new(id, tick, change, fromOrigin, linked));
                }
                if (e.Code is Act.PreservedStock or Act.ShapedPot && people[id].Wage != null &&
                    people[id].Base is { } bed && bed.Site == site && bed.Since < tick &&
                    paid.FindLast(x => x.Id == id && x.Hour == bed.Since) is { } shift) shift.Repeat = true;
            }
            foreach (var move in paid)
                if (move.Hour + Year == tick)
                    move.Stayed = !people[move.Id].Dead && people[move.Id].Base?.Since == move.Hour;
            moves.Anniversary(this);
            var oldMail = new Dictionary<int, CampSight>(mail);
            Hear(relay);
            foreach (var (id, letter) in mail)
                if (oldMail.GetValueOrDefault(id) != letter)
                    receiptGap[id] = people[id].At.Distance(letter.Site, Wraps);
        }
        var living = people.Where(p => !p.Dead).ToArray();
        return new
        {
            seed,
            rules = rules.Label(),
            relay,
            tick,
            living = living.Length,
            starved,
            shifts,
            direct,
            maxDirect,
            messages,
            listeners = informed.Count,
            over24,
            maxReach,
            maxAge,
            firstUse,
            steps,
            walks,
            maxStart,
            distantWalks,
            relayedSteps,
            relayedWalks,
            relayedMoves,
            movesPast24,
            movesPast100,
            employment = moves.Summary(this, living),
            paid
        };
    }

    public static void Main(string[] args)
    {
        int years = int.Parse(args[0]);
        foreach (var arg in args.Skip(1))
            foreach (bool relay in new[] { false, true })
            {
                var world = new World(int.Parse(arg), true, RuleSet.SettlementStreets, null) { DecisionWorkers = 1 };
                Console.WriteLine(JsonSerializer.Serialize(world.Run(years, relay)));
            }
    }
}
