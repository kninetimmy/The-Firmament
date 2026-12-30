using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Firmament.Core;

public sealed partial record Well
{
    internal static bool StudyShoring;
    internal const int StudyShoredDays = 7;
}

public sealed partial class World
{
    private sealed class Dig(Person digger, int hour, bool repeat, bool sameDigger, string purpose)
    {
        public int Hour { get; } = hour;
        public int Digger { get; } = digger.Id;
        public Cell Site { get; } = digger.At;
        public int Thirst { get; } = digger.Thirst;
        public bool Repeat { get; } = repeat;
        public bool SameDigger { get; } = sameDigger;
        public string Purpose { get; } = purpose;
        public int Home, Offered, Stone, NoPole, Lined, Collapsed, FirstDrink;
        public bool Standalone;
        public bool Open => Lined == 0 && Collapsed == 0;
    }

    private readonly List<Dig> studyDigs = [];
    private readonly Dictionary<Cell, Dig> studySites = [];

    private void StudyDug(Person p)
    {
        var purpose = p.Crossing != null ? "shore"
            : p.Trek?.Caravan != null ? "caravan"
            : p.Trek != null ? "party"
            : p.Base?.Site == p.At ? "home" : "other";
        var repeat = studySites.TryGetValue(p.At, out var prior);
        if (repeat && prior!.Collapsed == 0) throw new InvalidOperationException("Repeated dig without collapse.");
        var dig = new Dig(p, tick, repeat, prior?.Digger == p.Id, purpose);
        studyDigs.Add(dig);
        studySites[p.At] = dig;
    }

    private void StudyCollapsed(Camp camp)
    {
        var dig = studySites[camp.Site];
        dig.Collapsed = tick;
        dig.Standalone = camp.Uses == 0;
    }

    private void StudyOffered(Person p)
    {
        if (p.Base?.Site == p.At && studySites.TryGetValue(p.At, out var dig) && dig.Open && dig.Offered == 0)
            dig.Offered = tick;
    }

    private string Study(int historyHours, string arm, TextWriter digs)
    {
        long livingHours = 0, thirsty = 0, capped = 0, thirstSum = 0;
        int maxThirst = 0, longestCap = 0;
        var capRuns = new Dictionary<int, (int Hour, int Length)>();
        for (int h = 0; h < historyHours; h++)
        {
            int before = events.Count;
            Advance();
            foreach (var p in people)
            {
                if (p.Dead) continue;
                livingHours++;
                thirstSum += p.Thirst;
                maxThirst = Math.Max(maxThirst, p.Thirst);
                if (p.Thirst >= Thirsty) thirsty++;
                if (p.Thirst == 100)
                {
                    capped++;
                    int length = capRuns.TryGetValue(p.Id, out var run) && run.Hour == tick - 1 ? run.Length + 1 : 1;
                    capRuns[p.Id] = (tick, length);
                    longestCap = Math.Max(longestCap, length);
                }

                if (!studySites.TryGetValue(p.At, out var dig) || dig.Collapsed != 0) continue;
                if (p.Base?.Site == p.At && dig.Open && dig.Home == 0) dig.Home = tick;
                if (dig.FirstDrink == 0 && p.Goal is { Code: Act.Drank } && p.Goal.Since == tick) dig.FirstDrink = tick;
            }
            for (int i = before; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Code == Act.GatheredWellStone) studySites[e.CampSite!.Value].Stone = tick;
                if (e.Code == Act.LinedWell) studySites[e.CampSite!.Value].Lined = tick;
            }
        }

