using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record MasonryWork(int PersonId, int Tick);
public sealed record KilnBatch(int PersonId, int Tick, int PracticeAt, CampPole Fuel);
public sealed record Windbreak(BankClayLoad Clay, Cell Water, KilnBatch? Bricks = null,
    MasonryWork? Cement = null, MasonryWork? Footing = null, MasonryWork? Wall = null,
    MasonryWork? Sand = null, KilnBatch? Glass = null, MasonryWork? Fitted = null,
    MasonryWork? LastBreak = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Windbreak? Windbreak { get; init; }
}

public sealed partial class World
{
    private static bool IsConstructionEvent(Act code) => code is >= Act.MouldedBricks and <= Act.LostWindbreak;

    // The potter works at an idle pit. A roofer can take over the building work.
    // A fresh covering disturbs the seal where the glass meets the eaves.
    private void ArrangeConstruction(Func<Person, bool> free, List<int> nearby)
    {
        foreach (var p in people)
        {
            if (p.LastPotFiredAt == null && p.Lesson == null) continue;
            int index = LocalWorkCamp(p);
            if (index < 0 || camps[index] is not { Workshop: { } bench } camp ||
                camp.Windbreak?.Fitted?.Tick >= camp.Shelter!.Parts[^1].Tick ||
                RoofDue(camp.Shelter!) || !free(p) || ResidentsAtShelf(camp.Site, nearby).Any(MealDue)) continue;

            var job = camp.Windbreak;
            Act action;
            string detail;
            CampPole? fuel = null;
            if (job == null)
            {
                if (p.LastPotFiredAt == null || camp.Pot?.FiredAt == null || bench.Load != null ||
                    BankClay(camp.Site) is not { } bank || FreshAtLaunch(bank) is not { } water) continue;
                job = new(new(p.Id, bank, tick), water);
                action = Act.MouldedBricks;
                detail = $"The shared bed is open to the wind. Brought shells and a load of clay from {BoatPoint(bank)} " +
                    $"to the workshop from hour {bench.BuiltAt}. Moulded bricks. They need an hour to dry.";
            }
            else if (job.Bricks == null)
            {
                if (p.LastPotFiredAt is not int practice || tick - job.Clay.DugAt < 2 || !HasSpare(index)) continue;
                fuel = RemoveSpare(index);
                job = job with { Bricks = new(p.Id, tick, practice, fuel) };
                action = Act.FiredBricks;
                detail = $"I fired a pot at hour {practice}. Burned a spare pole in the pit to fire the bricks " +
                    $"from hour {job.Clay.DugAt} and turn the shells into lime. {Origin(fuel)}";
            }
            else if (job.Cement == null)
            {
                if (p.LastPotFiredAt == null) continue;
                job = job with { Cement = new(p.Id, tick) };
                action = Act.GroundCement;
                detail = $"Crushed one brick from hour {job.Bricks.Tick} and ground it with the shell lime " +
                    "to make cement. Kept the other bricks for the wall.";
            }
            else if (job.Footing == null)
            {
                if (p.Lesson == null) continue;
                job = job with { Footing = new(p.Id, tick) };
                action = Act.PouredConcrete;
                detail = $"Mixed the cement from hour {job.Cement.Tick} with gravel from {BoatPoint(job.Clay.Bank)} " +
                    $"and water from {BoatPoint(job.Water)}. Poured a concrete footing. Give it a day to set.";
            }
            else if (job.Wall == null)
            {
                if (p.Lesson == null || tick - job.Footing.Tick < 24) continue;
                job = job with { Wall = new(p.Id, tick) };
                action = Act.RaisedWindbreak;
                detail = $"I learned roofing at hour {p.Lesson.Tick}. Laid the bricks from hour {job.Bricks.Tick} " +
                    $"on the concrete from hour {job.Footing.Tick}. The gap under the eaves still lets the wind through.";
            }
            else if (job.Sand == null)
            {
                if (p.LastPotFiredAt == null) continue;
                job = job with { Sand = new(p.Id, tick) };
                action = Act.GatheredSand;
                detail = $"Sifted one load of sand from {BoatPoint(job.Clay.Bank)} for a pane above the brick wall.";
            }
            else if (job.Glass == null)
            {
                if (p.LastPotFiredAt is not int practice || !HasSpare(index)) continue;
                fuel = RemoveSpare(index);
                job = job with { Glass = new(p.Id, tick, practice, fuel) };
                action = Act.CastGlass;
                detail = $"I fired a pot at hour {practice}. Burned a spare pole at the pit and fused the sand " +
                    $"from hour {job.Sand.Tick} with wood ash. Cast a pane to cool overnight. {Origin(fuel)}";
            }
            else
            {
                if (p.Lesson == null || tick - job.Glass.Tick < 12) continue;
                action = job.Fitted == null ? Act.FittedGlass : Act.RefittedGlass;
                string work = job.Fitted == null ? "Fitted" : "The new roof disturbed the old seal. Reused and resealed";
                detail = $"{work} the glass from hour {job.Glass.Tick} with clay from {BoatPoint(job.Clay.Bank)} " +
                    $"above the wall from hour {job.Wall.Tick}. No more draught at the bed.";
                job = job with { Fitted = new(p.Id, tick) };
            }

            if (fuel == null) campWork.Add(index, camp.Shelter!);
            camps[index] = camps[index] with { Windbreak = job };
            people[p.Id] = fuel == null
                ? SetGoal(p with { Fatigue = p.Fatigue + 1 }, action, detail, campSite: camp.Site)
                : PoleWork(p, action, detail, camp.Site, fuel);
        }
    }

    private Camp LoseGlass(Camp camp)
    {
        if (camp.Windbreak is not { Glass: { } glass } job) return camp;
        Record(people[glass.PersonId], Act.ShatteredGlass,
            $"The falling roof shattered the pane cast at hour {glass.Tick}. " +
            $"The brick wall from hour {job.Wall!.Tick} and concrete footing from hour {job.Footing!.Tick} still stand.",
            null, camp.Site);
        return camp with
        {
            Windbreak = job with { Sand = null, Glass = null, Fitted = null, LastBreak = new(glass.PersonId, tick) }
        };
    }
}
