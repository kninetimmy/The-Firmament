namespace Firmament.Core;

public sealed partial class World
{
    // Runs on a source copy after Advance; never supplies input or changes a choice.
    private sealed class SurvivalProbe(World world)
    {
        private readonly Dictionary<int, int> stranded = [];
        private readonly HashSet<string> firstSeen = [];
        private long moderate, high, capped, strandedHours, dependentHungry;
        private int strands, recovered, childStarved, turns, oldTurns, drinks, returnMeals, driedForSpoilage;
        public List<object> Trace { get; } = [];

        public void Hour()
        {
            foreach (var p in world.people)
            {
                if (!p.Dead)
                {
                    if (p.Hunger >= Hungry)
                    {
                        if (p.Hunger < 80) moderate++;
                        else if (p.Hunger < 100) high++;
                        else capped++;
                        if (Dependent(p, world.tick)) dependentHungry++;
                    }

                    if (p.Goal.Code == Act.OutOfLeads)
                    {
                        strandedHours++;
                        if (stranded.TryAdd(p.Id, world.tick)) strands++;
                        continue;
                    }
                }

                if (!stranded.Remove(p.Id, out int since) || p.Dead) continue;
                if (p.Hunger < 100)
                {
                    recovered++;
                    LogOnce("recoveredFromStranding", p, p.Goal.Code, p.Goal.Reason, p.Base?.Site, since);
                }
            }

            foreach (var e in world.events)
            {
                var p = world.people[e.PersonId];
                string? label = null;
                switch (e.Code)
                {
                    case Act.Starved:
                        bool child = Dependent(p, world.tick);
                        if (child) childStarved++;
                        label = child ? "dependentStarved" : "independentStarved";
                        break;
                    case Act.AbandonedRoad when e.Detail.Contains("I'll turn for water with", StringComparison.Ordinal):
                        turns++;
                        label = "waterTurn";
                        break;
                    case Act.AbandonedRoad when e.Detail.Contains("I'll retrace my steps to water.", StringComparison.Ordinal):
                        oldTurns++;
                        label = "abandonedRoadForWater";
                        break;
                    case Act.Drank when e.Detail.StartsWith("Back at drinking water", StringComparison.Ordinal):
                        drinks++;
                        label = "returnDrink";
                        break;
                    case Act.AteSupplies or Act.SavedShare when
                        p.Trek?.Caravan is { ReturningForWater: true } &&
                        e.Detail.StartsWith("Ate the fruit dried at hour", StringComparison.Ordinal):
                        returnMeals++;
                        label = "returnMeal";
                        break;
                    case Act.DriedRation when e.Detail.StartsWith("The oldest portion would spoil", StringComparison.Ordinal):
                        driedForSpoilage++;
                        label = "driedForSpoilage";
                        break;
                    case Act.Disbanded when e.Detail.Contains("to leave time to find a meal", StringComparison.Ordinal):
                        label = "foundingMealRelease";
                        break;
                    case Act.MadeWaystation when e.Detail == "Waiting while the party eats its rations.":
                        label = "waitedForFoundingMeal";
                        break;
                    case Act.FoundSeedling or Act.Sowed or Act.Harvested or Act.SowedField or Act.AteFieldCrop or
                        Act.PlantedOrchard or Act.OrchardFruited or Act.FoundedTown or Act.FoundedPort or
                        Act.LedParty or Act.AbandonedTrek or Act.ReceivedNeighborShare or
                        Act.BuiltGranary or Act.GranaryMeal or Act.FoundWater:
                        label = e.Code.ToString();
                        break;
                }
                if (label != null) LogOnce(label, p, e.Code, e.Detail, e.CampSite);

                if (world.seed == 19368018 && p.Id == 112 && e.Tick is >= 70 and <= 120 &&
                    e.Code is Act.AbandonedRoad or Act.Drank or Act.AteSupplies or Act.SavedShare or Act.OutOfLeads)
                    Log("Wren", p, e.Code, e.Detail, e.CampSite, null);
            }
        }

        private void LogOnce(string label, Person p, Act code, string detail, Cell? site, int? since = null)
        {
            if (firstSeen.Add(label)) Log(label, p, code, detail, site, since);
        }

        private void Log(string label, Person p, Act code, string detail, Cell? site, int? since)
        {
            Trace.Add(new { label, world.tick, p.Id, p.Name, code = code.ToString(), site, since, detail });
        }

        public object Census(Dictionary<Act, long> counts) => new
        {
            moderate, high, capped, strandedHours, strands, recovered, dependentHungry, childStarved,
            oldAge = counts.GetValueOrDefault(Act.Died),
            births = counts.GetValueOrDefault(Act.Born),
            turns, oldTurns, drinks, returnMeals,
            foodReturnGoals = counts.GetValueOrDefault(Act.ReturningForFood),
            orchardFirstFruit = counts.GetValueOrDefault(Act.OrchardFruited),
            granariesBuilt = counts.GetValueOrDefault(Act.BuiltGranary),
            driedForSpoilage,
            handDried = counts.GetValueOrDefault(Act.DriedRation),
            neighborShares = counts.GetValueOrDefault(Act.ReceivedNeighborShare),
            endedTreks = counts.GetValueOrDefault(Act.AbandonedTrek)
        };
    }
}
