namespace Firmament.Core;

// Positive values are the persisted frontier version numbers. Never renumber them.
public enum RuleSet
{
    FirstWeek = -1,
    Valley = 0,
    FirstExpedition = 1,
    Watching = 2,
    Camps = 3,
    Seasonal = 4,
    Shelters = 5,
    Planet = 6,
    Migration = 7,
    Riverbanks = 8,
    SharedCamps = 9,
    Teaching = 10,
    Lifetimes = 11,
    Timber = 12,
    Families = 13,
    SharedCare = 14,
    FoodSharing = 15,
    FoodStorage = 16,
    FirstFire = 17,
    RiverJourneys = 18,
    RouteTeaching = 19,
    Embers = 20,
    CampStores = 21,
    Ages = 22,
    Reserves = 23,
    Councils = 24,
    CampFamilies = 25,
    Inheritance = 26,
    Expeditions = 27,
    Settlements = 28,
    TimberRegrowth = 29,
    PoleSharing = 30,
    FoodAndWater = 31,
    Trust = 32,
    Trade = 33,
    Traditions = 34,
    TimberReturn = 35,
    Blackberries = 36,
    Farming = 37,
    Husbandry = 38,
    Weather = 39,
    HarvestFirst = 40,
    Tallies = 41,
    Waterways = 42,
    Aspirations = 43,
    MigrationPressure = 44,
    ExpeditionParties = 45,
    Boats = 46,
    FamilyDays = 47,
    Households = 48,
    Generations = 49,
    Homesteads = 50,
    Branches = 51,
    Curiosity = 52,
    Outposts = 53,
    Caravans = 54,
    TradeRoutes = 55,
    Seafaring = 56,
    Homelands = 57,
    OceanPassages = 58,
    CoastalFounders = 59,
    TradeStops = 60,
    CaregiverTrade = 61,
    Livelihoods = 62,
    NeighborMeals = 63,
    ReturnMarkets = 64,
    TravelRations = 65,
    DryingRacks = 66,
    RackStudy = 67,
    Pottery = 68,
    Workshops = 69,
    VacantPlots = 70,
    Copper = 71,
    DurableTools = 72,
    Textiles = 73,
    Construction = 74,
    Irrigation = 75,
    CropSelection = 76,
    Livestock = 77,
    Reclamation = 78,
    Fertility = 79,
    CropStorage = 80,
    GrowerFirst = 81,
    LocalIdentities = 82,
    Granaries = 83,
    BulkPreservation = 84,
    Freight = 85,
    Roadworks = 86,
    FoundingParties = 87,
    Towns = 88,
    ModularHomes = 89,
    Streets = 90,
    DaughterTowns = 91,
    HomeProvisions = 92,
    SettlementPressure = 93,
    SeaRoutes = 94,
    PortYards = 95,
    PortWatch = 96,
    TownWork = 97,
    FoodTallies = 98,
    TownCenters = 99,
    StreetAccess = 100,
    SettlementStreets = 101,
    HouseholdCrafts = 102,
    Kilns = 103,
    DurableHomes = 104,
    AgingHomes = 105,
    ReclamationExpeditions = 106,
    RememberedTimber = 107,
    WellLifecycle = 108,
    SowingDiscovery = 109,
    PortMemories = 110,
    CaravanReturns = 111,
    WaterSearch = 112,
    FoundingReserves = 113,
    ChildRelief = 114,
    GranaryAccess = 115,
    Cooling = 116,
    WaterProtection = 117,
    Nursing = 118,
    AxleCare = 119,
    BridgeBracing = 120,
    HullCaulking = 121,
    PassageLogs = 122,
    Waterwheels = 123,
    SteamTrials = 124,
    Wagonways = 125,
    Territories = 126,
    PassageEstimates = 127,
    CrossingMemory = 128,
    FreightDemand = 129,
    CommonGround = 130,
    LastServing = 131,
    ShoreCaulking = 132,
    LimitedPopulation = 133,
    DryLandCamps = 134
}

public static class RuleSets
{
    private static readonly Dictionary<string, RuleSet> Labels =
        Enum.GetValues<RuleSet>().ToDictionary(level => level.Label());

    public static RuleSet Parse(string label) =>
        label != null && Labels.TryGetValue(label, out var level) ? level :
            throw new InvalidDataException($"Unsupported valley rules: {label}.");

    extension(RuleSet level)
    {
        public string Label() => level switch
        {
            RuleSet.FirstWeek => "valley-2",
            RuleSet.Valley => "valley-3",
            _ when Enum.IsDefined(level) => $"frontier-{(int)level}",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown rules.")
        };

