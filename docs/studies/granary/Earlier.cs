using System.Text.Json;

namespace Firmament.Core;

public sealed partial class World
{
    private const int Year = Frontier.HoursPerYear;
    private bool SuppressCropRows => false;
    private bool earlier;
    private long earlierMeals, overPot, householdRequests;

    // Called only inside the existing household request, after all higher
    // priorities. Execute the ordinary shared decision or queue the same claim.
    private (Person Person, int? Claim) RequestOrEat(Person person, List<int> requests)
    {
        if (earlier && GranaryMealDecision(person) is { } meal)
        {
            var home = RequiredCamp(person.At);
            long offered = home.Reserve?[0].Food.SpoilsAt ?? home.Pot!.SpoilsAt!.Value;
            int index = GranaryInReach(person.At, stocking: false);
            if (camps[index].Granary!.Stock[0].Food.SpoilsAt < offered)
            {
                earlierMeals++;
                if (home.Reserve == null) overPot++;
                return meal();
            }
        }
        householdRequests++;
        requests.Add(person.Id);
        return (person, null);
    }

    public static void Main(string[] args)
    {
        if (args is ["--check"])
        {
            CheckChoices();
            return;
        }
        if (args is not ["shipped" or "earlier", var number, var span] ||
            !int.TryParse(number, out int seed) || seed < 0 || !int.TryParse(span, out int years) || years is < 1 or > 40)
            throw new ArgumentException("Usage: TimberStudy shipped|earlier SEED YEARS (1..40)");
        var world = new World(seed, true, RuleSets.Parse("frontier-106"), null)
        {
            DecisionWorkers = 1,
            earlier = args[0] == "earlier"
        };
        Console.WriteLine(JsonSerializer.Serialize(world.MeasureFood(years)));
    }

    private static void CheckChoices()
    {
        var w = new World(2326, true, RuleSet.ReclamationExpeditions, null) { DecisionWorkers = 1, tick = 100 };
        var site = w.people[0].At;
        var next = w.frontier!.Neighbors(site).First();
        var resident = w.people[0] with
        {
            Base = new(site, 0, 1), Hunger = Hungry, Thirst = 0, Fatigue = 0, Memory = []
        };
        CampPortion Portion(int hour) => new(0, new(0, hour, hour));
        Granary Bin(int hour) => new(0, 70, new(0, site, 69), [Portion(hour)]);
        var home = new Camp(site, 0, 1, 99, 1, 72) { Reserve = [Portion(90)], Granary = Bin(85) };
        var neighbor = new Camp(next, 0, 1, 99, 1, 72) { Granary = Bin(84) };
        w.camps.Add(home);
        w.camps.Add(neighbor);

        void Check(string name, Camp camp, Person person, Cell? expected, bool harvest = false)
        {
            w.camps[0] = camp;
            w.camps[1] = neighbor;
            w.events.Clear();
            List<int> queue = [];
            long before = w.earlierMeals;
            var choice = w.ChooseMeal(person, queue);
            if (choice.Independent || queue.Count != 0 || w.earlierMeals != before)
                throw new InvalidDataException($"Premature or private claim: {name}.");
            var (fed, _) = choice.Execute();
            if (expected is { } from)
            {
                if (queue.Count != 0 || w.earlierMeals != before + 1 || fed.Hunger >= person.Hunger ||
                    w.camps[0].Reserve != camp.Reserve || w.camps[0].Pot != camp.Pot ||
                    w.events.Single(e => e.Code == Act.GranaryMeal).CampSite != from ||
                    w.RequiredCamp(from).Granary!.Stock.Count != 0)
                    throw new InvalidDataException($"Expected one meal from {from}: {name}.");
            }
            else if (w.earlierMeals != before || w.camps[0].Granary != camp.Granary || w.camps[1] != neighbor ||
                (harvest ? queue.Count != 0 || fed.Goal.Code != Act.Harvested : queue is not [0]))
                throw new InvalidDataException($"Wrong fallback: {name}.");
        }

        Check("shipped", home, resident, null);
        w.earlier = true;
        Check("first bin, not earliest of all bins", home, resident, site);
        Check("adjacent", home with { Granary = null }, resident, next);
        Check("tie, no shopping around", home with { Granary = Bin(90) }, resident, null);
        Check("shelf first", home with { Granary = Bin(91) }, resident, null);
        Check("too tired", home, resident with { Fatigue = Tired }, null);
        Check("sealed pot keeps longer than loose fruit", home with
        {
            Reserve = null, Pot = new(0, site, 71, 72, SealedAt: 82, Portion: Portion(80))
        }, resident, site);
        if (w.overPot != 1) throw new InvalidDataException("Expected one choice over a sealed pot.");
        w.camps.Add(neighbor with { Site = new(Frontier.Longitude(site.X + 2), site.Y) });
        neighbor = neighbor with { Granary = null };
        Check("two steps away", home with { Granary = null }, resident, null);
        Check("harvest first", home with
        {
            Shelter = new(site, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 2), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 3)]),
            Field = new(0, 0, 76, 100, 2) { Portions = 2, TendedAt = 81 }
        }, resident with { Farming = new(1, null, false) { PickFirst = true } }, null, harvest: true);
    }
}
