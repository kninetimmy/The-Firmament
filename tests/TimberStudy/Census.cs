using System.Text.Json;

namespace Firmament.Core;

// Compile this census alongside the core sources so it can read the end of
// each hour without copying the entire incident journal into every sample.
public sealed partial class World
{
    private const int Year = Frontier.HoursPerYear;

    public static void Main(string[] args)
    {
        if (args is ["--settlements" or "--sowing", var version, "--seed", var value, "--years", var length] &&
            int.TryParse(value, out int start) && start >= 0 &&
            int.TryParse(length, out int spanYears) && spanYears is >= 1 and <= 500)
        {
            var level = RuleSets.Parse(version);
            if (!level.HasTowns) throw new ArgumentException("Use frontier-88 or later for a settlement study.");
            var world = new World(start, regrowth: true, level, history: null) { DecisionWorkers = 1 };
            Console.WriteLine(JsonSerializer.Serialize(args[0] == "--sowing"
                ? world.MeasureFood(spanYears, sowing: true) : world.MeasureSettlements(spanYears)));
            return;
        }
        if (args is ["--agriculture" or "--crop-storage" or "--grower-first", ..])
        {
            bool rowStudy = args[0] == "--agriculture";
            if ((rowStudy && args.Length < 2) ||
                args[(rowStudy ? 2 : 1)..] is not ["--seed", var number, "--years", var span] ||
                !int.TryParse(number, out int seed) || seed < 0 ||
                !int.TryParse(span, out int years) || years is < 1 or > 500)
                throw new ArgumentException("Usage: TimberStudy (--agriculture RULE | --crop-storage | --grower-first) --seed N --years 1..500");
            var level = rowStudy ? RuleSets.Parse(args[1]) : RuleSet.Fertility;
            if (level != RuleSet.Fertility && !level.HasReclamationExpeditions)
                throw new ArgumentException("Use frontier-79 or frontier-106 and later for an agriculture study.");
            var (before, after) = args[0] switch
            {
                "--crop-storage" => (RuleSet.Fertility, RuleSet.CropStorage),
                "--grower-first" => (RuleSet.CropStorage, RuleSet.GrowerFirst),
                _ => (level, level)
            };
            foreach (bool baseline in new[] { true, false })
            {
                var world = new World(seed, regrowth: true, baseline ? before : after, history: null)
                {
                    SuppressCropRows = !baseline && rowStudy,
                    DecisionWorkers = level.HasGranaries ? 1 : null
                };
                var result = world.rules.HasGranaries ? world.MeasureFood(years) : world.MeasureAgriculture(years);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
            return;
        }
        if (args is ["--continent" or "--trade-care" or "--livelihoods", var label, "--seed", var seedText, "--years", var duration] &&
            int.TryParse(seedText, out int chosen) && chosen >= 0 &&
            int.TryParse(duration, out int horizon) && horizon is >= 1 and <= 500)
        {
            var level = RuleSets.Parse(label);
            if (args[0] == "--livelihoods" && !level.HasLivelihoods)
                throw new ArgumentException("Use frontier-62 or later for a livelihoods study.");
            bool tradeCare = args[0] == "--trade-care";
            if (tradeCare && !level.HasTradeStops)
                throw new ArgumentException("Use frontier-60 or later for a trade and care study.");
            if (!level.HasCuriosity) throw new ArgumentException("Use frontier-52 or later for a continental study.");
            var world = new World(chosen, regrowth: true, level, history: null);
            var result = args[0] == "--livelihoods" ? world.MeasureLivelihoods(horizon) :
                tradeCare ? world.MeasureTradeCare(horizon) : world.MeasureContinent(horizon);
            Console.WriteLine(JsonSerializer.Serialize(result));
            return;
        }
        if (args is ["--growth", "frontier-48" or "frontier-49" or "frontier-50" or "frontier-51" or "frontier-52", .. var options] &&
            options is [] or ["--years", "25" or "50" or "100"])
        {
            var level = RuleSets.Parse(args[1]);
            int years = options.Length == 0 ? 100 : int.Parse(options[1]);
            Parallel.For(1421, 1431, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
            {
                var world = new World(seed, regrowth: true, level, history: null);
                Console.WriteLine(JsonSerializer.Serialize(world.MeasureGrowth(years)));
            });
            return;
        }
        if (args is ["--families" or "--family-days" or "--households"])
        {
            StudyFamilyDays(args[0] switch
            {
                "--households" => RuleSet.Households,
                "--family-days" => RuleSet.FamilyDays,
                _ => RuleSet.Boats
            });
            return;
        }
        var pair = args switch
        {
            [] => new[] { RuleSet.Settlements, RuleSet.TimberRegrowth },
            ["--decisions"] => new[] { RuleSet.TimberRegrowth, RuleSet.FoodAndWater },
            _ => throw new ArgumentException("Usage: TimberStudy [--decisions|--families|--family-days|--households|--growth frontier-48/49/50/51/52 [--years 25|50|100]|--continent RULE --seed N --years 1..500|--trade-care RULE --seed N --years 1..500|--livelihoods RULE --seed N --years 1..500|--settlements RULE --seed N --years 1..500|--sowing RULE --seed N --years 1..500|--agriculture RULE --seed N --years 1..500|--crop-storage --seed N --years 1..500|--grower-first --seed N --years 1..500]")
        };
        var cases = from seed in Enumerable.Range(1421, 10)
                    from rules in pair
                    select (seed, rules);
        Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = 4 }, trial =>
        {
            var world = new World(trial.seed, regrowth: true, trial.rules, history: null);
            Console.WriteLine(JsonSerializer.Serialize(world.Measure()));
        });
    }

    // A handoff counts. An empty hour or a ruin interrupts the run.
    private void TrackStays(HashSet<Cell> occupied, Dictionary<Cell, (int Last, int Run, int Best)> stays)
    {
        foreach (var camp in camps)
        {
            if (camp.IsRuin(tick) || !occupied.Contains(camp.Site)) continue;
            var old = stays.GetValueOrDefault(camp.Site);
            int run = old.Last == tick - 1 ? old.Run + 1 : 1;
            stays[camp.Site] = (tick, run, Math.Max(run, old.Best));
        }
    }

    private object Measure()
    {
        var occupied = new HashSet<Cell>();
        var stays = new Dictionary<Cell, (int Last, int Run, int Best)>();
        var census = new List<object>();
        int lastBirth = 0;
        int lastRoofer = 0;
        int gaps = 0;
        int longestGap = 0;
        int without = 0;
        int decadeAt50 = 0;
        if (people.Length != 30) throw new InvalidDataException("Unexpected founding party.");

        for (int h = 1; h <= 200 * Year; h++)
        {
            Advance();
            occupied.Clear();
            int alive = 0, roofers = 0, learned = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                alive++;
                if (p.BornAt == h) lastBirth = h;
                if (p.Lesson != null) roofers++;
                if (p.Lesson?.TeacherId != null) learned++;
                if (p.Base != null) occupied.Add(p.Base.Site);
            }
            if (roofers > 0) lastRoofer = h;
            if (alive > 0 && roofers == 0 && lastRoofer > 0)
            {
                if (without == 0) gaps++;
                longestGap = Math.Max(longestGap, ++without);
            }
            else without = 0;

            TrackStays(occupied, stays);
            if (h == 50 * Year) decadeAt50 = Lasted(10);
            if (h % Year == 0 && h / Year is 25 or 50 or 100 or 200)
                census.Add(new { year = h / Year, alive, roofers, learned });
        }

        int Lasted(int years) => stays.Values.Count(s => s.Best >= years * Year);
        var longest = stays.MaxBy(s => s.Value.Best);
        var children = people.Where(p => p.BornAt > 0).ToArray();
        int End(Person p) => p.Dead ? p.Goal.Since : tick + 1;
        var parents = children.Select(p => p.ParentId!.Value).ToHashSet();
        var cuts = events.Where(e => e.Code == Act.Fell).ToArray();
        var recorded = cuts.Select(e => new Felling(e.Tree!.Value, e.Tick, e.PersonId));
        if (!recorded.SequenceEqual(fellings) || children.Length != events.Count(e => e.Code == Act.Born) ||
            people.Count(p => p.Dead) != events.Count(e => e.Code is Act.Died or Act.Starved) ||
            lastBirth != (children.LastOrDefault()?.BornAt ?? 0))
            throw new InvalidDataException($"Census disagrees with {rules.Label()} seed {seed}.");

        return new
        {
            seed,
            rules = rules.Label(),
            census,
            births = children.Length,
            adults = children.Count(p => End(p) - p.BornAt >= 20 * Year),
            parents = children.Count(p => parents.Contains(p.Id)),
            lastBirth,
            extinctAt = people.All(p => p.Dead) ? people.Max(p => p.Goal.Since) : (int?)null,
            hunger = people.Count(p => p.Goal.Code == Act.Starved),
            decadeAt50,
            oneYear = Lasted(1),
            decade = Lasted(10),
            generation = Lasted(20),
            longest = longest.Value.Best,
            site = longest.Value.Best > 0 ? longest.Key : (Cell?)null,
            lastRoofer,
            gaps,
            longestGap,
            students = children.Count(p => p.Lesson?.TeacherId != null),
            practiced = children.Count(p => p.Lesson?.Practiced == true),
            cuts = cuts.Length,
            recuts = cuts.Length - cuts.Select(e => e.Tree).Distinct().Count(),
            incidents = events.Count
        };
    }
}
