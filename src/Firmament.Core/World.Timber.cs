namespace Firmament.Core;

public record Felling(Cell Site, int Tick, int PersonId);

public sealed partial class World
{
    private const string SeekWood = "Seeking timber";
    private const string Discover = "Discovered a wedge";
    private const string Fell = "Cut timber";
    private const string Supply = "Delivered timber";
    private const string TrailMeal = "Ate on the timber trail";
    private readonly List<Felling> fellings = [];
    private readonly Dictionary<Cell, int> lastCut = [];

    private static ShelterPlot Weather(ShelterPlot bed, int hour) =>
        bed.Parts.LastOrDefault() is { Kind: PartKind.Roof } roof && hour - roof.Tick >= Frontier.HoursPerYear
            ? bed with { Parts = bed.Parts[..^1] } : bed;

    private void WeatherRoofs(int hour)
    {
        // The leafy covering lasts a year. The beam and supports stay in place.
        for (int i = 0; i < shelters!.Length; i++) shelters[i] = Weather(shelters[i], hour);
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            var bed = Weather(camp.Shelter!, hour);
            if (bed != camp.Shelter) camps[i] = camp with { Shelter = bed };
        }
    }

    // Only the latest cut controls today's supply. Earlier cuts still belong
    // to the builders who made them, even after a thousand empty years.
    private bool Standing(Cell site, int hour, bool beforeClaims = false) =>
        !lastCut.TryGetValue(site, out int cut) || beforeClaims && cut == hour ||
        hour - cut >= Frontier.TimberRegrowHours(rules, patches[0].RegrowHours != 0);

    private bool TryFell(Cell site, int hour, int id)
    {
        if (!Standing(site, hour)) return false;
        lastCut[site] = hour;
        fellings.Add(new(site, hour, id));
        return true;
    }

    private bool CanCut(Person person, Cell site) =>
        frontier!.HasTimber(site) && (person.WedgeAt != null || frontier.Sample(site.X, site.Y, 32) < 128) &&
        Standing(site, tick, beforeClaims: true);

    private (Person Person, int? Claim)? TimberDecision(Person person, List<(int Id, int Patch)> packers)
    {
        if (person.Lesson == null) return null;
        var bed = person.Base?.Site ?? Residence(person);
        if (person.TimberFrom is { } source)
            return (BringTimber(person, bed, source), null);
        if (person.Base == null && person.Goal.Action == TrailMeal && !Frontier.InVale(person.At))
            return (MakeCamp(person, timber: true), null);

        bool searching = person.Goal.Action is SeekWood or Discover;
        if (!searching)
        {
            if (person.At != bed || person.Fatigue >= Tired || person.Goal.Action is "Resting" or Sleep) return null;
            int index = person.Base == null ? -1 : camps.FindIndex(c => c.Site == bed);
            var plot = person.Base == null ? shelters![person.PlotId] : camps[index].Shelter!;
            if (Frontier.HasSettlements(rules) && SettlementWork(person, plot, index, packers) is { } work)
                return (work, null);
            if (plot.Covered || plot.Gathered || plot.Branches != 0) return null;
            if (Frontier.HasExpeditions(rules) && Adult(person, tick) && person.Provision == null &&
                ChildOf(person.Id, tick) == null)
                return (StartExpedition(person, packers), null);
        }
        else if (!Frontier.InVale(person.At) && person.Base == null && person.Hunger >= Hungry / 2)
        {
            // A real meal, subject to competing claims. Only the winner can
            // consider a base here next hour, with the usual food and water tests.
            var fruit = person.Memory.FirstOrDefault(s => s.Tick == tick && s.Portions > 1 &&
                !Frontier.InVale(patches[s.PatchId].Site));
            if (fruit != null && Valley.ToWater(terrain, person, frontier) is { Distance: <= MaxWaterWalk })
                return (person, fruit.PatchId);
        }

        if (CanCut(person, person.At)) return (CutTimber(person), null);
        if (person.Fatigue >= Tired) return null;
        var step = TimberStep(person);
        if (step == null) return null;
        return (SetGoal(person with { At = step.Value }, SeekWood,
            $"No loose wood left at ({bed.X}, {bed.Y}). I need a straight stem for the shelter."), null);
    }

    private Cell? TimberStep(Person person) =>
        frontier!.Neighbors(person.At).Where(c => CanCut(person, c))
            .Cast<Cell?>().FirstOrDefault() ?? Valley.Explore(terrain, person, frontier);

    private Person CutTimber(Person person)
    {
        if (person.WedgeAt == null)
            return TimberGoal(person with { WedgeAt = tick }, Discover, person.At);
        // A single stem can supply one load. Resolve a tie in stable decision
        // order; the other worker loses this hour, not a second tree.
        if (!TryFell(person.At, tick, person.Id))
            return SetGoal(person, "Missed timber", "Someone else took this stem. Only the stump remains.");
        return TimberGoal(person with { TimberFrom = person.At, Expedition = null }, Fell, person.At);
    }

    private Person BringTimber(Person person, Cell bed, Cell source)
    {
        if (person.At != bed)
        {
            var route = Valley.Route(terrain, person, bed, 0, Wraps)
                ?? throw new InvalidOperationException($"No timber route back for {person.Name}.");
            return SetGoal(person with { At = route.Step }, "Hauling timber",
                $"Carrying one pole from ({source.X}, {source.Y}) to ({bed.X}, {bed.Y}). {Steps(route.Distance)} to go.");
        }
        if (person.Base == null) shelters![person.PlotId] = Stock(shelters[person.PlotId]);
        else
        {
            int index = camps.FindIndex(c => c.Site == bed);
            var camp = camps[index];
            if (campWork.ContainsKey(index))
                return SetGoal(person, "Holding timber", "Someone is working on the bed. I'll keep the pole for now.");
            if (Frontier.HasSettlements(rules) && camp.Shelter!.Covered &&
                (camp.Woodpile?.Length ?? 0) < WoodpileCapacity)
                return StorePole(person, index, source);
            campWork.Add(index, Stock(camp.Shelter!));
        }
        return TimberGoal(person with { TimberFrom = null }, Supply, source);
    }

    // The worker brought this pole to the frame. Do not gather it a second time.
    private static ShelterPlot Stock(ShelterPlot bed) => bed.Gathered || bed.Covered
        ? bed with { Branches = bed.Branches + 1 }
        : bed with { Gathered = true };

    private static string TimberDetail(string action, Cell tree, Cell bed) => action switch
    {
        Discover => $"A stone opened a split in a leaning stem at ({tree.X}, {tree.Y}). I can use it as a wedge.",
        Fell => $"Cut one stem at ({tree.X}, {tree.Y}) with the wedge. A stump remains. I can carry one pole.",
        Supply => $"Added one pole from ({tree.X}, {tree.Y}) to the wood at ({bed.X}, {bed.Y}).",
        _ => throw new InvalidDataException($"Invalid timber action: {action}.")
    };

    private Person TimberGoal(Person person, string action, Cell tree)
    {
        var detail = TimberDetail(action, tree, person.Base?.Site ?? Residence(person));
        events.Add(new Incident(tick, person.Id, action, detail) { Tree = tree });
        return person with { Goal = new(action, detail, tick), Fatigue = Math.Min(100, person.Fatigue + 1) };
    }

    private void RestoreTimber(Incident e, CampBase? camp, int?[] wedges, Cell?[] loads)
    {
        int id = e.PersonId;
        var person = people[id];
        var bed = camp?.Site ?? person.Home;
        InvalidDataException Error() => new($"Invalid timber history for {person.Name} at hour {e.Tick}.");
        if (!Frontier.HasTimberRules(rules) || e.Tree is not { } site || e.PatchId != null || e.CampSite != null ||
            person.Lesson == null || person.Lesson.Tick >= e.Tick || person.Trail?.Contains(site) != true ||
            !frontier!.HasTimber(site) || e.Detail != TimberDetail(e.Kind, site, bed)) throw Error();

        switch (e.Kind)
        {
            case Discover:
                if (wedges[id] != null || frontier.Sample(site.X, site.Y, 32) >= 128 ||
                    !Standing(site, e.Tick, beforeClaims: true)) throw Error();
                wedges[id] = e.Tick;
                break;
            case Fell:
                if (wedges[id] == null || wedges[id] >= e.Tick || loads[id] != null ||
                    !TryFell(site, e.Tick, id)) throw Error();
                loads[id] = site;
                break;
            case Supply:
                if (loads[id] != site || lastCut[site] >= e.Tick) throw Error();
                loads[id] = null;
                if (camp == null) shelters![id] = Stock(shelters![id]);
                else
                {
                    int index = camps.FindIndex(c => c.Site == bed);
                    if (index < 0 || camps[index].IsRuin(e.Tick)) throw Error();
                    var stocked = Stock(camps[index].Shelter!);
                    if (!campWork.TryAdd(index, stocked)) throw Error();
                    camps[index] = camps[index].Use(e.Tick) with { Shelter = stocked };
                }
                break;
        }
    }

    private void CheckTimber(Snapshot saved, int?[] wedges, Cell?[] loads)
    {
        if (Frontier.HasTimberRules(rules) != (saved.Fellings != null) ||
            (saved.Fellings != null && !fellings.SequenceEqual(saved.Fellings)) ||
            people.Any(p => p.WedgeAt != wedges[p.Id] || p.TimberFrom != loads[p.Id]))
            throw new InvalidDataException("Timber, tools or stumps disagree with the journal.");
    }
}
