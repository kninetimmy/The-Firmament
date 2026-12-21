using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Orchard(int GrowerId, int SeedPatchId, int SownAt, int RipeAt);

// A plot holds no edible food until ripening. It is removed when emptied or lost.
public sealed partial record FieldPlot(int GrowerId, int SeedPatchId, int SownAt, int RipeAt, int Yield)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TendedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FieldBlade? Blade { get; init; }

    public int Portions { get; init; }
}

public sealed record FarmingExperience(int Harvests, int? LastSuccessfulSowing, bool AvoidAutumn)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PickFirst { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FieldPlot? Field { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FarmingExperience? Farming { get; init; }
}

public sealed partial class World
{
    private const int CropHours = 24;
    private const int TendAfter = 4;
    private const int TendBefore = 18;
    private const int CropKeeps = 48;

    private Decision? FarmDecision(Person p)
    {
        if (patches[0].RegrowHours == 0 || p.Fatigue >= Tired || p.TimberFrom != null ||
            p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof ||
            ChildOf(p.Id, tick) != null) return null;

        int index = LocalWorkCamp(p);
        if (index < 0) return null;
        var camp = camps[index];
        if (camp.Field is { } field)
        {
            if (field.TendedAt != null)
                return rules.HasIrrigation ? CanalDecision(p, index, camp, field) : null;
            if (field.GrowerId != p.Id || tick - field.SownAt < TendAfter) return null;
            return () =>
            {
                campWork.Add(index, camp.Shelter!);
                if (rules.HasDurableTools && camp.Blade is { } blade && blade.Uses < blade.Capacity)
                    return (ThinRow(p, index, camp, field, blade), null);
                camps[index] = camp with { Field = field with { TendedAt = tick } };
                return (FieldAction(p with { Fatigue = p.Fatigue + 1 }, camp, field, Act.TendedCrop,
                    $"Spent an hour clearing and loosening the row sown at hour {field.SownAt}."), null);
            };
        }

        if (CurrentSeason == Season.Winter || camp.Reserve is not { Length: > 1 } stock) return null;
        int own = Array.FindIndex(stock, portion => portion.GathererId == p.Id);
        if (own < 0) return null;

        // Requests settle after decisions, so leave the stock intact if another
        // resident here could need a meal this hour, regardless of decision order.
        if (people.Any(other => other.Id != p.Id && !other.Dead && other.At == camp.Site &&
            other.Base?.Site == camp.Site &&
            (other.Hunger + 1 >= Hungry || ChildOf(other.Id, tick) is { Hunger: >= Hungry })))
            return null;
        if (CurrentSeason == Season.Autumn && p.Farming?.AvoidAutumn == true) return null;

        return () =>
        {
            var seedFood = stock[own];
            bool learned = p.Farming is { Harvests: >= 2 };
            var row = new FieldPlot(p.Id, seedFood.Food.PatchId, tick, tick + CropHours, learned ? 3 : 2);
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Field = row, Reserve = [.. stock[..own], .. stock[(own + 1)..]] };
            string why = learned ? "Left more room between the seeds so the plants won't crowd each other." :
                "Trying to grow food from the seeds.";
            return (FieldAction(p with { Fatigue = p.Fatigue + 1 }, camp, row, Act.Sowed,
                $"Spent an hour sowing one portion I stored at hour {seedFood.DepositedAt}. " +
                $"Left {Portions(stock.Length - 1)} in reserve. {why}"), null);
        };
    }

    // The traveller supplies one already harvested portion and spends the hour
    // only on success. Never take another portion from the distant source.
    private int PlantOrchard(Person p, int seedPatchId)
    {
        var site = p.At;
        if (!rules.HasOutposts || patches[0].RegrowHours == 0 || !Arable(site) ||
            seedPatchId < 0 || seedPatchId >= patches.Length ||
            !WellAt(site) && FreshAtLaunch(site) == null) return -1;

        foreach (int id in VisiblePatches(site, stackalloc int[5]))
            if (patches[id].Site == site || patches[id].Portions > 0 || patches[id].Orchard != null) return -1;

        var orchard = new Orchard(p.Id, seedPatchId, tick, tick + CropHours);
        var fruit = new Patch(patches.Length, $"Orchard ({site.X}, {site.Y})", site, 0, 4, 12) { Orchard = orchard };
        patchSites.Add(site, fruit.Id);
        patches = [.. patches, fruit];
        indexedPatches = patches;
        return fruit.Id;
    }

