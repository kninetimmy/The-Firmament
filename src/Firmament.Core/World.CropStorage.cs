using System.Text.Json.Serialization;

namespace Firmament.Core;

// A portion keeps the row and the lesson behind the decision even on the road.
public sealed record CropSource(Cell Site, int GrowerId, int SownAt, int RipeAt, int StoredBy, int StoredAt, int SawSpoilageAt);

public partial record Incident
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CropSource? Crop { get; init; }
}

public sealed partial class World
{
    private Decision? StoreCrop(Person p, int index, Camp camp, FieldPlot field, List<(int Id, int Patch)> packers)
    {
        if (p.Farming?.SawSpoilageAt is not int lesson || p.Provision != null ||
            camp.Reserve?.Length >= ReserveCapacity || MealDueAtCamp(p, camp) ||
            packers.Any(order => people[order.Id].Base?.Site == camp.Site)) return null;

        // A grower inspecting paired fruit gets first claim even if another
        // resident takes their turn earlier. Leave the last portion for a meal.
        var grower = people[field.GrowerId];
        if (grower.Id != p.Id && !grower.Dead && grower.At == camp.Site && grower.Base?.Site == camp.Site &&
            CanPlant(grower) && CanSelectSeed(grower, camp, field)) return null;

        // With two left the chance has gone. With four, one can go on the shelf.
        if (field.Portions == MealAndSeed && GrowerEatsFirst(camp, field)) return null;

        var source = new CropSource(camp.Site, grower.Id, field.SownAt, field.RipeAt, p.Id, tick, lesson);
        var food = new Provision(field.SeedPatchId, tick, tick) { Crop = source };
        if (food.SpoilsAt <= tick + 1L) return null;
        return () =>
        {
            campWork.Add(index, camp.Shelter!);
            var row = field with { Portions = field.Portions - 1 };
            camps[index] = camp with { Field = row };
            Deposit(index, new(p.Id, food), workReserved: true);
            string detail = $"I saw a whole crop spoil at hour {lesson}. Spent an hour storing one portion " +
                $"from the row sown at hour {field.SownAt}. It ripened at hour {field.RipeAt} and will spoil " +
                $"at hour {food.SpoilsAt}. Left {Portions(row.Portions)} on the row.";
            return (FieldAction(p with { Fatigue = p.Fatigue + 1 }, camp, row, Act.StoredCrop, detail, source), null);
        };
    }
}
