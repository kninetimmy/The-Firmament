namespace Firmament.Host;

internal sealed class Launch
{
    public int? Seed { get; private set; }
    public int? Ticks { get; private set; }
    public int Port { get; private set; } = 5080;
    public bool Paused { get; private set; }
    public bool Regrowth { get; private set; } = true;
    public bool FirstWeek { get; private set; }
    public bool Explore { get; private set; }
    public bool Seasons { get; private set; }
    public bool Shelters { get; private set; }
    public bool Planet { get; private set; }
    public bool Migration { get; private set; }
    public bool Riverbanks { get; private set; }
    public bool SharedCamps { get; private set; }
    public bool Teaching { get; private set; }
    public bool Lifetimes { get; private set; }
    public bool Timber { get; private set; }
    public bool Families { get; private set; }
    public bool SharedCare { get; private set; }
    public bool FoodSharing { get; private set; }
    public bool FoodStorage { get; private set; }
    public bool FoodAndWater { get; private set; }
    public bool Trust { get; private set; }
    public bool Trade { get; private set; }
    public bool Traditions { get; private set; }
    public bool PoleSharing { get; private set; }
    public bool TimberRegrowth { get; private set; }
    public bool Settlements { get; private set; }
    public bool Expeditions { get; private set; }
    public bool Inheritance { get; private set; }
    public bool CampFamilies { get; private set; }
    public bool Councils { get; private set; }
    public bool Reserves { get; private set; }
    public bool Ages { get; private set; }
    public bool CampStores { get; private set; }
    public bool Embers { get; private set; }
    public bool RouteTeaching { get; private set; }
    public bool RiverJourneys { get; private set; }
    public bool FirstFire { get; private set; }
    public string? Name { get; private set; }
    public bool Create { get; private set; }
    public bool Boot { get; private set; }

    public static Launch Parse(string[] args)
    {
        var options = new Launch();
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
                case "--first-week":
                    options.FirstWeek = true;
                    break;
                case "--frontier":
                    options.Explore = true;
                    break;
                case "--traditions":
                    options.Explore = true;
                    options.Traditions = true;
                    break;
                case "--trade":
                    options.Explore = true;
                    options.Trade = true;
                    break;
                case "--trust":
                    options.Explore = true;
                    options.Trust = true;
                    break;
                case "--food-and-water":
                    options.Explore = true;
                    options.FoodAndWater = true;
                    break;
                case "--pole-sharing":
                    options.Explore = true;
                    options.PoleSharing = true;
                    break;
                case "--timber-regrowth":
                    options.Explore = true;
                    options.TimberRegrowth = true;
                    break;
                case "--settlements":
                    options.Explore = true;
                    options.Settlements = true;
                    break;
                case "--expeditions":
                    options.Explore = true;
                    options.Expeditions = true;
                    break;
                case "--inheritance":
                    options.Explore = true;
                    options.Inheritance = true;
                    break;
                case "--camp-families":
                    options.Explore = true;
                    options.CampFamilies = true;
                    break;
                case "--councils":
                    options.Explore = true;
                    options.Councils = true;
                    break;
                case "--reserves":
                    options.Explore = true;
                    options.Reserves = true;
                    break;
                case "--ages":
                    options.Explore = true;
                    options.Ages = true;
                    break;
                case "--camp-stores":
                    options.Explore = true;
                    options.CampStores = true;
                    break;
                case "--embers":
                    options.Explore = true;
                    options.Embers = true;
                    break;
                case "--route-teaching":
                    options.Explore = true;
                    options.RouteTeaching = true;
                    break;
                case "--river-journeys":
                    options.Explore = true;
                    options.RiverJourneys = true;
                    break;
                case "--first-fire":
                    options.Explore = true;
                    options.FirstFire = true;
                    break;
                case "--food-storage":
                    options.Explore = true;
                    options.FoodStorage = true;
                    break;
                case "--food-sharing":
                    options.Explore = true;
                    options.FoodSharing = true;
                    break;
                case "--shared-care":
                    options.Explore = true;
                    options.SharedCare = true;
                    break;
                case "--families":
                    options.Explore = true;
                    options.Families = true;
                    break;
                case "--timber":
                    options.Explore = true;
                    options.Timber = true;
                    break;
                case "--lifetimes":
                    options.Explore = true;
                    options.Lifetimes = true;
                    break;
                case "--teaching":
                    options.Explore = true;
                    options.Teaching = true;
                    break;
                case "--shared-camps":
                    options.Explore = true;
                    options.SharedCamps = true;
                    break;
                case "--riverbanks":
                    options.Explore = true;
                    options.Riverbanks = true;
                    break;
                case "--migration":
                    options.Explore = true;
                    options.Migration = true;
                    break;
                case "--planet":
                    options.Explore = true;
                    options.Planet = true;
                    break;
                case "--shelters":
                    options.Explore = true;
                    options.Shelters = true;
                    break;
                case "--seasons":
                    options.Explore = true;
                    options.Seasons = true;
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
                    throw new ArgumentException("Usage: Firmament.Host [--new NAME | --open NAME [--boot]] " +
                        "[--seed N] [--ticks N | --paused] [--first-week | --frontier | --seasons | --shelters | --planet | --migration | --riverbanks | --shared-camps | --teaching | --lifetimes | --timber | --families | --shared-care | --food-sharing | --food-storage | --first-fire | --river-journeys | --route-teaching | --embers | --camp-stores | --ages | --reserves | --councils | --camp-families | --inheritance | --expeditions | --settlements | --timber-regrowth | --pole-sharing | --food-and-water | --trust | --trade | --traditions] [--no-regrowth] [--port N]");
            }
        }
        bool opening = options.Name != null && !options.Create;
        if (options.Port is < 1 or > 65535) throw new ArgumentException("Port must be 1–65535.");
        if (options.Boot && (!opening || options.Paused))
            throw new ArgumentException("--boot requires --open without --paused.");
        if (options.FirstWeek && options.Explore) throw new ArgumentException("--first-week cannot use frontier rules.");
        if (opening && (options.Seed != null || options.Ticks != null || options.FirstWeek || options.Explore || !options.Regrowth))
            throw new ArgumentException("--open uses the saved seed, hour and rules.");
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
