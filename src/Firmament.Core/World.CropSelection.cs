using System.Text.Json.Serialization;

namespace Firmament.Core;

// One portion from a paired-fruit plant. Keep just the parent row, not a chain of crops.
public sealed record SeedLot(int GrowerId, int SeedPatchId, int SownAt, int KeptAt);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SeedLot? TwinSeed { get; init; }

    // Keep the settlement's last loss visible when following someone else's journal.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Incident? LastSeedLoss { get; init; }
}

public partial record Incident
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SeedLot? TwinSeed { get; init; }
}

public sealed partial class World
{
    // One portion for the grower's meal, then two so that one can be kept for seed.
    private const int MealAndSeed = 3;

    private static bool IsSeedEvent(Act action) => action is Act.KeptSeed or Act.Replanted or Act.LostSeed;

    private bool CanSelectSeed(Person grower, Camp camp, FieldPlot field)
    {
        // Inspect only a row the grower has already picked for a meal. One in
        // eight wild sowings has a stem bearing two fruit; selected rows breed true.
        return camp.TwinSeed == null && grower.Farming?.LastSuccessfulSowing == field.SownAt &&
            (field.TwinSeed != null || frontier!.Sample(camp.Site.X, camp.Site.Y, field.SownAt) < 32) &&
            !MealDueAtCamp(grower, camp);
    }

    // Nobody can tell paired fruit from ordinary fruit until the grower eats from
    // the row, so residents wait for every row that could still provide seed.
    private bool GrowerEatsFirst(Camp camp, FieldPlot field)
    {
        var grower = people[field.GrowerId];
        return rules.HasGrowerFirst && camp.TwinSeed == null && !grower.Dead && grower.Base?.Site == camp.Site &&
            grower.Farming?.LastSuccessfulSowing != field.SownAt && CanPlant(grower);
    }

    private Decision SelectSeed(Person grower, int index, Camp camp, FieldPlot field)
    {
        return () =>
        {
            var seed = new SeedLot(grower.Id, field.SeedPatchId, field.SownAt, tick);
            var picked = field with { Portions = field.Portions - 1 };
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Field = picked, TwinSeed = seed };
            string detail = $"Two fruits on one stem in the row I sowed at hour {field.SownAt}. " +
                "Spent an hour setting aside one portion for seed instead of eating it. " +
                $"{Portions(picked.Portions)} left on the row.";
            return (FieldAction(grower with { Fatigue = grower.Fatigue + 1 }, camps[index], picked,
                Act.KeptSeed, detail), null);
        };
    }

    private Decision Replant(Person p, int index, Camp camp, SeedLot seed)
    {
        string who = p.Id == seed.GrowerId ? "I" : people[seed.GrowerId].Name;
        return () => (SowRow(p, index, camp, seed.SeedPatchId, Act.Replanted,
            $"Spent an hour sowing the seed {who} kept at hour {seed.KeptAt}. " +
            "If the fruit grows in pairs again, we'll get one extra portion."), null);
    }

    private void SpoilSeed(int index, SeedLot seed)
    {
        var camp = camps[index];
        if (camp.Shelter?.Covered == true && !camp.IsRuin(tick) && CurrentSeason != Season.Winter) return;
        string cause = CurrentSeason == Season.Winter ? "Winter frost" : "Loss of cover";
        var loss = new Incident(tick, seed.GrowerId, Act.LostSeed,
            $"{cause} ruined the paired-fruit seed kept at hour {seed.KeptAt} from the row sown at hour {seed.SownAt}.",
            seed.SeedPatchId)
        { CampSite = camp.Site, TwinSeed = seed };
        events.Add(loss);
        camps[index] = camp with { TwinSeed = null, LastSeedLoss = loss };
    }
}
