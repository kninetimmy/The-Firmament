using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record BladeWork(int PersonId, int Tick);
public sealed record FieldBlade(BladeWork Bead, BladeWork Made, int Capacity, int Uses = 0,
    BladeWork? LastUse = null, BladeWork? Repair = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FieldBlade? Blade { get; init; }
}

public partial record Incident
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FieldBlade? Blade { get; init; }
}

public sealed partial class World
{
    // A successful smelter has an idle bench and can see the newly planted row.
    // Once tending is due, leave the work slot to the grower, even with a dull edge.
    private void WorkBlade(Person maker, int index, Camp camp)
    {
        if (camp.Field is not { TendedAt: null } field || tick - field.SownAt >= TendAfter) return;

        var blade = camp.Blade;
        Act action;
        string detail;
        if (blade == null)
        {
            if (camp.Beads == 0 || camp.LastSmelt is not { Bead: true } bead ||
                bead.Tick < camp.Workshop!.BuiltAt) return;
            int capacity = maker.Smelting!.Lesson == null ? 2 : 4;
            blade = new(new(bead.MakerId, bead.Tick), new(maker.Id, tick), capacity);
            camp = camp with { Beads = camp.Beads - 1 };
            action = Act.MadeBlade;
            string method = maker.Smelting.Lesson is { } lesson
                ? $"After my lesson with {people[lesson.TeacherId].Name} I folded and hammered a thicker edge."
                : "I flattened the bead into a thin edge.";
            detail = $"Spent an hour hammering one bead from hour {bead.Tick} into a blade for the row " +
                $"sown at hour {field.SownAt}. {method} The edge should last {capacity} rows.";
        }
        else
        {
            if (blade.Uses < blade.Capacity) return;
            action = Act.RepairedBlade;
            detail = $"The blade from hour {blade.Made.Tick} turned dull after {blade.Uses} rows. " +
                "Spent an hour hammering the edge back into shape. No new copper needed.";
            blade = blade with { Uses = 0, Repair = new(maker.Id, tick) };
        }

        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Blade = blade };
        events.Add(new Incident(tick, maker.Id, action, detail) { CampSite = camp.Site, Blade = blade });
        people[maker.Id] = maker with { Goal = new(action, detail, tick), Fatigue = maker.Fatigue + 1 };
    }

    private Person ThinRow(Person grower, int index, Camp camp, FieldPlot field, FieldBlade blade)
    {
        blade = blade with { Uses = blade.Uses + 1, LastUse = new(grower.Id, tick) };
        // Keep the actual tool used on the row. Later repairs cannot alter its history.
        field = field with { TendedAt = tick, Yield = field.Yield + 1, Blade = blade };
        camps[index] = camp with { Field = field, Blade = blade };
        string edge = (blade.Capacity - blade.Uses) switch
        {
            0 => "The edge is dull.",
            1 => "One use left.",
            int left => $"{left} uses left."
        };
        return FieldAction(grower with { Fatigue = grower.Fatigue + 1 }, camp, field, Act.ThinnedRow,
            $"Spent an hour thinning the row sown at hour {field.SownAt} with {people[blade.Made.PersonId].Name}'s " +
            $"blade from hour {blade.Made.Tick}. Room for one extra portion if the row ripens. {edge}");
    }
}
