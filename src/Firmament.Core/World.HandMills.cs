using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record HandMill(int BuilderId, int BuiltAt, int Uses = 0);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HandMill? HandMill { get; init; }
}

public partial record Provision
{
    // Grinding and drying the cake take the same hour, recorded in DriedAt.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MillerId { get; init; }
}

public sealed partial class World
{
    internal const int MillLife = 4;

    private static void ValidateMills(Snapshot state)
    {
        var level = state.Level;
        bool Worker(int id, int hour) => (uint)id < state.People.Length && state.People[id] is { } p &&
            Adult(p, hour) && (!p.Dead || p.Goal.Since > hour);

        void CheckFood(Provision? food)
        {
            ValidateCooling(state, food);
            // A traveller may have taken the cake out from under cover since milling.
            if (food?.MillerId is int id && (!level.HasTownCenters || food.DriedAt is not int hour ||
                hour <= food.PackedAt || hour > state.Tick || !Worker(id, hour) ||
                hour >= (food with { DriedAt = null, StoredAt = food.PackedAt }).SpoilsAt))
                throw new InvalidDataException($"Invalid milled portion from hour {food.PackedAt}.");
        }

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.HandMill is { } mill && (!level.HasTownCenters || !Frontier.Contains(camp.Site, level.Wraps) ||
                camp.Shelter == null || camp.Founded < 0 || mill.BuiltAt <= camp.Founded || camp.LastUsed > state.Tick ||
                mill.Uses is < 0 or >= MillLife || (long)mill.BuiltAt + mill.Uses > camp.LastUsed ||
                camp.IsRuin(state.Tick) || !Worker(mill.BuilderId, mill.BuiltAt)))
                throw new InvalidDataException($"Invalid hand mill at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            foreach (var portion in camp?.Reserve ?? []) CheckFood(portion?.Food);
            foreach (var portion in camp?.Granary?.Stock ?? []) CheckFood(portion?.Food);
            ValidateCooling(state, camp?.Pot?.Portion?.Food);
        }
        foreach (var p in state.People)
        {
            CheckFood(p.Provision);
            CheckFood(p.Wage?.Food);
            CheckFood(p.Trek?.Food);
            CheckFood(p.Cargo?.Food);
        }
    }

    private void AgeMills()
    {
        foreach (int i in campsToTend)
        {
            var camp = camps[i];
            if (camp.HandMill is not { } mill || !camp.IsRuin(tick)) continue;
            Record(people[mill.BuilderId], Act.LostMill,
                $"The camp fell to ruin. Lost the hand mill built at hour {mill.BuiltAt}.", null, camp.Site);
            camps[i] = camp with { HandMill = null };
        }
    }

    private void ArrangeMilling(Person?[] partners)
    {
        bool Free(Person p) => p.Drying is { Practice: > 0 } && p.Goal.Since != tick && partners[p.Id] == null &&
            p.TimberFrom == null && p.Ember == null && p.Provision == null && p.Fatigue + 2 < Tired &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) && HasSpareHour(p) && LocalWorkCamp(p) >= 0;

        List<int> nearby = [];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Reserve is not { Length: >= 2 } shelf || camp.Shelter?.Branches == 0 && !HasSpare(i) ||
                !GranaryWorkSpace(i) || RoofDue(camp.Shelter!)) continue;

            // The shelf is already in expiry order. Prefer a field harvest, then a row, then gathered fruit.
            long ready = camp.HandMill == null ? tick + 1L : tick;
            var portion = shelf.Where(s => s.Food.DriedAt == null && s.Food.SpoilsAt > ready)
                .MinBy(s => s.Food.FarmCrop != null ? 0 : s.Food.Crop != null ? 1 : 2);
            if (portion == null) continue;
            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue) || residents.FirstOrDefault(Free) is not { } worker ||
                FreightTimber(i) is not { } wood) continue;

            var miller = worker with { Fatigue = worker.Fatigue + 1 };
            if (camp.HandMill is not { } mill)
            {
                camps[i] = camps[i] with { HandMill = new(worker.Id, tick) };
                people[worker.Id] = SetGoal(miller, Act.BuiltHandMill,
                    $"Our spare food will spoil at hour {portion.Food.SpoilsAt}. I spent an hour carving a bed " +
                    $"for a hand mill and fitting a smooth stone from the camp ring. {wood}", campSite: camp.Site);
                continue;
            }

            var food = portion.Food;
            var cake = food with { DriedAt = tick, MillerId = worker.Id };
            // A cart can deliver identical portions. Change one slot, not every equal record.
            var stock = shelf.ToArray();
            int first = Array.IndexOf(shelf, portion);
            stock[first] = portion with { Food = cake };
            // A pole can supply both paddles and kindling. With only fallen
            // boughs the miller needs two. Leave the noon pulse for irrigation.
            int second = -1;
            bool splitPole = camp.Shelter!.Branches == 0;
            if (rules.HasWaterwheels && (splitPole || campWork[i].Branches > 0) && CurrentSeason != Season.Summer &&
                tick % 24 != CanalHour && (mill.Uses > 0 || KnowsPractice(worker, Act.TurnedWaterwheel)) &&
                FreshAtLaunch(camp.Site) is { } bank && frontier!.RiverAt(bank) is { Radius: > 0 })
            {
                second = Array.FindIndex(stock, s => s.Food.DriedAt == null);
                if (second >= 0)
                {
                    var extra = stock[second];
                    if (!splitPole) campWork[i] = campWork[i] with { Branches = campWork[i].Branches - 1 };
                    stock[second] = extra with { Food = extra.Food with { DriedAt = tick, MillerId = worker.Id } };
                }
            }
            int uses = mill.Uses + 1;
            camps[i] = camps[i] with
            {
                HandMill = uses == MillLife ? null : mill with { Uses = uses },
                Reserve = [.. stock.OrderBy(s => s.Food.SpoilsAt)]
            };
            string source = food.FarmCrop is { } field ? $"crop from the field at {BoatPoint(field.Site)}" :
                food.Crop != null ? "row crop" : "fruit";
            string detail = $"On the hand mill built at hour {mill.BuiltAt}, I ground one portion of {source} " +
                $"{people[portion.GathererId].Name} picked at hour {food.PackedAt}. I lit shavings by friction " +
                $"and dried the cake over the embers. {wood} It keeps until hour {cake.SpoilsAt} instead of hour " +
                $"{food.SpoilsAt}. Use {uses} of {MillLife}.";
            if (second < 0)
                people[worker.Id] = SetGoal(miller, Act.MilledFood, detail, food.PatchId, camp.Site, food.Crop);
            else
            {
                var extra = stock[second];
                string paddles = splitPole ? "the unburnt length of the pole" : "another bough";
                FinishPractice(i, worker, Act.TurnedWaterwheel, detail +
                    $" I fitted paddles from {paddles}. The current turned the stone for a second cake " +
                    $"from {people[extra.GathererId].Name}'s portion picked at hour {extra.Food.PackedAt}. " +
                    $"It keeps until hour {extra.Food.SpoilsAt}.");
            }
            if (uses == MillLife)
                Record(worker, Act.WoreOutMill, $"The wooden bed of the hand mill built at hour {mill.BuiltAt} " +
                    $"split after {uses} uses.", null, camp.Site);
        }
    }
}
