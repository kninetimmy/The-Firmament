using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record TownField(Cell Site, int GrowerId, int SeedPatchId, int SownAt, int RipeAt,
    int? PloughedAt = null, int Portions = 0)
{
    public int Yield => PloughedAt == null ? 2 : 4;
}

public sealed record Plough(int BuilderId, int BuiltAt, int Uses = 0);
public sealed record FarmCrop(Cell Site, int GrowerId, int SownAt, int RipeAt);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableList<TownField>? Farmland { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Plough? Plough { get; init; }
}

public partial record Provision
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FarmCrop? FarmCrop { get; init; }
}

public sealed partial class World
{
    internal const int PloughLife = 3;

    // A plot can belong only to one of the four roofs touching it.
    private bool IsFarmland(Cell site)
    {
        Span<Cell> adjacent = stackalloc Cell[4];
        Valley.FillNeighbors(site, Wraps, adjacent);
        foreach (var next in adjacent)
            if (FindCamp(next)?.Farmland is { } fields)
                foreach (var field in fields)
                    if (field.Site == site) return true;
        return false;
    }

    private static bool FarmGround(Frontier land, Cell site) =>
        !Frontier.InVale(site) && land.Terrain(site) is 'f' or 'g' or 's' or 'p' or 'b' or 'm' &&
        !land.HasTimber(site);

    private static int FieldLife(Season? season) => season == Season.Summer ? Provision.FreshHours : CropKeeps;

    private void AgeFarmland()
    {
        foreach (int i in campsToTend)
        {
            var camp = camps[i];
            if (camp.Plough is { } tool && camp.IsRuin(tick))
            {
                Record(people[tool.BuilderId], Act.WoreOutPlough,
                    $"The camp fell to ruin. Lost the plough made at hour {tool.BuiltAt}.", null, camp.Site);
                camps[i] = camp = camp with { Plough = null };
            }
            if (camp.Farmland is not { } fields) continue;
            for (int n = fields.Count - 1; n >= 0; n--)
            {
                var field = fields[n];
                string? loss = camp.IsRuin(tick) ? "The camp fell to ruin." :
                    camp.Shelter?.Covered != true ? "We lost the roof." :
                    CurrentSeason == Season.Winter ? "Winter frost killed the crop." :
                    tick % 24 == 0 && Hit(field.Site) ? $"{biosphere!.WeatherAt(field.Site)} struck the field." :
                    tick - field.RipeAt >= FieldLife(CurrentSeason) ? $"{Portions(field.Portions)} spoiled unpicked." : null;
                if (loss != null)
                {
                    Record(people[field.GrowerId], Act.LostField,
                        $"{loss} Lost the field at {BoatPoint(field.Site)} sown at hour {field.SownAt}.",
                        field.SeedPatchId, camp.Site);
                    fields = fields.RemoveAt(n);
                }
                else if (tick == field.RipeAt)
                    fields = fields.SetItem(n, field with { Portions = field.Yield });
            }
            if (fields != camp.Farmland) camps[i] = camp with { Farmland = fields.IsEmpty ? null : fields };
        }
    }

    private void ArrangeFarmland(Person?[] partners)
    {
        if (patches[0].RegrowHours == 0 || CurrentSeason == Season.Winter) return;
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null && Adult(p, tick) &&
            p.TimberFrom == null && p.Ember == null && p.Provision == null && p.Illness == null &&
            p.Fatigue + 2 < Tired && !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) && HasSpareHour(p);

