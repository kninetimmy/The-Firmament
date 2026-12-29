using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record BankClayLoad(int DiggerId, Cell Bank, int DugAt);
public sealed record PotteryWorkshop(int BuilderId, int BuiltAt, int PracticeAt, BankClayLoad? Load = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PitKiln? Kiln { get; init; }
}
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
            if (p.LastPotFiredAt is not int practice) continue;
            bool seekingPay = p.Hunger >= Hungry / 2;
            if (!seekingPay && !rules.HasHouseholdCrafts) continue;
            int index = LocalWorkCamp(p);
            if (index < 0) continue;
            var camp = camps[index];
            if (RoofDue(camp.Shelter!)) continue;
            // A full pot and more fresh fruit justify keeping the pit instead
            // of starting over. Banking the earth doesn't burn another pole.
            if (rules.HasHouseholdCrafts && camp.Workshop == null &&
                camp.Pot is { Portion: not null, FiredAt: int fired } &&
                camp.Reserve?.Any(s => s.Food.DriedAt == null) == true &&
                !ResidentsAtShelf(camp.Site, nearby).Any(MealDue))
            {
                OpenPit(index, p, practice, $"The pot fired at hour {fired} is full and more fruit is waiting. " +
                    "Banked the old pit with earth and levelled a bench under the roof.");
                continue;
            }
            if (camp.Pot != null || !HasSpare(index) || camp.Reserve is not { Length: >= 2 } shelf) continue;
            int payment = seekingPay ? FindPayment(p, shelf) : -1;
            // A household with fruit to preserve can prepare its own pit. Only
            // a paid order commits the bench to digging clay for someone else.
            bool ownPit = rules.HasHouseholdCrafts && camp.Workshop == null &&
                shelf.Any(s => s.GathererId == p.Id && s.Food.DriedAt == null);
            if (payment < 0 && !ownPit || ResidentsAtShelf(camp.Site, nearby).Any(MealDue)) continue;

            if ((camp.Workshop?.Load?.Bank ?? BankClay(camp.Site)) is not { } bank) continue;
            if (camp.Workshop is not { } bench)
            {
                OpenPit(index, p, practice, "Spent an hour levelling a clay bench under the roof " +
                    "and digging a firing pit beside it." + (payment < 0 ? " My own fruit needs a pot." : ""));
                continue;
            }
            campWork.Add(index, camp.Shelter!);
            var worker = p with { Fatigue = p.Fatigue + 1 };
            if (bench.Load == null)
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

    private void OpenPit(int index, Person p, int practice, string reason)
    {
        var camp = camps[index];
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Workshop = new(p.Id, tick, practice) };
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.OpenedWorkshop,
            $"I fired a pot at hour {practice}. {reason}", campSite: camp.Site);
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
