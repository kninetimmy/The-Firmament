using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record BankClayLoad(int DiggerId, Cell Bank, int DugAt);
public sealed record PotteryWorkshop(int BuilderId, int BuiltAt, int PracticeAt, BankClayLoad? Load = null);
public sealed record PotteryJob(int BuiltAt, int DiggerId, int DugAt, CampPortion Wage);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LastPotFiredAt { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PotteryWorkshop? Workshop { get; init; }
}

public sealed partial class World
{
    // A prepared bench and one load of clay belong to the camp. Only shaping
    // earns food; check the actual shelf again after each hour of preparation.
    // Keep a fresh portion for the pot. The maker cannot pay themselves.
    private int FindPayment(Person maker, CampPortion[] shelf) => Array.FindIndex(shelf, s =>
        s.GathererId != maker.Id && s.Food.SpoilsAt > tick + 1L &&
        shelf.Any(other => other != s && other.Food.DriedAt == null));

    private void ArrangeWorkshops(IEnumerable<Person> available, List<int> nearby)
    {
        foreach (var p in available)
        {
            if (p.LastPotFiredAt is not int practice || p.Hunger < Hungry / 2) continue;
            int index = LocalWorkCamp(p);
            if (index < 0 || !HasSpare(index)) continue;
            var camp = camps[index];
            if (camp.Pot != null || RoofDue(camp.Shelter!) || camp.Reserve is not { Length: >= 2 } shelf) continue;
            int payment = FindPayment(p, shelf);
            if (payment < 0 || ResidentsAtShelf(camp.Site, nearby).Any(MealDue)) continue;

            if ((camp.Workshop?.Load?.Bank ?? BankClay(camp.Site)) is not { } bank) continue;
            campWork.Add(index, camp.Shelter!);
            var worker = p with { Fatigue = p.Fatigue + 1 };
            if (camp.Workshop is not { } bench)
            {
                camps[index] = camp with { Workshop = new(p.Id, tick, practice) };
                people[p.Id] = SetGoal(worker, Act.OpenedWorkshop,
                    $"I fired a pot at hour {practice}. Spent an hour levelling a clay bench under the roof " +
                    "and digging a firing pit beside it.", campSite: camp.Site);
            }
            else if (bench.Load == null)
            {
                camps[index] = camp with { Workshop = bench with { Load = new(p.Id, bank, tick) } };
                people[p.Id] = SetGoal(worker, Act.DugClay,
                    $"Spent an hour digging clay at ({bank.X}, {bank.Y}) and bringing one load to the " +
                    $"workshop at ({camp.Site.X}, {camp.Site.Y}).", campSite: camp.Site);
            }
            else
            {
                ShapeForPay(index, worker, payment);
            }
        }
    }

    private void ShapeForPay(int index, Person worker, int payment)
    {
        var camp = camps[index];
        var bench = camp.Workshop!;
        var clay = bench.Load!;
        var shelf = camp.Reserve!;
        var wage = shelf[payment];
        var pot = new ClayPot(worker.Id, clay.Bank, tick)
        {
            Job = new(bench.BuiltAt, clay.DiggerId, clay.DugAt, wage)
        };
        camps[index] = camp with
        {
            Workshop = bench with { Load = null },
            Pot = pot,
            Reserve = [.. shelf[..payment], .. shelf[(payment + 1)..]]
        };
        string digger = clay.DiggerId == worker.Id ? "I" : people[clay.DiggerId].Name;
        string detail = $"Shaped a pot at the workshop opened at hour {bench.BuiltAt}. " +
            $"Used the clay {digger} brought at hour {clay.DugAt}. " +
            $"My pay is the portion {people[wage.GathererId].Name} left at hour {wage.DepositedAt}.";
        RecordPot(worker.Id, camp.Site, Act.ShapedPot, pot, detail);
        people[worker.Id] = worker with { Goal = new(Act.ShapedPot, detail, tick), Wage = wage };
    }
}