        List<int> nearby = [];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Commons == null && camp.Granary == null ||
                camp.Farmland == null && camp.Reserve is not { Length: >= 2 } ||
                !GranaryWorkSpace(i) || camp.Field is { TendedAt: null } row && tick - row.SownAt >= TendAfter)
                continue;

            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue)) continue;
            var fields = camp.Farmland;
            if (camp.Reserve is not { Length: >= ReserveCapacity } &&
                fields?.Find(f => f.Portions > 0) is { } ripe && residents.FirstOrDefault(Free) is { } picker)
            {
                HarvestField(i, camp, picker, ripe);
                continue;
            }
            if (RoofDue(camp.Shelter!)) continue;
            if (fields?.Find(f => f.PloughedAt == null && tick - f.SownAt < TendBefore) is { } young)
            {
                var grower = people[young.GrowerId];
                if (grower.At == camp.Site && grower.Base?.Site == camp.Site && Free(grower) &&
                    WorkFurrows(i, camp, grower, young)) continue;
            }
            if (fields?.Count == 2 || camp.Reserve is not { Length: >= 2 } shelf || camp.TwinSeed != null) continue;
            var (meals, mouths) = TownFood(camp);
            if (meals <= mouths) continue;
            foreach (var p in residents)
            {
                if (!Free(p) || !CanPlant(p) || p.Farming == null && camp.Field?.GrowerId != p.Id &&
                    !(camp.Soil != null && p.Pursuit?.Provisioning is { Proven: true })) continue;
                int own = Array.FindIndex(shelf, s => s.GathererId == p.Id && s.Food.DriedAt == null);
                if (own < 0) continue;
                if (SowField(i, camp, p, shelf, own)) break;
            }
        }
    }

    private bool SowField(int index, Camp camp, Person p, CampPortion[] shelf, int own)
    {
        foreach (var site in frontier!.Neighbors(camp.Site))
        {
            if (CampIndex(site) >= 0 || LastHomeAt(site) >= 0 || FruitAt(site) ||
                !FarmGround(frontier, site) || IsFarmland(site) || OnMainRoad(site) ||
                !p.AllowsBridgeStep(camp.Site, site)) continue;
            var seed = shelf[own];
            var plot = new TownField(site, p.Id, seed.Food.PatchId, tick, tick + CropHours);
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with
            {
                Reserve = [.. shelf[..own], .. shelf[(own + 1)..]],
                Farmland = (camp.Farmland ?? []).Add(plot)
            };
            people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.SowedField,
                $"Sowed the field at {BoatPoint(site)} with one portion I stored at hour {seed.DepositedAt}. " +
                $"Left {Portions(shelf.Length - 1)} at home. The crop is due at hour {plot.RipeAt}." + SowingSource(p),
                plot.SeedPatchId, camp.Site, seed.Food.Crop);
            return true;
        }
        return false;
    }

    // Draw shallow furrows between the seedlings, not through the planted rows.
    private bool WorkFurrows(int index, Camp camp, Person p, TownField field)
    {
        if (camp.Plough is not { } tool)
        {
            if (p.Lesson == null || FreightTimber(index) is not { } wood) return false;
            camps[index] = camps[index] with { Plough = new(p.Id, tick) };
            people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.MadePlough,
                $"Shaped a wooden plough to weed between the rows at {BoatPoint(field.Site)}. {wood}",
                campSite: camp.Site);
            return true;
        }
        if (tick - field.SownAt < TendAfter) return false;
        int uses = tool.Uses + 1;
        var worked = field with { PloughedAt = tick };
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with
        {
            Farmland = camp.Farmland!.Replace(field, worked),
            Plough = uses == PloughLife ? null : tool with { Uses = uses }
        };
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.PloughedField,
            $"Pulled {people[tool.BuilderId].Name}'s plough from hour {tool.BuiltAt} between the rows at " +
            $"{BoatPoint(field.Site)}. Clearing the weeds leaves room for {Portions(worked.Yield)} instead of " +
            $"{field.Yield}. Use {uses} of {PloughLife}.", field.SeedPatchId, camp.Site);
        if (uses == PloughLife)
            Record(p, Act.WoreOutPlough, $"The point of the plough made at hour {tool.BuiltAt} split after {uses} fields.",
                null, camp.Site);
        return true;
    }

    private int PickFieldPortion(int index, Camp camp, TownField field)
    {
        var fields = camp.Farmland!;
        int left = field.Portions - 1;
        fields = left == 0 ? fields.Remove(field) : fields.Replace(field, field with { Portions = left });
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Farmland = fields.IsEmpty ? null : fields };
        return left;
    }

    private Person EatFromField(int index, Camp camp, Person p, TownField field)
    {
        int left = PickFieldPortion(index, camp, field);
        var (hunger, share, reserved) = DivideStoredMeal(p);
        string detail = $"I ate from the field at {BoatPoint(field.Site)} that {people[field.GrowerId].Name} " +
            $"sowed at hour {field.SownAt}. Left {Portions(left)} in the field.{reserved} " +
            $"Hunger fell from {p.Hunger} to {hunger}.";
        var fed = SetGoal(p with { Hunger = hunger }, Act.AteFieldCrop, detail, field.SeedPatchId, camp.Site);
        return share ? SetGoal(fed, Act.SavedShare, detail, field.SeedPatchId, camp.Site) : fed;
    }

    private void HarvestField(int index, Camp camp, Person p, TownField field)
    {
        var food = new Provision(field.SeedPatchId, tick, tick)
        {
            FarmCrop = new(field.Site, field.GrowerId, field.SownAt, field.RipeAt)
        };
        int left = PickFieldPortion(index, camp, field);
        Deposit(index, new(p.Id, food), workReserved: true);
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.HarvestedField,
            $"Brought one portion home from {BoatPoint(field.Site)}, sown by {people[field.GrowerId].Name} " +
            $"at hour {field.SownAt}. Ripe since hour {field.RipeAt}, it keeps until hour {food.SpoilsAt}. " +
            $"Left {Portions(left)} in the field.", field.SeedPatchId, camp.Site);
    }

    private static void ValidateFarmland(Snapshot state)
    {
        var level = state.Level;
        Frontier? land = null;
        HashSet<Cell> plots = [];
        bool Worker(int id, int hour) => (uint)id < state.People.Length && state.People[id] is { } p &&
            Adult(p, hour) && (!p.Dead || p.Goal.Since > hour);
        bool ValidCrop(Cell site, int id, int patch, int sown, int ripe) =>
            level.HasTownCenters && Frontier.Contains(site, level.Wraps) && (uint)patch < state.Patches.Length &&
            sown > 0 && sown <= state.Tick && Worker(id, sown) && (long)sown + CropHours == ripe &&
            Frontier.SeasonAt(level, sown) != Season.Winter;
        void Check(Provision? food)
        {
            if (food?.FarmCrop is not { } crop) return;
            if (food.Crop != null || !ValidCrop(crop.Site, crop.GrowerId, food.PatchId, crop.SownAt, crop.RipeAt) ||
                food.PackedAt < crop.RipeAt || food.PackedAt > state.Tick ||
                food.PackedAt - crop.RipeAt >= FieldLife(Frontier.SeasonAt(level, food.PackedAt)))
                throw new InvalidDataException($"Invalid harvest from {BoatPoint(crop.Site)} at hour {state.Tick}.");
        }

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp == null) continue;
            foreach (var portion in camp.Reserve ?? []) Check(portion?.Food);
            foreach (var portion in camp.Granary?.Stock ?? []) Check(portion?.Food);
            Check(camp.Pot?.Portion?.Food);
            if (camp.Farmland == null && camp.Plough == null) continue;
            InvalidDataException Error() => new($"Invalid farm at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            if (!level.HasTownCenters || state.Seed < 0 || camp.IsRuin(state.Tick) || camp.Shelter == null ||
                camp.Founded < 0 || camp.LastUsed > state.Tick || state.Patches is not [{ RegrowHours: > 0 }, ..] ||
                camp.Commons == null && camp.Granary == null || !Frontier.Contains(camp.Site, level.Wraps) ||
                camp.Plough is { } tool && (tool.BuiltAt <= camp.Founded ||
                    (long)tool.BuiltAt + tool.Uses > camp.LastUsed || !Worker(tool.BuilderId, tool.BuiltAt) ||
                    tool.Uses is < 0 or >= PloughLife)) throw Error();
            if (camp.Farmland is not { } fields) continue;
            if (fields.Count is < 1 or > 2 || !camp.Shelter.Covered ||
                Frontier.SeasonAt(level, state.Tick) == Season.Winter) throw Error();
            foreach (var f in fields)
                if (f == null || !ValidCrop(f.Site, f.GrowerId, f.SeedPatchId, f.SownAt, f.RipeAt) ||
                    f.SownAt <= camp.Founded || f.SownAt > camp.LastUsed || f.Site.Distance(camp.Site, level.Wraps) != 1 ||
                    !plots.Add(f.Site) || !FarmGround(land ??= new(state.Seed, level.Wraps, level.HasWaterways), f.Site) ||
                    f.PloughedAt is int when && (when > state.Tick || when > camp.LastUsed ||
                        when - f.SownAt is < TendAfter or >= TendBefore) ||
                    state.Tick - f.RipeAt >= FieldLife(Frontier.SeasonAt(level, state.Tick)) ||
                    (state.Tick < f.RipeAt ? f.Portions != 0 : f.Portions < 1 || f.Portions > f.Yield)) throw Error();
        }
        if (plots.Count > 0 && ((state.CampRows ?? []).Any(c => plots.Contains(c.Site) ||
                c.MainRoad is { Trips: >= 3, Course: { } route } && route.Any(plots.Contains)) ||
            state.People.Any(p => plots.Contains(p.Home)) || state.Patches.Any(p => plots.Contains(p.Site))))
            throw new InvalidDataException($"A field overlaps an occupied site at hour {state.Tick}.");
        foreach (var p in state.People)
        {
            Check(p.Provision);
            Check(p.Wage?.Food);
            Check(p.Trek?.Food);
            Check(p.Cargo?.Food);
        }
    }
}