        public bool IsFrontier => level >= RuleSet.FirstExpedition;
        public bool CanWatch => level >= RuleSet.Watching;
        public bool HasCamps => level >= RuleSet.Camps;
        public bool HasSeasons => level >= RuleSet.Seasonal;
        public bool HasShelters => level >= RuleSet.Shelters;
        public bool Wraps => level >= RuleSet.Planet;
        public bool CanMigrate => level >= RuleSet.Migration;
        public bool HasRiverbanks => level >= RuleSet.Riverbanks;
        public bool HasSharedCamps => level >= RuleSet.SharedCamps;
        public bool CanTeach => level >= RuleSet.Teaching;
        public bool HasLifetimes => level >= RuleSet.Lifetimes;
        public bool HasTimberRules => level >= RuleSet.Timber;
        public bool HasFamilies => level >= RuleSet.Families;
        public bool HasSharedCare => level >= RuleSet.SharedCare;
        public bool HasFoodSharing => level >= RuleSet.FoodSharing;
        public bool HasFoodStorage => level >= RuleSet.FoodStorage;
        public bool HasFire => level >= RuleSet.FirstFire;
        public bool HasJourneys => level >= RuleSet.RiverJourneys;
        public bool HasRouteTeaching => level >= RuleSet.RouteTeaching;
        public bool HasEmbers => level >= RuleSet.Embers;
        public bool HasCampStores => level >= RuleSet.CampStores;
        public bool HasAges => level >= RuleSet.Ages;
        public bool HasReserves => level >= RuleSet.Reserves;
        public bool HasCouncils => level >= RuleSet.Councils;
        public bool HasCampFamilies => level >= RuleSet.CampFamilies;
        public bool HasInheritance => level >= RuleSet.Inheritance;
        public bool HasExpeditions => level >= RuleSet.Expeditions;
        public bool HasSettlements => level >= RuleSet.Settlements;
        public bool HasTimberRegrowth => level >= RuleSet.TimberRegrowth;
        public bool HasPoleSharing => level >= RuleSet.PoleSharing;
        public bool HasFoodAndWater => level >= RuleSet.FoodAndWater;
        public bool HasTrust => level >= RuleSet.Trust;
        public bool HasTrade => level >= RuleSet.Trade;
        public bool HasTraditions => level >= RuleSet.Traditions;
        public bool HasTimberReturn => level >= RuleSet.TimberReturn;
        public bool HasBlackberries => level >= RuleSet.Blackberries;
        public bool HasFarming => level >= RuleSet.Farming;
        public bool HasHusbandry => level >= RuleSet.Husbandry;
        public bool HasWeather => level >= RuleSet.Weather;
        public bool HasHarvestFirst => level >= RuleSet.HarvestFirst;
        public bool HasTallies => level >= RuleSet.Tallies;
        public bool HasWaterways => level >= RuleSet.Waterways;
        public bool HasAspirations => level >= RuleSet.Aspirations;
        public bool HasMigrationPressure => level >= RuleSet.MigrationPressure;
        public bool HasExpeditionParties => level >= RuleSet.ExpeditionParties;
        public bool HasBoats => level >= RuleSet.Boats;
        public bool HasFamilyDays => level >= RuleSet.FamilyDays;
        public bool HasHouseholds => level >= RuleSet.Households;
        public bool HasGenerations => level >= RuleSet.Generations;
        public bool HasHomesteads => level >= RuleSet.Homesteads;
        public bool HasBranches => level >= RuleSet.Branches;
        public bool HasCuriosity => level >= RuleSet.Curiosity;
        public bool HasOutposts => level >= RuleSet.Outposts;
        public bool HasCaravans => level >= RuleSet.Caravans;
        public bool HasTradeRoutes => level >= RuleSet.TradeRoutes;
        public bool HasSeafaring => level >= RuleSet.Seafaring;
        public bool HasHomelands => level >= RuleSet.Homelands;
        public bool HasOceanPassages => level >= RuleSet.OceanPassages;
        public bool HasCoastalFounders => level >= RuleSet.CoastalFounders;
        public bool HasTradeStops => level >= RuleSet.TradeStops;
        public bool HasCaregiverTrade => level >= RuleSet.CaregiverTrade;
        public bool HasLivelihoods => level >= RuleSet.Livelihoods;
        public bool HasNeighborMeals => level >= RuleSet.NeighborMeals;
        public bool HasReturnMarkets => level >= RuleSet.ReturnMarkets;
        public bool HasTravelRations => level >= RuleSet.TravelRations;
        public bool HasDryingRacks => level >= RuleSet.DryingRacks;
        public bool HasRackStudy => level >= RuleSet.RackStudy;
        public bool HasPottery => level >= RuleSet.Pottery;
        public bool HasWorkshops => level >= RuleSet.Workshops;
        public bool HasVacantPlots => level >= RuleSet.VacantPlots;
        public bool HasCopper => level >= RuleSet.Copper;
        public bool HasDurableTools => level >= RuleSet.DurableTools;
        public bool HasTextiles => level >= RuleSet.Textiles;
        public bool HasConstruction => level >= RuleSet.Construction;
        public bool HasIrrigation => level >= RuleSet.Irrigation;
        public bool HasCropSelection => level >= RuleSet.CropSelection;
        public bool HasLivestock => level >= RuleSet.Livestock;
        public bool HasReclamation => level >= RuleSet.Reclamation;
        public bool HasFertility => level >= RuleSet.Fertility;
        public bool HasCropStorage => level >= RuleSet.CropStorage;
        public bool HasGrowerFirst => level >= RuleSet.GrowerFirst;
        public bool HasLocalIdentities => level >= RuleSet.LocalIdentities;
        public bool HasGranaries => level >= RuleSet.Granaries;
        public bool HasBulkPreservation => level >= RuleSet.BulkPreservation;
        public bool HasFreight => level >= RuleSet.Freight;
        public bool HasRoadworks => level >= RuleSet.Roadworks;
        public bool HasFoundingParties => level >= RuleSet.FoundingParties;
        public bool HasTowns => level >= RuleSet.Towns;
        public bool HasModularHomes => level >= RuleSet.ModularHomes;
        public bool HasStreets => level >= RuleSet.Streets;
        public bool HasDaughterTowns => level >= RuleSet.DaughterTowns;
        public bool HasHomeProvisions => level >= RuleSet.HomeProvisions;
        public bool HasSettlementPressure => level >= RuleSet.SettlementPressure;
        public bool HasSeaRoutes => level >= RuleSet.SeaRoutes;
        public bool HasPortYards => level >= RuleSet.PortYards;
        public bool HasPortWatch => level >= RuleSet.PortWatch;
        public bool HasTownWork => level >= RuleSet.TownWork;
        public bool HasFoodTallies => level >= RuleSet.FoodTallies;
        public bool HasTownCenters => level >= RuleSet.TownCenters;
        public bool HasStreetAccess => level >= RuleSet.StreetAccess;
        public bool HasSettlementStreets => level >= RuleSet.SettlementStreets;
        public bool HasHouseholdCrafts => level >= RuleSet.HouseholdCrafts;
        public bool HasKilns => level >= RuleSet.Kilns;
        public bool HasDurableHomes => level >= RuleSet.DurableHomes;
        public bool HasAgingHomes => level >= RuleSet.AgingHomes;
        public bool HasReclamationExpeditions => level >= RuleSet.ReclamationExpeditions;
        public bool HasRememberedTimber => level >= RuleSet.RememberedTimber;
        public bool HasWellLifecycle => level >= RuleSet.WellLifecycle;
        public bool HasSowingDiscovery => level >= RuleSet.SowingDiscovery;
        public bool HasPortMemories => level >= RuleSet.PortMemories;
        public bool HasCaravanReturns => level >= RuleSet.CaravanReturns;
        public bool HasWaterSearch => level >= RuleSet.WaterSearch;
        public bool HasFoundingReserves => level >= RuleSet.FoundingReserves;
        public bool HasChildRelief => level >= RuleSet.ChildRelief;
        public bool HasGranaryAccess => level >= RuleSet.GranaryAccess;
        public bool HasCooling => level >= RuleSet.Cooling;
        public bool HasWaterProtection => level >= RuleSet.WaterProtection;
        public bool HasNursing => level >= RuleSet.Nursing;
        public bool HasAxleCare => level >= RuleSet.AxleCare;
        public bool HasBridgeBracing => level >= RuleSet.BridgeBracing;
        public bool HasHullCaulking => level >= RuleSet.HullCaulking;
        public bool HasPassageLogs => level >= RuleSet.PassageLogs;
        public bool HasWaterwheels => level >= RuleSet.Waterwheels;
        public bool HasSteamTrials => level >= RuleSet.SteamTrials;
        public bool HasWagonways => level >= RuleSet.Wagonways;
        public bool HasTerritories => level >= RuleSet.Territories;
        public bool HasPassageEstimates => level >= RuleSet.PassageEstimates;
        public bool HasCrossingMemory => level >= RuleSet.CrossingMemory;
        public bool HasFreightDemand => level >= RuleSet.FreightDemand;
        public bool HasCommonGround => level >= RuleSet.CommonGround;
        public bool HasLastServing => level >= RuleSet.LastServing;
        public bool HasShoreCaulking => level >= RuleSet.ShoreCaulking;
        public bool HasPopulationLimit => level >= RuleSet.LimitedPopulation;
        public bool HasDryLandCamps => level >= RuleSet.DryLandCamps;
    }
}
