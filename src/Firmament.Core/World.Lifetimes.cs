namespace Firmament.Core;

public sealed partial class World
{
    private const int StrandedLimit = 3 * 24;

    // Founders are already adults. Birth hours precede the first observation;
    // family links put each parent before their child in founding order.
    private void SetBirthHours()
    {
        const int year = Frontier.HoursPerYear;
        foreach (var p in people)
        {
            int Draw(int layer) => frontier!.Sample(p.Home.X, p.Home.Y, layer);
            if (rules.HasGenerations)
            {
                // Start everyone young, then date each linked parent from their adult child.
                int young = -(20 + Draw(28) % (rules.HasCoastalFounders ? 10 : 12)) * year - Draw(29) * year / 256;
                people[p.Id] = p with { BornAt = young };
                if (p.ParentId is int id)
                {
                    var elder = people[id];
                    int gap = 20 + frontier!.Sample(elder.Home.X, elder.Home.Y, 28) % 10;
                    people[id] = elder with { BornAt = young - gap * year };
                }
                continue;
            }

            int born = p.ParentId is int parent
                ? people[parent].BornAt!.Value + (20 + Draw(28) % 10) * year
                : -(49 + Draw(28) % 23) * year - Draw(29) * year / 256;
            people[p.Id] = p with { BornAt = born };
        }
    }

    private Act? CauseOfDeath(Person p, Goal previous, int hour)
    {
        var birthplace = p.BirthHome ?? p.Home;
        int lifespan = 72 + frontier!.Sample(birthplace.X, birthplace.Y, 30) % 13;
        if (hour >= p.BornAt + lifespan * Frontier.HoursPerYear) return Act.Died;
        return previous.Code == Act.OutOfLeads && hour - previous.Since >= StrandedLimit ? Act.Starved : null;
    }

    private static string LastEntry(Person p, int hour, Act cause)
    {
        int age = (hour - p.BornAt!.Value) / Frontier.HoursPerYear;
        string why = cause == Act.Starved ? "hunger" : "old age";
        string detail = $"{p.Name} died of {why} at ({p.At.X}, {p.At.Y}), aged {age}.";
        return cause == Act.Starved ? $"{detail} Too weak to walk since hour {hour - StrandedLimit}." : detail;
    }

    private void EndLives()
    {
        var roster = Residents;
        int kept = 0;
        for (int i = 0; i < roster.Living.Count; i++)
        {
            var p = people[roster.Living[i]];
            if (p.Dead)
            {
                roster.RecordDeath(p);
                continue;
            }
            if (CauseOfDeath(p, p.Goal, tick) is not { } cause)
            {
                if (kept != i) roster.Living[kept] = p.Id;
                kept++;
                continue;
            }
            if (p.Mount != null)
                Record(p, Act.LostHorse, $"The horse was left without a rider when {p.Name} died.", null);
            if (p.Trek?.March?.Cart is { } load) LoseFoundingCart(p, load);
            if (p.Trek?.Food is { } food)
                Record(p, Act.LostRation, food.Crop == null ? $"Lost the portion {p.Name} packed at hour {food.PackedAt}." :
                    $"Lost the portion picked from the row at hour {food.PackedAt}.",
                    food.PatchId, food.Crop?.Site, food.Crop);
            if (p.Wage is { } wage)
                Record(p, Act.LostRation, $"Lost the meal {p.Name} earned drying fruit.", wage.Food.PatchId, p.At, wage.Food.Crop);
            if (p.Voyage?.Cargo is { } cargo) LoseCargo(p, cargo, "The sailor died.");
            if (p.Cargo is { } shipment) LoseSeaCargo(p, shipment, "The navigator died.");
            if (p.Rock is { } rock)
                Record(p, Act.LostRock, $"The rock dug at hour {rock.DugAt} fell beside {p.Name}.", null, rock.Camp);
            if (p.Voyage != null)
                Record(p, Act.BoatLost, $"{p.Name} died before returning to the launch.", null);
            // Keep identity, work, memories and the lesson chain for the observer.
            var record = p with
            {
                Base = null,
                Lead = null,
                Sites = null,
                TimberFrom = null,
                Rebuild = null,
                Rock = null,
                Mount = null,
                Provision = null,
                Wage = null,
                Ember = null,
                Expedition = null,
                Trek = null,
                Pressure = null,
                Boat = null,
                Voyage = null,
                Crossing = null,
                Cargo = null
            };
            people[p.Id] = SetGoal(record, cause, LastEntry(p, tick, cause));
            if (rules.HasSowingDiscovery && p.Sowing != null) NoteSowingLoss(p);
            if (p.Practices != null) NotePracticeLoss(p);
            roster.RecordDeath(p);
        }
        if (kept < roster.Living.Count)
        {
            roster.Living.RemoveRange(kept, roster.Living.Count - kept);
            indexedLocations = false;
        }
    }

    private void CheckLifeEvent(Incident e, Goal previous, CampBase?[] bases)
    {
        var person = people[e.PersonId];
        if (person.BornAt == null || previous.Code is Act.Died or Act.Starved)
            throw new InvalidDataException($"Invalid life history for {person.Name} at hour {e.Tick}.");
        var cause = CauseOfDeath(person, previous, e.Tick);
        if (cause == null && e.Code is not (Act.Died or Act.Starved)) return;
        if (cause == null || e.Code != cause || e.PatchId != null || e.CampSite != null ||
            CauseOfDeath(person, previous, e.Tick - 1) != null || person.Lead != null || person.Sites != null ||
            e.Detail != LastEntry(person, e.Tick, cause.Value))
            throw new InvalidDataException($"Invalid death record for {person.Name} at hour {e.Tick}.");
        bases[e.PersonId] = null;
    }
}
