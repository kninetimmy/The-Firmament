using System.Text.Json.Serialization;

namespace Firmament.Core;

public partial record Camp
{
    // The latest crew marks its provisioning hour on the chart as it boards.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SupplyRun { get; init; }
}

public sealed partial class World
{
    private static void ValidatePortWatch(Camp camp, RuleSet level, int hour)
    {
        if (camp.SupplyRun is int since && (!level.HasPortWatch || camp.Origin?.ReturnHeading == null ||
            since < camp.Founded || since >= hour || since > camp.LastUsed))
            throw new InvalidDataException($"Invalid supply voyage at {BoatPoint(camp.Site)} at hour {hour}.");
    }

    private void ArrangePortWatch(Person?[] partners)
    {
        List<int>? nearby = null;
        for (int i = 0; i < camps.Count; i++)
        {
            var port = camps[i];
            if (port.SupplyRun is not int since) continue;
            // Nothing ashore reports a shipwreck. Give up after a year.
            if (port.IsRuin(tick) || tick - since >= Frontier.HoursPerYear)
            {
                camps[i] = port with { SupplyRun = null };
                continue;
            }
            if (port.Shelter is not { Covered: true } bed || campWork.ContainsKey(i) ||
                tick - port.LastUsed < port.DecayHours - 24) continue;

            FindPeopleWithinStep(port.Site, nearby ??= []);
            Person? worker = null;
            foreach (int id in nearby)
            {
                var p = people[id];
                if (p.Base?.Site != p.At || !Adult(p, tick) || p.Goal.Since == tick || partners[id] != null ||
                    p.Provision != null || p.Ember != null || p.TimberFrom != null || p.Illness != null ||
                    p.Fatigue + 2 >= Tired || !HasSpareHour(p) || MealDue(p) ||
                    p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane) continue;
                if (p.At == port.Site)
                {
                    worker = p;
                    break;
                }
                if (worker == null && LocalWorkCamp(p) >= 0) worker = p;
            }
            if (worker == null) continue;

            // Like a one-step freight trip, a visit costs the hour and extra effort.
            bool local = worker.At == port.Site;
            string where = local ? "I stayed here" : $"I came over from {BoatPoint(worker.At)}";
            campWork.Add(i, bed);
            people[worker.Id] = SetGoal(worker with { Fatigue = worker.Fatigue + (local ? 1 : 2) }, Act.TendedLanding,
                $"{where} to clear the landing at {BoatPoint(port.Site)} and check the shelf. " +
                $"The chart says the crew packed at hour {since}. The last use was at hour {port.LastUsed}.",
                campSite: port.Site);
        }
    }
}
