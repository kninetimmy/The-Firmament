using Firmament.Core;

namespace Firmament.Host;

internal sealed class Launch
{
    public int? Seed { get; private set; }
    public int? Ticks { get; private set; }
    public int Port { get; private set; } = 5080;
    public bool Paused { get; private set; }
    public bool Regrowth { get; private set; } = true;
    public RuleSet Rules { get; private set; } = RuleSet.Valley;
    public string? Name { get; private set; }
    public bool Create { get; private set; }
    public bool Boot { get; private set; }

    public static Launch Parse(string[] args)
    {
        var options = new Launch();
        RuleSet? selected = null;
        void Select(RuleSet level)
        {
            if (selected != null && selected != level)
                throw new ArgumentException("Choose only one ruleset.");
            selected = level;
        }

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--paused":
                    options.Paused = true;
                    break;
                case "--no-regrowth":
                    options.Regrowth = false;
                    break;
                case "--rules" when i + 1 < args.Length:
                    Select(RuleSets.Parse(args[++i]));
                    break;
                case "--boot":
                    options.Boot = true;
                    break;
                case "--new" or "--open" when i + 1 < args.Length && options.Name is null:
                    options.Create = args[i] == "--new";
                    options.Name = args[++i];
                    break;
                case "--seed" or "--ticks" or "--port" when i + 1 < args.Length &&
                    int.TryParse(args[i + 1], out int n) && n >= 0:
                    if (args[i] == "--seed") options.Seed = n;
                    else if (args[i] == "--ticks") options.Ticks = n;
                    else options.Port = n;
                    i++;
                    break;
                default:
                    Select(args[i] switch
                    {
                        "--first-week" => RuleSet.FirstWeek,
                        "--frontier" => RuleSet.Camps,
                        "--seasons" => RuleSet.Seasonal,
                        "--shelters" => RuleSet.Shelters,
                        "--planet" => RuleSet.Planet,
                        "--migration" => RuleSet.Migration,
                        "--riverbanks" => RuleSet.Riverbanks,
                        "--shared-camps" => RuleSet.SharedCamps,
                        "--teaching" => RuleSet.Teaching,
                        "--lifetimes" => RuleSet.Lifetimes,
                        "--timber" => RuleSet.Timber,
                        "--families" => RuleSet.Families,
                        "--shared-care" => RuleSet.SharedCare,
                        "--food-sharing" => RuleSet.FoodSharing,
                        "--food-storage" => RuleSet.FoodStorage,
                        "--first-fire" => RuleSet.FirstFire,
                        "--river-journeys" => RuleSet.RiverJourneys,
                        "--route-teaching" => RuleSet.RouteTeaching,
                        "--embers" => RuleSet.Embers,
                        "--camp-stores" => RuleSet.CampStores,
                        "--ages" => RuleSet.Ages,
                        "--reserves" => RuleSet.Reserves,
                        "--councils" => RuleSet.Councils,
                        "--camp-families" => RuleSet.CampFamilies,
                        "--inheritance" => RuleSet.Inheritance,
                        "--expeditions" => RuleSet.Expeditions,
                        "--settlements" => RuleSet.Settlements,
                        "--timber-regrowth" => RuleSet.TimberRegrowth,
                        "--pole-sharing" => RuleSet.PoleSharing,
                        "--food-and-water" => RuleSet.FoodAndWater,
                        "--trust" => RuleSet.Trust,
                        "--trade" => RuleSet.Trade,
                        "--traditions" => RuleSet.Traditions,
                        _ => throw new ArgumentException("Usage: Firmament.Host [--new NAME | --open NAME [--boot]] " +
                            "[--seed N] [--ticks N | --paused] [--rules LABEL | rules alias] [--no-regrowth] [--port N]")
                    });
                    break;
            }
        }
        bool opening = options.Name != null && !options.Create;
        if (options.Port is < 1 or > 65535) throw new ArgumentException("Port must be 1–65535.");
        if (options.Boot && (!opening || options.Paused))
            throw new ArgumentException("--boot requires --open without --paused.");
        if (opening && (options.Seed != null || options.Ticks != null || selected != null || !options.Regrowth))
            throw new ArgumentException("--open uses the saved seed, hour and rules.");
        if (selected.HasValue) options.Rules = selected.Value;
        return options;
    }

    public string SavePath()
    {
        if (Name is not { Length: >= 1 and <= 48 } || !char.IsAsciiLetterOrDigit(Name[0]) ||
            Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ArgumentException("Use a save name of 1–48 letters, digits or hyphens, starting with a letter or digit.");

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!Path.IsPathFullyQualified(local)) throw new IOException("Local application data is unavailable.");
        string root = Path.Combine(local, "The Firmament", "Worlds");
        if (Create) Directory.CreateDirectory(root);
        string path = Path.Combine(root, $"world-{Name.ToLowerInvariant()}.sqlite3");
        if (new FileInfo(path).LinkTarget != null)
            throw new IOException("The world file must not be a symbolic link.");
        if (!Create && !File.Exists(path)) throw new FileNotFoundException($"No saved world at {path}.");
        return path;
    }
}