    private void GrowFields()
    {
        if (rules.HasOutposts)
            foreach (var patch in patches)
            {
                if (patch.Orchard is not { } orchard || orchard.RipeAt != tick) continue;
                patches[patch.Id] = patch with { Portions = 2 };
                Record(people[orchard.GrowerId], Act.OrchardFruited,
                    $"The seeds planted at hour {orchard.SownAt} yielded two portions at {patch.Name}.",
                    patch.Id, patch.Site);
            }

        List<(int Index, Canal Canal)>? intakes = null;
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Field is not { } field) continue;
            if (camp.Shelter?.Covered != true || camp.IsRuin(tick))
                DamageField(i, "The camp lost its cover.");
            else if (CurrentSeason == Season.Winter)
                DamageField(i, "The first winter frost killed the row.", frost: true);
            else if (field.TendedAt == null && tick - field.SownAt >= TendBefore)
                DamageField(i, "The row went too long without tending.");
            else if (tick - field.RipeAt >= CropKeeps)
                DamageField(i, $"The ripe crop spoiled on the row: {Portions(field.Portions)} lost.", spoiled: true);
            else if (tick == field.RipeAt)
                camps[i] = camp with { Field = field with { Portions = field.Yield } };
            else if (rules.HasIrrigation && tick % 24 == CanalHour && tick < field.RipeAt &&
                field is { Canal: { Opened: not null } canal, Diversion: null })
                (intakes ??= []).Add((i, canal));
        }
        if (intakes != null) Irrigate(intakes);
    }

    private void DamageField(int campIndex, string cause, bool frost = false, bool spoiled = false)
    {
        var camp = camps[campIndex];
        if (camp.Field is not { } field) return;
        camps[campIndex] = camp with { Field = null };
        var grower = people[field.GrowerId];
        RecordField(grower, camp, field, Act.CropFailed, $"{cause} Lost the crop at ({camp.Site.X}, {camp.Site.Y}) " +
            $"sown at hour {field.SownAt}.");
        if (grower.Dead || grower.At != camp.Site) return;

        var experience = grower.Farming ?? new(0, null, false);
        if (frost && Frontier.SeasonAt(rules, field.SownAt) == Season.Autumn && !experience.AvoidAutumn)
        {
            people[grower.Id] = grower with { Farming = experience with { AvoidAutumn = true } };
            Record(grower, Act.LearnedFarming, "Saw the winter frost take this row. Won't risk more seed in autumn.",
                field.SeedPatchId, camp.Site);
        }
        else if (rules.HasHarvestFirst && spoiled && field.Portions == field.Yield && !experience.PickFirst)
        {
            people[grower.Id] = grower with { Farming = experience with { PickFirst = true } };
            Record(grower, Act.LearnedFarming,
                "I saw the whole crop spoil. Next time I'll pick ripe food before asking for a stored portion.",
                field.SeedPatchId, camp.Site);
        }
    }

    private Decision? HarvestDecision(Person p)
    {
        int index = LocalWorkCamp(p);
        if (index < 0) return null;
        var camp = camps[index];
        if (camp.Field is not { Portions: > 0 } field) return null;
        return () =>
        {
            int remaining = field.Portions - 1;
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Field = remaining == 0 ? null : field with { Portions = remaining } };

            var (hunger, share, reserved) = DivideStoredMeal(p);
            string why = p.Farming?.PickFirst == true && camp.Reserve != null
                ? "I've seen a whole row spoil. I'll leave the stored food for later. " : "";
            string detail = why + $"Picked one portion at ({camp.Site.X}, {camp.Site.Y}) from the row sown at hour {field.SownAt}; " +
                $"{Portions(remaining)} left on the row.{reserved} Hunger fell from {p.Hunger} to {hunger}.";
            var eater = FieldAction(p with { Hunger = hunger }, camp, field, Act.Harvested, detail);
            if (share)
                eater = SetGoal(eater, Act.SavedShare, detail, field.SeedPatchId, camp.Site);
            return (LearnFromHarvest(eater, camp, field), null);
        };
    }

    private Person LearnFromHarvest(Person p, Camp camp, FieldPlot field)
    {
        if (field.GrowerId != p.Id) return p;
        var experience = p.Farming ?? new(0, null, false);
        if (experience.LastSuccessfulSowing == field.SownAt) return p;

        int harvests = experience.Harvests + 1;
        if (harvests == 2)
            Record(p, Act.LearnedFarming, "Two tended rows yielded food, but the plants crowded each other. " +
                "Next time I'll leave more room between the seeds.",
                field.SeedPatchId, camp.Site);
        return p with { Farming = experience with { Harvests = harvests, LastSuccessfulSowing = field.SownAt } };
    }

    private Person FieldAction(Person p, Camp camp, FieldPlot field, Act action, string detail)
    {
        RecordField(p, camp, field, action, detail);
        return p with { Goal = new(action, detail, tick, field.SeedPatchId) };
    }

    private void RecordField(Person p, Camp camp, FieldPlot field, Act action, string detail) =>
        events.Add(new Incident(tick, p.Id, action, detail, field.SeedPatchId)
        { CampSite = camp.Site, Blade = field.Blade, Diversion = field.Diversion });
}
