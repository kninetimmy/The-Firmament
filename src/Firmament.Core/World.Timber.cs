namespace Firmament.Core;

public record Felling(Cell Site, int Tick, int PersonId);

public sealed partial class World
{
    private readonly List<Felling> fellings = [];
    private readonly Dictionary<Cell, int> lastCut = [];

    private long nextRoofSurvey;
    private readonly Dictionary<long, List<(int Index, bool Camp)>> roofWear = [];

    private static ShelterPlot Weather(ShelterPlot bed, int hour) =>
        bed.Parts is [.., { Kind: PartKind.Roof } roof] && hour - roof.Tick >= bed.RoofHours
            ? bed with { Parts = bed.Parts[..^1] } : bed;

    private ShelterPlot WearRoof(ShelterPlot bed, int hour, Cell? camp = null)
    {
        var after = Weather(bed, hour);
        if (rules.HasAgingHomes && after != bed)
        {
            var roof = bed.Parts[^1];
            Record(people[roof.BuilderId], Act.RoofDecayed,
                $"The covering laid at hour {roof.Tick} at {BoatPoint(bed.Site)} wore out. The beam still stands.",
                null, camp);
        }
        return after;
    }

    private void WeatherRoofs(int hour)
    {
        // A new covering will last until at least the next survey. Group this
        // year's deadlines in plot order, including camps that could lose glass.
        if (hour >= nextRoofSurvey)
        {
            roofWear.Clear();
            nextRoofSurvey = (long)hour + Frontier.HoursPerYear;
            // A claimant may have died since the last hour with living residents.
            if (rules.HasAgingHomes) indexedHomes = 0;
            void Schedule(ShelterPlot bed, int index, bool camp)
            {
                long due;
                if (bed.Parts is [.., { Kind: PartKind.Roof } roof]) due = (long)roof.Tick + bed.RoofHours;
                else if (rules.HasAgingHomes && !camp) due = VacantHomeDue(index, bed);
                else return;
                if (due >= nextRoofSurvey) return;
                due = Math.Max(hour, due);
                if (!roofWear.TryGetValue(due, out var plots)) roofWear.Add(due, plots = []);
                plots.Add((index, camp));
            }

            for (int i = 0; i < shelters!.Length; i++) Schedule(shelters[i], i, false);
            for (int i = 0; i < camps.Count; i++) Schedule(camps[i].Shelter!, i, true);
        }

        // A storm or an early repair may have removed the scheduled roof.
        if (!roofWear.Remove(hour, out var dueToday)) return;
        foreach (var (i, shared) in dueToday)
        {
            if (!shared)
            {
                var plot = shelters![i];
                shelters[i] = rules.HasAgingHomes && VacantHomeDue(i, plot) <= hour
                    ? AgeVacantHome(plot) : WearRoof(plot, hour);
                continue;
            }
            var camp = camps[i];
            var bed = WearRoof(camp.Shelter!, hour, camp.Site);
            if (bed != camp.Shelter)
            {
                if (rules.HasConstruction) camp = LoseGlass(camp);
                camps[i] = camp with { Shelter = bed };
            }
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

    private bool CanCut(Person person, Cell site, bool beforeClaims = true) =>
        frontier!.HasTimber(site) && (person.WedgeAt != null || frontier.Sample(site.X, site.Y, 32) < 128) &&
        Standing(site, tick, beforeClaims);

    private Choice? TimberDecision(Person person, List<(int Id, int Patch)> packers)
    {
        if (person.Lesson == null) return null;
        var bed = person.Base?.Site ?? Residence(person);
        if (person.TimberFrom is { } source)
            return new(() => (BringTimber(person, bed, source), null), person.At != bed);
        if (person.Base == null && person.Goal.Code == Act.TrailMeal && !Frontier.InVale(person.At))
            return new(() => (MakeCamp(person, timber: true), null), true);

        bool searching = person.Goal.Code is Act.SeekWood or Act.Discover;
        if (!searching)
        {
            if (person.At != bed || person.Fatigue >= Tired || person.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof) return null;
            int index = person.Base == null ? -1 : CampIndex(bed);
            var plot = person.Base == null ? shelters![person.PlotId] : camps[index].Shelter!;
            if (rules.HasSettlements && SettlementWork(person, plot, index, packers) is { } work)
                return new(work);
            if (plot.Covered || plot.Gathered || plot.Branches != 0) return null;
            if (rules.HasExpeditions && Adult(person, tick) && person.Provision == null &&
                ChildOf(person.Id, tick) == null)
                return new(() => (StartExpedition(person, packers), null));
        }
        else if (!Frontier.InVale(person.At) && person.Base == null && person.Hunger >= Hungry / 2)
        {
            // A real meal, subject to competing claims. Only the winner can
            // consider a base here next hour, with the usual food and water tests.
            var fruit = person.Memory.FirstOrDefault(s => s.Tick == tick && s.Portions > 1 &&
                !Frontier.InVale(patches[s.PatchId].Site));
            if (fruit != null && WaterRoute(person) is { Distance: <= MaxWaterWalk })
                return new(() => (person, fruit.PatchId), true);
        }

        if (CanCut(person, person.At)) return new(() => (CutTimber(person), null));
        if (person.Fatigue >= Tired) return null;
        var step = TimberStep(person);
        if (step == null) return null;
        return new(() =>
        {
            var walker = person with { At = step.Value };
            return (KeepsGoal(walker, Act.SeekWood) ? walker : SetGoal(walker, Act.SeekWood,
                $"No loose wood left at ({bed.X}, {bed.Y}). I need a straight stem for the shelter."), null);
        }, true);
    }

    private Cell? TimberStep(Person person) =>
        frontier!.Neighbors(person.At).Where(c => person.AllowsBridgeStep(person.At, c) && CanCut(person, c))
            .Cast<Cell?>().FirstOrDefault() ?? Valley.Explore(terrain, person, frontier);

    private Person CutTimber(Person person)
    {
        if (person.WedgeAt == null)
            return TimberGoal(person with { WedgeAt = tick }, Act.Discover, person.At);
        // A single stem can supply one load. Resolve a tie in stable decision
        // order; the other worker loses this hour, not a second tree.
        if (!TryFell(person.At, tick, person.Id))
            return SetGoal(person, Act.MissedTimber, "Someone else took this stem. Only the stump remains.");
        return TimberGoal(person with { TimberFrom = person.At, Expedition = null }, Act.Fell, person.At);
    }

    private Person BringTimber(Person person, Cell bed, Cell source)
    {
        if (person.At != bed)
        {
            if (Valley.Route(terrain, person, bed, 0, Wraps) is not { } route)
                return EndSearch(person with { TimberFrom = null },
                    $"I don't know a way back to {BoatPoint(bed)}. I left the pole from {BoatPoint(source)} here.");
            var carrier = person with { At = route.Step };
            if (KeepsGoal(carrier, Act.HaulingTimber)) return carrier;
            return SetGoal(carrier, Act.HaulingTimber,
                $"Carrying one pole from ({source.X}, {source.Y}) to ({bed.X}, {bed.Y}). {Steps(route.Distance)} to go.");
        }
        if (person.Base == null) shelters![person.PlotId] = Stock(shelters[person.PlotId]);
        else
        {
            int index = CampIndex(bed);
            var camp = camps[index];
            if (campWork.ContainsKey(index))
                return SetGoal(person, Act.HoldingTimber, "Someone is working on the bed. I'll keep the pole for now.");
            if (rules.HasSettlements && camp.Shelter!.Covered &&
                (camp.Woodpile?.Length ?? 0) < WoodpileCapacity)
                return StorePole(person, index, source);
            campWork.Add(index, Stock(camp.Shelter!));
        }
        return TimberGoal(person with { TimberFrom = null }, Act.Supply, source);
    }

    // The worker brought this pole to the frame. Do not gather it a second time.
    private static ShelterPlot Stock(ShelterPlot bed) => bed.Gathered || bed.Covered
        ? bed with { Branches = bed.Branches + 1 }
        : bed with { Gathered = true };

    private static string TimberDetail(Act action, Cell tree, Cell bed) => action switch
    {
        Act.Discover => $"A stone opened a split in a leaning stem at ({tree.X}, {tree.Y}). I can use it as a wedge.",
        Act.Fell => $"Cut one stem at ({tree.X}, {tree.Y}) with the wedge. A stump remains. I can carry one pole.",
        Act.Supply => $"Added one pole from ({tree.X}, {tree.Y}) to the wood at ({bed.X}, {bed.Y}).",
        _ => throw new InvalidDataException($"Invalid timber action: {action}.")
    };

    private Person TimberGoal(Person person, Act action, Cell tree)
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
        if (!rules.HasTimberRules || e.Tree is not { } site || e.PatchId != null || e.CampSite != null ||
            person.Lesson == null || person.Lesson.Tick >= e.Tick || person.Trail?.Contains(site) != true ||
            !frontier!.HasTimber(site) || e.Detail != TimberDetail(e.Code, site, bed)) throw Error();

        switch (e.Code)
        {
            case Act.Discover:
                if (wedges[id] != null || frontier.Sample(site.X, site.Y, 32) >= 128 ||
                    !Standing(site, e.Tick, beforeClaims: true)) throw Error();
                wedges[id] = e.Tick;
                break;
            case Act.Fell:
                if (wedges[id] == null || wedges[id] >= e.Tick || loads[id] != null ||
                    !TryFell(site, e.Tick, id)) throw Error();
                loads[id] = site;
                break;
            case Act.Supply:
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
        if (rules.HasTimberRules != (saved.Fellings != null) ||
            (saved.Fellings != null && !fellings.SequenceEqual(saved.Fellings)) ||
            people.Any(p => p.WedgeAt != wedges[p.Id] || p.TimberFrom != loads[p.Id]))
            throw new InvalidDataException("Timber, tools or stumps disagree with the journal.");
    }
}
