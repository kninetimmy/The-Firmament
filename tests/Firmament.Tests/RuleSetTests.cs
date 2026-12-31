using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class RuleSetTests
{
    [Theory]
    [InlineData(RuleSet.FirstWeek, "valley-2", "--first-week")]
    [InlineData(RuleSet.Valley, "valley-3")]
    [InlineData(RuleSet.FirstExpedition, "frontier-1")]
    [InlineData(RuleSet.Watching, "frontier-2")]
    [InlineData(RuleSet.Camps, "frontier-3", "--frontier")]
    [InlineData(RuleSet.Seasonal, "frontier-4", "--seasons")]
    [InlineData(RuleSet.Shelters, "frontier-5", "--shelters")]
    [InlineData(RuleSet.Planet, "frontier-6", "--planet")]
    [InlineData(RuleSet.Migration, "frontier-7", "--migration")]
    [InlineData(RuleSet.Riverbanks, "frontier-8", "--riverbanks")]
    [InlineData(RuleSet.SharedCamps, "frontier-9", "--shared-camps")]
    [InlineData(RuleSet.Teaching, "frontier-10", "--teaching")]
    [InlineData(RuleSet.Lifetimes, "frontier-11", "--lifetimes")]
    [InlineData(RuleSet.Timber, "frontier-12", "--timber")]
    [InlineData(RuleSet.Families, "frontier-13", "--families")]
    [InlineData(RuleSet.SharedCare, "frontier-14", "--shared-care")]
    [InlineData(RuleSet.FoodSharing, "frontier-15", "--food-sharing")]
    [InlineData(RuleSet.FoodStorage, "frontier-16", "--food-storage")]
    [InlineData(RuleSet.FirstFire, "frontier-17", "--first-fire")]
    [InlineData(RuleSet.RiverJourneys, "frontier-18", "--river-journeys")]
    [InlineData(RuleSet.RouteTeaching, "frontier-19", "--route-teaching")]
    [InlineData(RuleSet.Embers, "frontier-20", "--embers")]
    [InlineData(RuleSet.CampStores, "frontier-21", "--camp-stores")]
    [InlineData(RuleSet.Ages, "frontier-22", "--ages")]
    [InlineData(RuleSet.Reserves, "frontier-23", "--reserves")]
    [InlineData(RuleSet.Councils, "frontier-24", "--councils")]
    [InlineData(RuleSet.CampFamilies, "frontier-25", "--camp-families")]
    [InlineData(RuleSet.Inheritance, "frontier-26", "--inheritance")]
    [InlineData(RuleSet.Expeditions, "frontier-27", "--expeditions")]
    [InlineData(RuleSet.Settlements, "frontier-28", "--settlements")]
    [InlineData(RuleSet.TimberRegrowth, "frontier-29", "--timber-regrowth")]
    [InlineData(RuleSet.PoleSharing, "frontier-30", "--pole-sharing")]
    [InlineData(RuleSet.FoodAndWater, "frontier-31", "--food-and-water")]
    [InlineData(RuleSet.Trust, "frontier-32", "--trust")]
    [InlineData(RuleSet.Trade, "frontier-33", "--trade")]
    [InlineData(RuleSet.Traditions, "frontier-34", "--traditions")]
    [InlineData(RuleSet.TimberReturn, "frontier-35", "--timber-return")]
    [InlineData(RuleSet.Blackberries, "frontier-36", "--blackberries")]
    [InlineData(RuleSet.Farming, "frontier-37", "--farming")]
    [InlineData(RuleSet.Husbandry, "frontier-38", "--husbandry")]
    [InlineData(RuleSet.Weather, "frontier-39", "--weather")]
    [InlineData(RuleSet.HarvestFirst, "frontier-40", "--harvest-first")]
    [InlineData(RuleSet.Tallies, "frontier-41", "--tallies")]
    [InlineData(RuleSet.Waterways, "frontier-42", "--waterways")]
    [InlineData(RuleSet.Aspirations, "frontier-43", "--aspirations")]
    [InlineData(RuleSet.MigrationPressure, "frontier-44", "--migration-pressure")]
    [InlineData(RuleSet.ExpeditionParties, "frontier-45", "--parties")]
    [InlineData(RuleSet.Boats, "frontier-46", "--boats")]
    [InlineData(RuleSet.FamilyDays, "frontier-47", "--family-days")]
    [InlineData(RuleSet.Households, "frontier-48", "--households")]
    [InlineData(RuleSet.Generations, "frontier-49", "--generations")]
    [InlineData(RuleSet.Homesteads, "frontier-50", "--homesteads")]
    [InlineData(RuleSet.Branches, "frontier-51", "--branches")]
    [InlineData(RuleSet.Curiosity, "frontier-52", "--curiosity")]
    [InlineData(RuleSet.Outposts, "frontier-53", "--outposts")]
    [InlineData(RuleSet.Caravans, "frontier-54", "--caravans")]
    [InlineData(RuleSet.TradeRoutes, "frontier-55", "--trade-routes")]
    [InlineData(RuleSet.Seafaring, "frontier-56", "--seafaring")]
    [InlineData(RuleSet.Homelands, "frontier-57", "--homelands")]
    [InlineData(RuleSet.OceanPassages, "frontier-58", "--ocean-passages")]
    [InlineData(RuleSet.CoastalFounders, "frontier-59", "--coastal-founders")]
    [InlineData(RuleSet.TradeStops, "frontier-60", "--trade-stops")]
    [InlineData(RuleSet.CaregiverTrade, "frontier-61", "--caregiver-trade")]
    [InlineData(RuleSet.Livelihoods, "frontier-62", "--livelihoods")]
    [InlineData(RuleSet.NeighborMeals, "frontier-63", "--neighbor-meals")]
    [InlineData(RuleSet.ReturnMarkets, "frontier-64", "--return-markets")]
    [InlineData(RuleSet.TravelRations, "frontier-65", "--travel-rations")]
    [InlineData(RuleSet.DryingRacks, "frontier-66", "--drying-racks")]
    [InlineData(RuleSet.RackStudy, "frontier-67", "--rack-study")]
    [InlineData(RuleSet.Pottery, "frontier-68", "--pottery")]
    [InlineData(RuleSet.Workshops, "frontier-69", "--workshops")]
    [InlineData(RuleSet.VacantPlots, "frontier-70", "--vacant-plots")]
    [InlineData(RuleSet.Copper, "frontier-71", "--copper")]
    [InlineData(RuleSet.DurableTools, "frontier-72", "--durable-tools")]
    [InlineData(RuleSet.Textiles, "frontier-73", "--textiles")]
    [InlineData(RuleSet.Construction, "frontier-74", "--construction")]
    [InlineData(RuleSet.Irrigation, "frontier-75", "--irrigation")]
    [InlineData(RuleSet.CropSelection, "frontier-76", "--crop-selection")]
    [InlineData(RuleSet.Livestock, "frontier-77", "--livestock")]
    [InlineData(RuleSet.Reclamation, "frontier-78", "--reclamation")]
    [InlineData(RuleSet.Fertility, "frontier-79", "--fertility")]
    [InlineData(RuleSet.CropStorage, "frontier-80", "--crop-storage")]
    [InlineData(RuleSet.GrowerFirst, "frontier-81", "--grower-first")]
    [InlineData(RuleSet.LocalIdentities, "frontier-82", "--local-identities")]
    [InlineData(RuleSet.Granaries, "frontier-83", "--granaries")]
    [InlineData(RuleSet.BulkPreservation, "frontier-84", "--bulk-preservation")]
    [InlineData(RuleSet.Freight, "frontier-85", "--freight")]
    [InlineData(RuleSet.Roadworks, "frontier-86", "--roadworks")]
    [InlineData(RuleSet.FoundingParties, "frontier-87", "--founding-parties")]
    [InlineData(RuleSet.Towns, "frontier-88", "--towns")]
    [InlineData(RuleSet.ModularHomes, "frontier-89", "--modular-homes")]
    [InlineData(RuleSet.Streets, "frontier-90", "--streets")]
    [InlineData(RuleSet.DaughterTowns, "frontier-91", "--daughter-towns")]
    [InlineData(RuleSet.HomeProvisions, "frontier-92", "--home-provisions")]
    [InlineData(RuleSet.SettlementPressure, "frontier-93", "--settlement-pressure")]
    [InlineData(RuleSet.SeaRoutes, "frontier-94", "--sea-routes")]
    [InlineData(RuleSet.PortYards, "frontier-95", "--port-yards")]
    [InlineData(RuleSet.PortWatch, "frontier-96", "--port-watch")]
    [InlineData(RuleSet.TownWork, "frontier-97", "--town-work")]
    [InlineData(RuleSet.FoodTallies, "frontier-98", "--food-tallies")]
    [InlineData(RuleSet.TownCenters, "frontier-99", "--town-centers")]
    [InlineData(RuleSet.StreetAccess, "frontier-100", "--street-access")]
    [InlineData(RuleSet.SettlementStreets, "frontier-101", "--settlement-streets")]
    [InlineData(RuleSet.HouseholdCrafts, "frontier-102", "--household-crafts")]
    [InlineData(RuleSet.Kilns, "frontier-103", "--kilns")]
    [InlineData(RuleSet.DurableHomes, "frontier-104", "--durable-homes")]
    [InlineData(RuleSet.AgingHomes, "frontier-105", "--aging-homes")]
    [InlineData(RuleSet.ReclamationExpeditions, "frontier-106", "--reclamation-expeditions")]
    [InlineData(RuleSet.RememberedTimber, "frontier-107", "--remembered-timber")]
    [InlineData(RuleSet.WellLifecycle, "frontier-108", "--well-lifecycle")]
    [InlineData(RuleSet.SowingDiscovery, "frontier-109", "--sowing-discovery")]
    [InlineData(RuleSet.PortMemories, "frontier-110", "--port-memories")]
    [InlineData(RuleSet.CaravanReturns, "frontier-111", "--caravan-returns")]
    [InlineData(RuleSet.WaterSearch, "frontier-112", "--water-search")]
    [InlineData(RuleSet.FoundingReserves, "frontier-113", "--founding-reserves")]
    [InlineData(RuleSet.ChildRelief, "frontier-114", "--child-relief")]
    [InlineData(RuleSet.GranaryAccess, "frontier-115", "--granary-access")]
    [InlineData(RuleSet.Cooling, "frontier-116", "--cooling")]
    [InlineData(RuleSet.WaterProtection, "frontier-117", "--water-protection")]
    [InlineData(RuleSet.Nursing, "frontier-118", "--nursing")]
    [InlineData(RuleSet.AxleCare, "frontier-119", "--axle-care")]
    [InlineData(RuleSet.BridgeBracing, "frontier-120", "--bridge-bracing")]
    [InlineData(RuleSet.HullCaulking, "frontier-121", "--hull-caulking")]
    [InlineData(RuleSet.PassageLogs, "frontier-122", "--passage-logs")]
    [InlineData(RuleSet.Waterwheels, "frontier-123", "--waterwheels")]
    [InlineData(RuleSet.SteamTrials, "frontier-124", "--steam-trials")]
    [InlineData(RuleSet.Wagonways, "frontier-125", "--wagonways")]
    [InlineData(RuleSet.Territories, "frontier-126", "--territories")]
    [InlineData(RuleSet.PassageEstimates, "frontier-127", "--passage-estimates")]
    [InlineData(RuleSet.CrossingMemory, "frontier-128", "--crossing-memory")]
    [InlineData(RuleSet.FreightDemand, "frontier-129", "--freight-demand")]
    [InlineData(RuleSet.CommonGround, "frontier-130", "--common-ground")]
    [InlineData(RuleSet.LastServing, "frontier-131", "--last-serving")]
    [InlineData(RuleSet.ShoreCaulking, "frontier-132", "--shore-caulking")]
    [InlineData(RuleSet.LimitedPopulation, "frontier-133", "--limited-population")]
    [InlineData(RuleSet.DryLandCamps, "frontier-134", "--dry-land-camps")]
    public void CanonicalLabelsAndAliasesSelectCumulativeFeatures(RuleSet level, string label, string? alias = null)
    {
        Assert.Equal(level, Launch.Parse(["--rules", label]).Rules);
        if (alias != null) Assert.Equal(level, Launch.Parse([alias]).Rules);
        var state = new World(rules: level).Observe();
        Assert.Equal(label, state.Rules);
        Assert.Equal(level, state.Level);
        Assert.Equal(level.Wraps, state.Wraps);
        Assert.Equal(level.HasCouncils, state.HasCouncils);
        Assert.Equal(level.HasEmbers, state.HasEmbers);
        Assert.Equal(level.HasSeasons, state.Season != null);
        Assert.Equal(level.HasTimberRegrowth, state.TimberRegrowHours != null);

        int version = label.StartsWith("frontier-") ? int.Parse(label[9..]) : 0;
        Assert.Equal(version >= 1, level.IsFrontier);
        Assert.Equal(version >= 2, level.CanWatch);
        Assert.Equal(version >= 3, level.HasCamps);
        Assert.Equal(version >= 4, level.HasSeasons);
        Assert.Equal(version >= 5, level.HasShelters);
        Assert.Equal(version >= 6, level.Wraps);
        Assert.Equal(version >= 7, level.CanMigrate);
        Assert.Equal(version >= 8, level.HasRiverbanks);
        Assert.Equal(version >= 9, level.HasSharedCamps);
        Assert.Equal(version >= 10, level.CanTeach);
        Assert.Equal(version >= 11, level.HasLifetimes);
        Assert.Equal(version >= 12, level.HasTimberRules);
        Assert.Equal(version >= 13, level.HasFamilies);
        Assert.Equal(version >= 14, level.HasSharedCare);
        Assert.Equal(version >= 15, level.HasFoodSharing);
        Assert.Equal(version >= 16, level.HasFoodStorage);
        Assert.Equal(version >= 17, level.HasFire);
        Assert.Equal(version >= 18, level.HasJourneys);
        Assert.Equal(version >= 19, level.HasRouteTeaching);
        Assert.Equal(version >= 20, level.HasEmbers);
        Assert.Equal(version >= 21, level.HasCampStores);
        Assert.Equal(version >= 22, level.HasAges);
        Assert.Equal(version >= 23, level.HasReserves);
        Assert.Equal(version >= 24, level.HasCouncils);
        Assert.Equal(version >= 25, level.HasCampFamilies);
        Assert.Equal(version >= 26, level.HasInheritance);
        Assert.Equal(version >= 27, level.HasExpeditions);
        Assert.Equal(version >= 28, level.HasSettlements);
        Assert.Equal(version >= 29, level.HasTimberRegrowth);
        Assert.Equal(version >= 30, level.HasPoleSharing);
        Assert.Equal(version >= 31, level.HasFoodAndWater);
        Assert.Equal(version >= 32, level.HasTrust);
        Assert.Equal(version >= 33, level.HasTrade);
        Assert.Equal(version >= 34, level.HasTraditions);
        Assert.Equal(version >= 35, level.HasTimberReturn);
        Assert.Equal(version >= 36, level.HasBlackberries);
        Assert.Equal(version >= 37, level.HasFarming);
        Assert.Equal(version >= 38, level.HasHusbandry);
        Assert.Equal(version >= 39, level.HasWeather);
        Assert.Equal(version >= 40, level.HasHarvestFirst);
        Assert.Equal(version >= 41, level.HasTallies);
        Assert.Equal(version >= 42, level.HasWaterways);
        Assert.Equal(version >= 43, level.HasAspirations);
        Assert.Equal(version >= 44, level.HasMigrationPressure);
        Assert.Equal(version >= 45, level.HasExpeditionParties);
        Assert.Equal(version >= 46, level.HasBoats);
        Assert.Equal(version >= 47, level.HasFamilyDays);
        Assert.Equal(version >= 48, level.HasHouseholds);
        Assert.Equal(version >= 49, level.HasGenerations);
        Assert.Equal(version >= 50, level.HasHomesteads);
        Assert.Equal(version >= 51, level.HasBranches);
        Assert.Equal(version >= 52, level.HasCuriosity);
        Assert.Equal(version >= 53, level.HasOutposts);
        Assert.Equal(version >= 54, level.HasCaravans);
        Assert.Equal(version >= 55, level.HasTradeRoutes);
        Assert.Equal(version >= 56, level.HasSeafaring);
        Assert.Equal(version >= 57, level.HasHomelands);
        Assert.Equal(version >= 58, level.HasOceanPassages);
        Assert.Equal(version >= 59, level.HasCoastalFounders);
        Assert.Equal(version >= 60, level.HasTradeStops);
        Assert.Equal(version >= 61, level.HasCaregiverTrade);
        Assert.Equal(version >= 62, level.HasLivelihoods);
        Assert.Equal(version >= 63, level.HasNeighborMeals);
        Assert.Equal(version >= 64, level.HasReturnMarkets);
        Assert.Equal(version >= 65, level.HasTravelRations);
        Assert.Equal(version >= 66, level.HasDryingRacks);
        Assert.Equal(version >= 67, level.HasRackStudy);
        Assert.Equal(version >= 68, level.HasPottery);
        Assert.Equal(version >= 69, level.HasWorkshops);
        Assert.Equal(version >= 70, level.HasVacantPlots);
        Assert.Equal(version >= 71, level.HasCopper);
        Assert.Equal(version >= 72, level.HasDurableTools);
        Assert.Equal(version >= 73, level.HasTextiles);
        Assert.Equal(version >= 74, level.HasConstruction);
        Assert.Equal(version >= 75, level.HasIrrigation);
        Assert.Equal(version >= 76, level.HasCropSelection);
        Assert.Equal(version >= 77, level.HasLivestock);
        Assert.Equal(version >= 78, level.HasReclamation);
        Assert.Equal(version >= 79, level.HasFertility);
        Assert.Equal(version >= 80, level.HasCropStorage);
        Assert.Equal(version >= 81, level.HasGrowerFirst);
        Assert.Equal(version >= 82, level.HasLocalIdentities);
        Assert.Equal(version >= 83, level.HasGranaries);
        Assert.Equal(version >= 84, level.HasBulkPreservation);
        Assert.Equal(version >= 85, level.HasFreight);
        Assert.Equal(version >= 86, level.HasRoadworks);
        Assert.Equal(version >= 87, level.HasFoundingParties);
        Assert.Equal(version >= 88, level.HasTowns);
        Assert.Equal(version >= 89, level.HasModularHomes);
        Assert.Equal(version >= 90, level.HasStreets);
        Assert.Equal(version >= 91, level.HasDaughterTowns);
        Assert.Equal(version >= 92, level.HasHomeProvisions);
        Assert.Equal(version >= 93, level.HasSettlementPressure);
        Assert.Equal(version >= 94, level.HasSeaRoutes);
        Assert.Equal(version >= 95, level.HasPortYards);
        Assert.Equal(version >= 96, level.HasPortWatch);
        Assert.Equal(version >= 97, level.HasTownWork);
        Assert.Equal(version >= 98, level.HasFoodTallies);
        Assert.Equal(version >= 99, level.HasTownCenters);
        Assert.Equal(version >= 100, level.HasStreetAccess);
        Assert.Equal(version >= 101, level.HasSettlementStreets);
        Assert.Equal(version >= 102, level.HasHouseholdCrafts);
        Assert.Equal(version >= 103, level.HasKilns);
        Assert.Equal(version >= 104, level.HasDurableHomes);
        Assert.Equal(version >= 105, level.HasAgingHomes);
        Assert.Equal(version >= 106, level.HasReclamationExpeditions);
        Assert.Equal(version >= 107, level.HasRememberedTimber);
        Assert.Equal(version >= 108, level.HasWellLifecycle);
        Assert.Equal(version >= 109, level.HasSowingDiscovery);
        Assert.Equal(version >= 110, level.HasPortMemories);
        Assert.Equal(version >= 111, level.HasCaravanReturns);
        Assert.Equal(version >= 112, level.HasWaterSearch);
        Assert.Equal(version >= 113, level.HasFoundingReserves);
        Assert.Equal(version >= 114, level.HasChildRelief);
        Assert.Equal(version >= 115, level.HasGranaryAccess);
        Assert.Equal(version >= 116, level.HasCooling);
        Assert.Equal(version >= 117, level.HasWaterProtection);
        Assert.Equal(version >= 118, level.HasNursing);
        Assert.Equal(version >= 119, level.HasAxleCare);
        Assert.Equal(version >= 120, level.HasBridgeBracing);
        Assert.Equal(version >= 121, level.HasHullCaulking);
        Assert.Equal(version >= 122, level.HasPassageLogs);
        Assert.Equal(version >= 123, level.HasWaterwheels);
        Assert.Equal(version >= 124, level.HasSteamTrials);
        Assert.Equal(version >= 125, level.HasWagonways);
        Assert.Equal(version >= 126, level.HasTerritories);
        Assert.Equal(version >= 127, level.HasPassageEstimates);
        Assert.Equal(version >= 128, level.HasCrossingMemory);
        Assert.Equal(version >= 129, level.HasFreightDemand);
        Assert.Equal(version >= 130, level.HasCommonGround);
        Assert.Equal(version >= 131, level.HasLastServing);
        Assert.Equal(version >= 132, level.HasShoreCaulking);
        Assert.Equal(version >= 133, level.HasPopulationLimit);
        Assert.Equal(version >= 134, level.HasDryLandCamps);
        Assert.Equal(version >= 133 ? 15_000 : (int?)null, state.PopulationLimit);
        Assert.Equal(version >= 101, state.Footpaths != null);
    }

    [Theory]
    [InlineData(Act.NamedTerritory, 503)]
    [InlineData(Act.BackedBoundary, 504)]
    [InlineData(Act.ExtendedBoundary, 505)]
    [InlineData(Act.WithdrewBoundary, 506)]
    [InlineData(Act.JoinedTerritory, 507)]
    [InlineData(Act.LeftTerritory, 508)]
    [InlineData(Act.LapsedTerritory, 509)]
    public void TerritoryActionsBelongToSettlementAndCouncilJournalsButNotLegacyHistory(Act code, int id)
    {
        Assert.Equal(id, (int)code);
        var world = new World();
        world.Advance();
        var saved = world.Observe();
        var incident = new Incident(saved.Tick, 0, code, code.Label());
        Assert.True(World.IsSettlementEvent(incident));
        Assert.True(World.IsCouncilEvent(code));
        saved.People[0] = saved.People[0] with { Goal = new(code, incident.Detail, incident.Tick) };
        Assert.Throws<InvalidDataException>(() => World.Restore(saved with { Events = [.. saved.Events, incident] }));
    }

    [Fact]
    public void AgingAndRebuildingKeepTheirJournalIds()
    {
        Act[] codes =
        [
            Act.RoofDecayed, Act.WallsDecayed, Act.SoughtRebuildTimber, Act.ReturnedToRuin, Act.AbandonedRebuild
        ];
        Assert.Equal(Enumerable.Range(466, 5), codes.Select(code => (int)code));
        foreach (var code in codes)
            Assert.True(World.IsSettlementEvent(new Incident(1, 0, code, code.Label())));
    }

    [Fact]
    public void RackActionsKeepTheirSaveIds()
    {
        Assert.Equal(265, (int)Act.SplitRackPole);
        Assert.Equal(266, (int)Act.BuiltRack);
        Assert.Equal(267, (int)Act.LearnedRack);
        Assert.Equal(268, (int)Act.LostRack);
        Assert.Equal(269, (int)Act.StudiedRack);
    }

    [Fact]
    public void PotteryActionsKeepTheirSaveIds()
    {
        Assert.Equal(270, (int)Act.ShapedPot);
        Assert.Equal(271, (int)Act.FiredPot);
        Assert.Equal(272, (int)Act.SealedPot);
        Assert.Equal(273, (int)Act.BrokePot);
        Assert.Equal(274, (int)Act.OpenedWorkshop);
        Assert.Equal(275, (int)Act.DugClay);
        Assert.Equal(276, (int)Act.LostWorkshop);
    }

    [Fact]
    public void CopperActionsFollowThePublishedWorkshopIds()
    {
        Act[] codes =
        [
            Act.ExaminedRock, Act.SeekingRock, Act.DugRock, Act.SpentOutcrop, Act.HaulingRock,
            Act.DeliveredRock, Act.LostRock, Act.SmeltedCopper, Act.FailedSmelt, Act.TaughtSmelting, Act.LearnedSmelting
        ];
        Assert.Equal(Enumerable.Range(277, 11), codes.Select(code => (int)code));
        var old = new World().Observe();
        foreach (var code in codes)
        {
            var incident = new Incident(0, 0, code, "Tried a green stone.");
            Assert.True(World.IsSettlementEvent(incident));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, incident] }));
        }
    }

    [Fact]
    public void IncidentsWithoutPotteryOmitThePotField()
    {
        var incident = new World().Observe().Events[0];
        Assert.False(JsonSerializer.SerializeToElement(incident).TryGetProperty(nameof(Incident.Pot), out _));
    }

    [Theory]
    [InlineData(Act.ShapedPot)]
    [InlineData(Act.FiredPot)]
    [InlineData(Act.SealedPot)]
    [InlineData(Act.BrokePot)]
    [InlineData(Act.OpenedWorkshop)]
    [InlineData(Act.DugClay)]
    [InlineData(Act.LostWorkshop)]
    public void LegacyHistoryCannotRecordPotteryActions(Act code)
    {
        var world = new World();
        world.Advance();
        var saved = world.Observe();
        var incident = new Incident(saved.Tick, 0, code, "Worked on a clay pot.");
        saved.People[0] = saved.People[0] with { Goal = new(code, incident.Detail, incident.Tick) };

        Assert.Throws<InvalidDataException>(() => World.Restore(saved with { Events = [.. saved.Events, incident] }));
    }

    [Fact]
    public void WatchingFromAnHourIsPausedAndCannotWriteOrRewindASave()
    {
        var preview = Launch.Parse(["--ocean-passages", "--seed", "1430", "--watch-from", "15981"]);
        Assert.Equal(15981, preview.WatchFrom);
        Assert.True(preview.Paused);
        Assert.Null(preview.Ticks);
        Assert.Null(preview.Name);
        foreach (string option in new[] { "--new", "--open", "--ticks", "--watch-from" })
            Assert.Throws<ArgumentException>(() => Launch.Parse(["--watch-from", "1", option, "2"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--watch-from", "-1"]));
    }

    [Fact]
    public void SelectorsCannotOverrideEachOtherOrSavedRules()
    {
        Assert.Equal(RuleSet.Valley, Launch.Parse([]).Rules);
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--frontier", "--seasons"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--trade", "--rules", "frontier-33"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--rules", "valley-3", "--first-week"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--rules", "frontier-1", "--rules", "frontier-2"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "vale", "--rules", "valley-3"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--traditions", "--open", "vale"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--rules"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new World(rules: (RuleSet)999));
    }

    [Theory]
    [InlineData("frontier-0")]
    [InlineData("frontier-135")]
    [InlineData("frontier-03")]
    [InlineData("Frontier-3")]
    [InlineData("valley-4")]
    public void UnknownLabelsCannotStartOrRestoreAWorld(string label)
    {
        Assert.Throws<InvalidDataException>(() => Launch.Parse(["--rules", label]));
        Assert.Throws<InvalidDataException>(() => World.Restore(new World().Observe() with { Rules = label }));
    }

    [Fact]
    public void TimberReturnPreservesKitsLesson()
    {
        var options = Launch.Parse(["--rules", RuleSet.TimberReturn.Label(), "--seed", "1422"]);
        var world = new World(options.Seed!.Value, options.Regrowth, options.Rules);
        for (int i = 0; i < 3204; i++) world.Advance();
        Assert.Equal(3204, world.Observe().People.Single(p => p.Name == "Kit").Custom?.LearnedAt);
    }

    [Fact]
    public void BlackberriesPreserveMinasLesson()
    {
        var options = Launch.Parse(["--rules", RuleSet.Blackberries.Label(), "--seed", "1430"]);
        var world = new World(options.Seed!.Value, options.Regrowth, options.Rules);
        for (int i = 0; i < 4851; i++) world.Advance();
        var people = world.Observe().People;
        var custom = Assert.IsType<CampCustom>(people.Single(p => p.Name == "Mina").Custom);
        Assert.Equal(4851, custom.LearnedAt);
        Assert.Equal(4850, custom.VoteAt);
        Assert.Equal("Mara", people[custom.TeacherId].Name);
        Assert.False(custom.ShareLast);
    }

    [Theory]
    [InlineData(RuleSet.Weather, 3151, 2435, true)]
    [InlineData(RuleSet.HarvestFirst, 3149, 2449, false)]
    [InlineData(RuleSet.Tallies, 3149, 2449, false)]
    [InlineData(RuleSet.ExpeditionParties, 3148, 150, true, "1430", "Iris", "Mara")]
    [InlineData(RuleSet.Boats, 5209, 2305, false, "1421", "Mina", "Hale")]
    [InlineData(RuleSet.FamilyDays, 6853, 6852, true, "1430", "Mina", "Bela")]
    [InlineData(RuleSet.Households, 4344, 1607, true, "1421", "Mina", "Quin")]
    [InlineData(RuleSet.Generations, 2952, 151, false, "1430", "Sol", "Zev")]
    [InlineData(RuleSet.Homesteads, 2952, 151, false, "1430", "Sol", "Zev")]
    [InlineData(RuleSet.Branches, 2952, 151, false, "1430", "Sol", "Zev")]
    [InlineData(RuleSet.Curiosity, 3219, 2905, false, "1422", "Tess", "Mara")]
    [InlineData(RuleSet.Seafaring, 3219, 2877, false, "1422", "Tess", "Mara")]
    [InlineData(RuleSet.OceanPassages, 3219, 2877, false, "1422", "Tess", "Mara")]
    [InlineData(RuleSet.CoastalFounders, 2819, 88, true, "1667", "Fen", "Cai Pike")]
    [InlineData(RuleSet.TradeStops, 2819, 88, true, "1667", "Fen", "Cai Pike")]
    [InlineData(RuleSet.CaregiverTrade, 2819, 88, true, "1667", "Fen", "Cai Pike")]
    [InlineData(RuleSet.Livelihoods, 2885, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.ReturnMarkets, 2885, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.TravelRations, 5223, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.DryingRacks, 2808, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.RackStudy, 2810, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Pottery, 3856, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Workshops, 3874, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.VacantPlots, 3874, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Copper, 3089, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.DurableTools, 3089, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Textiles, 3089, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Construction, 3089, 88, true, "1667", "Kit", "Jori Pike")]
    [InlineData(RuleSet.Irrigation, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.CropSelection, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.Livestock, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.Reclamation, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.Fertility, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.CropStorage, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.GrowerFirst, 47, 46, true, "2326", "Dara Briar", "Zev Pike")]
    [InlineData(RuleSet.LocalIdentities, 136, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.Granaries, 136, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.BulkPreservation, 136, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.Freight, 133, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.Roadworks, 141, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.FoundingParties, 141, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.Towns, 141, 94, true, "2326", "Cora Pike", "Nell Reed")]
    [InlineData(RuleSet.ModularHomes, 109, 108, true, "2339", "Hale Ash", "Tavi Ash")]
    [InlineData(RuleSet.Streets, 110, 109, true, "2339", "Hale Ash", "Tavi Ash")]
    [InlineData(RuleSet.DaughterTowns, 110, 109, true, "2339", "Hale Ash", "Tavi Ash")]
    [InlineData(RuleSet.HomeProvisions, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.SettlementPressure, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.SeaRoutes, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.PortYards, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.PortWatch, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.TownWork, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.FoodTallies, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.TownCenters, 110, 95, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.StreetAccess, 107, 87, true, "2339", "Hale Ash", "Nell Ash")]
    [InlineData(RuleSet.SettlementStreets, 35, 29, true, "65795824", "Bela Cove", "Cora Pike")]
    [InlineData(RuleSet.HouseholdCrafts, 35, 29, true, "65795824", "Bela Cove", "Cora Pike")]
    [InlineData(RuleSet.Kilns, 35, 29, true, "65795824", "Bela Cove", "Cora Pike")]
    [InlineData(RuleSet.Kilns, 136, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.DurableHomes, 136, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.AgingHomes, 136, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.ReclamationExpeditions, 136, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.RememberedTimber, 136, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.WellLifecycle, 70, 61, true, "65795824", "Finn Briar", "Ivo Briar")]
    // Under discovery rules Finn learns the same vote later. Wren teaches Una at H210.
    [InlineData(RuleSet.SowingDiscovery, 135, 61, true, "65795824", "Finn Briar", "Ivo Briar")]
    [InlineData(RuleSet.SowingDiscovery, 210, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.GranaryAccess, 210, 118, true, "65795824", "Una Pike", "Wren Pike")]
    // Una cools fruit at H210, demonstrates it to Wren at H211, then learns the same custom.
    [InlineData(RuleSet.Cooling, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.Territories, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.PassageEstimates, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.CrossingMemory, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.FreightDemand, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.CommonGround, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.LastServing, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.ShoreCaulking, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(RuleSet.LimitedPopulation, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    [InlineData(null, 212, 118, true, "65795824", "Una Pike", "Wren Pike")]
    public void NewestRulesInheritCustomLessons(RuleSet? rules, int hour, int vote, bool share,
        string seed = "1430", string pupil = "Kit", string teacher = "Mara")
    {
        var level = rules ?? Enum.GetValues<RuleSet>().Max();
        var options = Launch.Parse(["--rules", level.Label(), "--seed", seed]);
        var world = new World(options.Seed!.Value, options.Regrowth, options.Rules);
        for (int i = 0; i < hour; i++) world.Advance();
        var people = world.Observe().People;
        var custom = Assert.IsType<CampCustom>(people.Single(p => p.Name == pupil).Custom);
        Assert.Equal(hour, custom.LearnedAt);
        Assert.Equal(vote, custom.VoteAt);
        Assert.Equal(teacher, people[custom.TeacherId].Name);
        Assert.Equal(share, custom.ShareLast);
    }

    [Fact]
    public void ObserverCapabilitiesAreNotSaved()
    {
        var state = new World(rules: RuleSet.Traditions).Observe();
        var save = JsonSerializer.SerializeToElement(state, new JsonSerializerOptions { IgnoreReadOnlyProperties = true });
        var view = JsonSerializer.SerializeToElement(state);
        foreach (var name in new[] { "Wraps", "HasCouncils", "HasEmbers" })
        {
            Assert.True(view.GetProperty(name).GetBoolean());
            Assert.False(save.TryGetProperty(name, out _));
        }
    }
}
