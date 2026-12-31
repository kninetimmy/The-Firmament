using Firmament.Core;

namespace Firmament.Host;

internal sealed class Launch
{
    public int? Seed { get; private set; }
    public int? PopulationLimit { get; private set; }
    public int? Ticks { get; private set; }
    public int? WatchFrom { get; private set; }
    public int Port { get; private set; } = 5080;
    public bool Paused { get; private set; }
    public bool Regrowth { get; private set; } = true;
    public RuleSet Rules { get; private set; } = RuleSet.Valley;
    public string? Name { get; private set; }
    public string? UpgradeCopy { get; private set; }
    public bool Weekly { get; private set; }
    public bool Compressed { get; private set; }
    // The default for a new world. Naming either older format turns it off.
    public bool BackgroundCheckpoints => Create && !Weekly;
    public bool Create { get; private set; }
    public bool Boot { get; private set; }
    public bool RecoveryCache { get; private set; }
    public bool FullAudit { get; private set; }

    public static Launch Parse(string[] args)
    {
        var options = new Launch();
        RuleSet? selected = null;
        void Select(RuleSet level)
        {
            if (selected != null)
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
                case "--compressed-save" when !options.Weekly:
                    options.Compressed = true;
                    options.Weekly = true;
                    break;
                case "--weekly-checkpoints" when !options.Weekly:
                    options.Weekly = true;
                    break;
                case "--no-regrowth":
                    options.Regrowth = false;
                    break;
                case "--population-limit":
                    if (options.PopulationLimit != null || i + 1 >= args.Length || !int.TryParse(args[++i], out int limit))
                        throw new ArgumentException("Specify --population-limit once with a whole number.");
                    options.PopulationLimit = limit;
                    break;
                case "--rules" when i + 1 < args.Length:
                    Select(RuleSets.Parse(args[++i]));
                    break;
                case "--upgrade-copy" when i + 1 < args.Length && options.UpgradeCopy == null:
                    options.UpgradeCopy = args[++i];
                    break;
                case "--boot":
                    options.Boot = true;
                    break;
                case "--recovery-cache" when !options.RecoveryCache:
                    options.RecoveryCache = true;
                    break;
                case "--full-audit" when !options.FullAudit:
                    options.FullAudit = true;
                    break;
                case "--watch-from" when options.WatchFrom == null && i + 1 < args.Length &&
                    int.TryParse(args[i + 1], out int hour) && hour >= 0:
                    options.WatchFrom = hour;
                    options.Paused = true;
                    i++;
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
                        "--timber-return" => RuleSet.TimberReturn,
                        "--blackberries" => RuleSet.Blackberries,
                        "--farming" => RuleSet.Farming,
                        "--husbandry" => RuleSet.Husbandry,
                        "--weather" => RuleSet.Weather,
                        "--harvest-first" => RuleSet.HarvestFirst,
                        "--tallies" => RuleSet.Tallies,
                        "--waterways" => RuleSet.Waterways,
                        "--aspirations" => RuleSet.Aspirations,
                        "--migration-pressure" => RuleSet.MigrationPressure,
                        "--parties" => RuleSet.ExpeditionParties,
                        "--boats" => RuleSet.Boats,
                        "--family-days" => RuleSet.FamilyDays,
                        "--households" => RuleSet.Households,
                        "--generations" => RuleSet.Generations,
                        "--homesteads" => RuleSet.Homesteads,
                        "--branches" => RuleSet.Branches,
                        "--curiosity" => RuleSet.Curiosity,
                        "--outposts" => RuleSet.Outposts,
                        "--caravans" => RuleSet.Caravans,
                        "--trade-routes" => RuleSet.TradeRoutes,
                        "--seafaring" => RuleSet.Seafaring,
                        "--homelands" => RuleSet.Homelands,
                        "--ocean-passages" => RuleSet.OceanPassages,
                        "--coastal-founders" => RuleSet.CoastalFounders,
                        "--trade-stops" => RuleSet.TradeStops,
                        "--caregiver-trade" => RuleSet.CaregiverTrade,
                        "--livelihoods" => RuleSet.Livelihoods,
                        "--neighbor-meals" => RuleSet.NeighborMeals,
                        "--return-markets" => RuleSet.ReturnMarkets,
                        "--travel-rations" => RuleSet.TravelRations,
                        "--drying-racks" => RuleSet.DryingRacks,
                        "--rack-study" => RuleSet.RackStudy,
                        "--pottery" => RuleSet.Pottery,
                        "--workshops" => RuleSet.Workshops,
                        "--vacant-plots" => RuleSet.VacantPlots,
                        "--copper" => RuleSet.Copper,
                        "--durable-tools" => RuleSet.DurableTools,
                        "--textiles" => RuleSet.Textiles,
                        "--construction" => RuleSet.Construction,
                        "--irrigation" => RuleSet.Irrigation,
                        "--crop-selection" => RuleSet.CropSelection,
                        "--livestock" => RuleSet.Livestock,
                        "--reclamation" => RuleSet.Reclamation,
                        "--fertility" => RuleSet.Fertility,
                        "--crop-storage" => RuleSet.CropStorage,
                        "--grower-first" => RuleSet.GrowerFirst,
                        "--local-identities" => RuleSet.LocalIdentities,
                        "--granaries" => RuleSet.Granaries,
                        "--bulk-preservation" => RuleSet.BulkPreservation,
                        "--freight" => RuleSet.Freight,
                        "--roadworks" => RuleSet.Roadworks,
                        "--founding-parties" => RuleSet.FoundingParties,
                        "--towns" => RuleSet.Towns,
                        "--modular-homes" => RuleSet.ModularHomes,
                        "--streets" => RuleSet.Streets,
                        "--daughter-towns" => RuleSet.DaughterTowns,
                        "--home-provisions" => RuleSet.HomeProvisions,
                        "--settlement-pressure" => RuleSet.SettlementPressure,
                        "--sea-routes" => RuleSet.SeaRoutes,
                        "--port-yards" => RuleSet.PortYards,
                        "--port-watch" => RuleSet.PortWatch,
                        "--town-work" => RuleSet.TownWork,
                        "--food-tallies" => RuleSet.FoodTallies,
                        "--town-centers" => RuleSet.TownCenters,
                        "--street-access" => RuleSet.StreetAccess,
                        "--settlement-streets" => RuleSet.SettlementStreets,
                        "--household-crafts" => RuleSet.HouseholdCrafts,
                        "--kilns" => RuleSet.Kilns,
                        "--durable-homes" => RuleSet.DurableHomes,
                        "--aging-homes" => RuleSet.AgingHomes,
                        "--reclamation-expeditions" => RuleSet.ReclamationExpeditions,
                        "--remembered-timber" => RuleSet.RememberedTimber,
                        "--well-lifecycle" => RuleSet.WellLifecycle,
                        "--sowing-discovery" => RuleSet.SowingDiscovery,
                        "--port-memories" => RuleSet.PortMemories,
                        "--caravan-returns" => RuleSet.CaravanReturns,
                        "--water-search" => RuleSet.WaterSearch,
                        "--founding-reserves" => RuleSet.FoundingReserves,
                        "--child-relief" => RuleSet.ChildRelief,
                        "--granary-access" => RuleSet.GranaryAccess,
                        "--cooling" => RuleSet.Cooling,
                        "--water-protection" => RuleSet.WaterProtection,
                        "--nursing" => RuleSet.Nursing,
                        "--axle-care" => RuleSet.AxleCare,
                        "--bridge-bracing" => RuleSet.BridgeBracing,
                        "--hull-caulking" => RuleSet.HullCaulking,
                        "--passage-logs" => RuleSet.PassageLogs,
                        "--waterwheels" => RuleSet.Waterwheels,
                        "--steam-trials" => RuleSet.SteamTrials,
                        "--wagonways" => RuleSet.Wagonways,
                        "--territories" => RuleSet.Territories,
                        "--passage-estimates" => RuleSet.PassageEstimates,
                        "--crossing-memory" => RuleSet.CrossingMemory,
                        "--freight-demand" => RuleSet.FreightDemand,
                        "--common-ground" => RuleSet.CommonGround,
                        "--last-serving" => RuleSet.LastServing,
                        "--shore-caulking" => RuleSet.ShoreCaulking,
                        "--limited-population" => RuleSet.LimitedPopulation,
                        "--dry-land-camps" => RuleSet.DryLandCamps,
                        _ => throw new ArgumentException("Usage: Firmament.Host [--new NAME | --open NAME [--boot] [--recovery-cache | --full-audit] | --open NAME --upgrade-copy NEWNAME] " +
                            "[--weekly-checkpoints | --compressed-save] [--seed N] [--ticks N | --paused | --watch-from H] [--rules LABEL | rules alias] [--population-limit N] [--no-regrowth] [--port N]")
                    });
                    break;
            }
        }
        bool opening = options.Name != null && !options.Create;
        if (options.RecoveryCache && (!opening || options.UpgradeCopy != null))
            throw new ArgumentException("--recovery-cache requires --open without --upgrade-copy.");
        if (options.FullAudit && (!opening || options.UpgradeCopy != null || options.RecoveryCache))
            throw new ArgumentException("--full-audit requires --open without --upgrade-copy or --recovery-cache.");
        if (options.WatchFrom != null && (options.Name != null || options.Ticks != null))
            throw new ArgumentException("--watch-from requires a temporary world and cannot be combined with --ticks.");
        if (options.Port is < 1 or > 65535) throw new ArgumentException("Port must be 1–65535.");
        if (options.Weekly && !options.Create && options.UpgradeCopy == null)
            throw new ArgumentException("Choose a save format only with --new or --upgrade-copy and a fresh name.");
        if (options.UpgradeCopy is { } destination)
        {
            if (!opening || args.Length != (options.Weekly ? 5 : 4) || string.Equals(destination, options.Name, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Use --open NAME --upgrade-copy NEWNAME [--weekly-checkpoints | --compressed-save] with a different name.");
            WorldStore.ValidateName(destination);
        }
        if (options.Boot && (!opening || options.Paused))
            throw new ArgumentException("--boot requires --open without --paused.");
        if (opening && (options.Seed != null || options.Ticks != null || selected != null ||
            !options.Regrowth || options.PopulationLimit != null))
            throw new ArgumentException("--open uses the saved seed, hour and rules.");
        if (options.PopulationLimit != null)
        {
            selected ??= RuleSet.LimitedPopulation;
            if (!selected.Value.HasPopulationLimit)
                throw new ArgumentException("--population-limit requires frontier-133 or later.");
            World.ValidatePopulationLimit(options.Seed ?? World.DemoSeed, selected.Value, options.PopulationLimit);
        }
        if (selected.HasValue) options.Rules = selected.Value;
        return options;
    }

    public string SavePath() => WorldStore.NamedPath(Name, Create);

    public string UpgradePath() => WorldStore.NamedPath(UpgradeCopy, create: true);
}
