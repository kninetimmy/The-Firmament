using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record SoilWork(int PersonId, int Tick);
public sealed record SoilRecovery(Act Code, SoilWork Work, SoilWork? Source = null);
public sealed record Soil(int Fertility, SoilWork LastCrop, int? BareSince = null,
    SoilWork? Clover = null, SoilRecovery? Recovery = null);

public partial record Camp
{
    // Soil stays at this address even if the household moves or the roof falls.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Soil? Soil { get; init; }
}

public sealed partial class World
{
    private const int RichSoil = 3;
    private const int FallowHours = 3 * 24;

    private static bool IsSoilEvent(Act code) => code is >= Act.DepletedSoil and <= Act.LostClover;

    // A failed seedling costs no fertility. A ripe row has drawn its nutrients
    // even if the fruit eventually spoils or feeds someone other than the grower.
    private Camp DepleteSoil(Camp camp, FieldPlot field)
    {
        int remaining = (camp.Soil?.Fertility ?? RichSoil) - 1;
        var grower = people[field.GrowerId];
        // Neighbors can still eat here. Mention the shelf only where somebody knows to use it for crops.
        string wait = field.Yield >= MealAndSeed && GrowerEatsFirst(camp, field) &&
            people.Any(p => !p.Dead && p.Base?.Site == camp.Site && p.Farming?.SawSpoilageAt != null)
            ? $" Keep {Portions(MealAndSeed)} off the shelf until {grower.Name} has eaten from this row. There could be seed to save." : "";
        RecordField(grower, camp, field, Act.DepletedSoil,
            $"The row sown at hour {field.SownAt} ripened with {Portions(field.Yield)}. " +
            $"Fertility fell to {remaining}/{RichSoil}." + (remaining == 0 ? " The ground needs rest or feeding." : "") + wait);
        return camp with { Soil = new(remaining, new(field.GrowerId, tick), Recovery: camp.Soil?.Recovery) };
    }

    private Camp ClearRow(Camp camp) => camp with
    {
        Field = null,
        Soil = camp.Soil is { } soil ? soil with { BareSince = tick } : null
    };

    private void RestGround(int index, Soil soil)
    {
        var camp = camps[index];
        if (soil.Clover is { } clover)
        {
            if (camp.IsRuin(tick) || camp.Shelter?.Covered != true || CurrentSeason == Season.Winter)
                LoseClover(index, clover, CurrentSeason == Season.Winter ? "Winter frost" : "Loss of cover");
            return;
        }
        if (soil.Fertility >= RichSoil || soil.BareSince is not int since || tick - since < FallowHours) return;
        int recovered = soil.Fertility + 1;
        var work = new SoilWork(soil.LastCrop.PersonId, tick);
        var rest = new SoilRecovery(Act.FallowRecovery, work);
        camps[index] = camp with { Soil = soil with { Fertility = recovered, BareSince = tick, Recovery = rest } };
        Record(people[work.PersonId], Act.FallowRecovery,
            $"The ground at {BoatPoint(camp.Site)} lay fallow for three days after hour {soil.BareSince}. " +
            $"Fertility rose to {recovered}/{RichSoil}.", null, camp.Site);
    }

    private void LoseClover(int index, SoilWork clover, string cause)
    {
        var camp = camps[index];
        camps[index] = camp with { Soil = camp.Soil! with { Clover = null, BareSince = tick } };
        Record(people[clover.PersonId], Act.LostClover,
            $"{cause} destroyed the clover sown at hour {clover.Tick}. It never fed the soil.", null, camp.Site);
    }

    private Decision? RestoreSoil(Person p, int index, Camp camp, Soil soil)
    {
        if (MealDueAtCamp(p, camp)) return null;
        // The pen holds a single batch from the most recent successful feeding.
        if (camp.Herd is { HasManure: true } herd && tick - herd.FedAt >= 6)
        {
            var feed = new SoilWork(herd.KeeperId, herd.FedAt);
            return () => ImproveGround(p, index, camp with { Herd = herd with { HasManure = false } },
                Act.SpreadManure, feed, $"Spread manure from the goats {people[feed.PersonId].Name} fed at hour {feed.Tick}.");
        }

        // With a full shelf, the household can give a growing day to a cover crop.
        if (camp.TwinSeed != null || camp.Reserve is not { Length: ReserveCapacity } ||
            !biosphere!.CanBrowse(camp.Site, 1)) return null;
        return () =>
        {
            if (!biosphere.Browse(camp.Site, 1)) throw new InvalidOperationException("Clover seed was already taken.");
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Soil = soil with { Clover = new(p.Id, tick), BareSince = null } };
            return (SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.SowedClover,
                $"The shelf is full and fertility is {soil.Fertility}/{RichSoil}. Used one measure of local forage " +
                $"to sow clover. No fruit on this row. Dig it in after hour {tick + CropHours - 1}." + SowingSource(p),
                campSite: camp.Site), null);
        };
    }

    private Decision? TurnClover(Person p, int index, Camp camp, Soil soil)
    {
        if (soil.Clover is not { } clover || tick - clover.Tick < CropHours) return null;
        return () => ImproveGround(p, index, camp, Act.TurnedClover, clover,
            $"Dug in the clover {people[clover.PersonId].Name} sowed at hour {clover.Tick}.");
    }

    private (Person, int?) ImproveGround(Person p, int index, Camp camp, Act action, SoilWork source, string detail)
    {
        var soil = camp.Soil!;
        int recovered = Math.Min(RichSoil, soil.Fertility + 2);
        var change = new SoilRecovery(action, new(p.Id, tick), source);
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with
        {
            Soil = soil with { Fertility = recovered, Clover = null, BareSince = tick, Recovery = change }
        };
        return (SetGoal(p with { Fatigue = p.Fatigue + 1 }, action,
            $"{detail} One hour of work raised fertility from {soil.Fertility} to {recovered}/{RichSoil}.",
            campSite: camp.Site), null);
    }
}