        var wells = camps.Where(c => c.Well != null).ToArray();
        var collapsedHoles = studyDigs.Where(d => d.Lined == 0 && d.Collapsed != 0).ToArray();
        int N(Act code) => events.Count(e => e.Code == code);
        int Count(string purpose) => studyDigs.Count(d => d.Purpose == purpose);
        if (N(Act.DugWell) != studyDigs.Count || N(Act.CollapsedWell) != studyDigs.Count(d => d.Collapsed != 0) ||
            N(Act.LinedWell) != studyDigs.Count(d => d.Lined != 0) ||
            N(Act.GatheredWellStone) != studyDigs.Count(d => d.Stone != 0) ||
            studyDigs.Count - N(Act.CollapsedWell) != wells.Length)
            throw new InvalidOperationException("Well episode ledger disagrees with the journal or final markers.");

        foreach (var d in studyDigs)
            digs.WriteLine(string.Join(",", seed, rules.Label(), arm, d.Site.X, d.Site.Y, d.Hour, d.Digger, d.Purpose, d.Thirst,
                d.Repeat, d.SameDigger, d.Home, d.Offered, d.Stone, d.NoPole, d.Lined, d.Collapsed, d.Standalone, d.FirstDrink));

        var historyHash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Observe())));
        return string.Join(",", seed, rules.Label(), arm, tick, livingHours, thirstSum, thirsty, capped, maxThirst, capRuns.Count, longestCap,
            people.Count(p => !p.Dead), N(Act.Starved), studyDigs.Count, studySites.Count, studyDigs.Count(d => d.Repeat),
            studyDigs.Count(d => d.SameDigger), studyDigs.Count(d => d.Repeat && d.Purpose == "home"),
            Count("home"), Count("caravan"), Count("party"), Count("shore"), Count("other"), N(Act.DryWell),
            N(Act.GatheredWellStone), N(Act.LinedWell), collapsedHoles.Length, collapsedHoles.Count(d => d.Standalone),
            collapsedHoles.Count(d => d.Stone != 0), collapsedHoles.Count(d => d.NoPole != 0),
            collapsedHoles.Count(d => d.Home != 0 && d.Stone == 0), N(Act.CollapsedWell), N(Act.SiltedWell),
            N(Act.TendedWell), wells.Length, wells.Count(c => c.Uses == 0), N(Act.MadeLandfall), historyHash);
    }

    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var rules = RuleSets.Parse(args[0]);
        Well.StudyShoring = args[1] switch
        {
            "base" => false,
            "stone" when rules.HasWellLifecycle => true,
            _ => throw new ArgumentException("Expected base or stone with well lifecycle rules.")
        };
        if (Environment.ProcessorCount != 1 ||
            new Well(0, 20) { Stage = Well.Hole }.Deadline != 140 ||
            new Well(0, 20) { Stage = Well.Hole, StoneAt = 21 }.Deadline != (Well.StudyShoring ? 188 : 140) ||
            new Well(0, 20) { Stage = Well.Lined, ChangedAt = 50 }.Deadline != 218)
            throw new InvalidOperationException("Expected one processor and the same deadlines except for a stoned hole.");

        using var digs = new StreamWriter(args[3]);
        digs.WriteLine("seed,rules,arm,x,y,dugAt,diggerId,purpose,thirst,repeat,sameAsPreviousDigger,firstHomeHour,firstWellWorkHour,stoneAt,firstNoPoleHour,linedAt,collapsedAt,standaloneOnCollapse,firstDrinkAt");
        Console.WriteLine("seed,rules,arm,hour,livingHours,thirstSum,thirst48,thirst100,peakThirst,residentsAt100,longestRunAt100,living,starved,dug,distinctSites,repeatDigs,sameDiggerRepeat,homeRepeat,homeDigs,caravanDigs,partyDigs,shoreDigs,otherDigs,dry,stoneGathered,lined,holeCollapses,standaloneHoleCollapses,stonedHoleCollapses,noPoleHoleCollapses,visitedUnstonedHoleCollapses,allCollapses,siltings,tended,finalMarkers,finalStandalone,landfalls,historyHash");
        foreach (int seed in args[2].Split(',').Select(int.Parse))
        {
            var world = new World(seed, rules: rules) { DecisionWorkers = 1 };
            Console.WriteLine(world.Study(2688, args[1], digs));
        }
    }
}
