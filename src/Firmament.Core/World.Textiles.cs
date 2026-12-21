using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record ReedCloak(Cell Bank, int CutAt, int? WovenAt = null, int HoursLeft = 0,
    int? LastWornAt = null, int? TimberAt = null);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReedCloak? Cloak { get; init; }
}

public sealed partial class World
{
    private const int InsulatedHours = 24;

    private static bool IsTextileEvent(Act action) => action is >= Act.CutReeds and <= Act.WoreOutCloak;

    // A builder preparing for a winter stock run can spend two separate hours
    // at the shared bed. The reeds are the same stand a boat builder could take.
    private Decision? CloakDecision(Person p, int index, Camp camp)
    {
        if (CurrentSeason != Season.Winter || p.Cloak is { HoursLeft: > 0 } ||
            camp.Woodpile != null || RoofDue(camp.Shelter!) ||
            !Adult(p, tick) || !HasSpareHour(p) || p.Provision != null || ChildOf(p.Id, tick) != null)
            return null;

        if (p.Cloak is { WovenAt: null } fiber)
            return () =>
            {
                campWork.Add(index, camp.Shelter!);
                var cloak = fiber with { WovenAt = tick, HoursLeft = InsulatedHours };
                return (SetGoal(p with { Cloak = cloak }, Act.WoveCloak,
                    $"Spent an hour weaving the fiber I cut at {BoatPoint(fiber.Bank)} at hour {fiber.CutAt}. " +
                    "Padded the cloak with dry reed heads and put it on for the timber trail.", campSite: camp.Site), null);
            };

        // Only the cooler freshwater banks grow reeds with enough down for padding.
        if (Math.Abs(p.At.Y) < Frontier.Radius / 4 || !BoatMaterialAt(p.At) || FreshAtLaunch(p.At) == null ||
            !BoatStockReady(BoatMaterials, p.At, ShoreRecoveryHours)) return null;
        return () =>
        {
            campWork.Add(index, camp.Shelter!);
            BoatMaterials[p.At] = tick;
            string detail = $"Spent an hour cutting and stripping downy bank reeds at {BoatPoint(p.At)}. " +
                "Enough fiber for a winter cloak. No reeds left here for a hull.";
            events.Add(new Incident(tick, p.Id, Act.CutReeds, detail) { CampSite = camp.Site, RiverStep = p.At });
            return (p with { Cloak = new(p.At, tick), Goal = new(Act.CutReeds, detail, tick) }, null);
        };
    }

    private Person WearCloak(Person p, ref List<Incident>? observations)
    {
        var cloak = p.Cloak!;
        if (cloak.LastWornAt == null)
            (observations ??= []).Add(new(tick, p.Id, Act.WoreCloak,
                $"Snow at {BoatPoint(p.At)}. The cloak I wove at hour {cloak.WovenAt} keeps the cold out.")
            { CampSite = cloak.Bank });
        cloak = cloak with { HoursLeft = cloak.HoursLeft - 1, LastWornAt = tick };
        if (cloak.HoursLeft == 0)
            (observations ??= []).Add(new(tick, p.Id, Act.WoreOutCloak,
                $"After {InsulatedHours} hours in the snow the padding has worn through. " +
                "This was the last hour it kept me warm.")
            { CampSite = cloak.Bank });
        return p with { Cloak = cloak, LocalWeather = WeatherKind.Snow };
    }

    private Person WinterTimber(Person before, Person after)
    {
        if (before.Cloak is not { } cloak || cloak.LastWornAt != tick || before.Fatigue != Tired - 1 ||
            after.Goal.Code is not (Act.SeekWood or Act.RetraceTimberTrail or Act.Discover or Act.Fell)) return after;
        Record(after, Act.WinterTimber,
            $"With the cloak from hour {cloak.WovenAt}, I started work at {before.Fatigue} fatigue instead of {Tired}. " +
            $"I could keep working at {BoatPoint(before.At)} instead of stopping for rest. {after.Goal.Reason}",
            null, cloak.Bank);
        return after with { Cloak = cloak with { TimberAt = tick } };
    }
}
