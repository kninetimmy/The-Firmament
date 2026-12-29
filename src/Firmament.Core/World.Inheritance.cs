namespace Firmament.Core;

// Plot IDs refer to the original bed, not a copy of it in the new resident's name.
public record HomeClaim(int PlotId, int PreviousId, int Since);

public sealed partial class World
{
    // Home stays the anchor for a person's childhood map, family day and lifespan.
    private Cell Residence(Person person) => person.Claim == null ? person.Home : shelters![person.PlotId].Site;

    // A dead person's address can still be someone's home. Frames and unfinished
    // work stay with their plot, where the existing inheritance rules apply.
    private bool AbandonedPlot(Cell site)
    {
        if (CampIndex(site) >= 0 || FruitAt(site) ||
            fires.Any(f => f.OutAt > tick && FireSite(f) == site)) return false;
        for (int id = LastHomeAt(site); id >= 0; id = homeSites.Previous.GetValueOrDefault(id, -1))
        {
            if (!people[id].Dead || shelters![id] is { Gathered: true } or { Parts.Length: > 0 } or
                { Plan.HasEarthwork: true }) return false;
        }
        return !HasBaseOrClaimAt(site);
    }

    public static bool IsHouseholdEvent(Incident e) =>
        e.Code is >= Act.PlannedHome and <= Act.OpenedDoor or Act.Reclaimed or Act.Repaired or
            Act.PrepareForFamily or Act.ReturnForFamily or
            Act.FamilyHour or Act.NoFamilyPlot or Act.VisitFamily || e.Code == Act.Born && e.CampSite != null;

    private IEnumerable<Person> HomeSeekers(Person?[] partners)
    {
        var living = Residents.Living;
        int first = 0;
        if (!rules.HasLocalIdentities)
        {
            // Rotate over the original identities, then skip past any deaths.
            first = living.BinarySearch((int)(((long)seed + tick) % people.Length));
            if (first < 0) first = ~first;
        }
        for (int i = 0; i < living.Count; i++)
        {
            var p = people[living[(first + i) % living.Count]];
            bool grownChild = p.BornAt is > 0 && p.ParentId != null && !Dependent(p, tick);
            bool wakingAdult = rules.HasReclamation && p.Goal.Code == Act.Rested && Adult(p, tick);
            if (rules.HasModularHomes)
            {
                if (shelters![p.PlotId].Plan != null) continue;
                if (CanPlanHome(p, partners) && !shelters[p.PlotId].Covered)
                {
                    yield return p;
                    continue;
                }
            }
            if (!(grownChild || wakingAdult) ||
                p.Claim != null || p.Base != null || p.Provision != null || p.Ember != null || p.TimberFrom != null ||
                p.Goal.Since == tick || !HasSpareHour(p) || partners[p.Id] != null ||
                ChildOf(p.Id, tick) is { Hunger: >= Hungry } || shelters![p.Id].Covered) continue;
            yield return p;
        }
    }

    private void ClaimHomes(Person?[] partners)
    {
        // Each applicant draws priority for this hour. Inserting a distant
        // birth cannot change the relative order of two neighbors.
        var seekers = HomeSeekers(partners);
        if (rules.HasLocalIdentities)
            seekers = seekers.OrderBy(p => Frontier.SampleNumber(seed, DecisionKey(p), tick, 106));

        var plots = shelters!;
        var roster = Residents;
        foreach (var p in seekers)
        {
            // Consent can occupy a later applicant in the already sorted list.
            if (rules.HasModularHomes && people[p.Id].Goal.Since == tick) continue;
            // The deceased keep their plot IDs. Inspect the frame itself at
            // selection time: a later resident may have taken it apart.
            var emptyBeds = roster.FormerResidents ??= roster.Dead.Select(id => people[id])
                .ToLookup(former => plots[former.PlotId].Site);
            if (rules.HasModularHomes && CanPlanHome(p, partners))
            {
                var choice = ChooseHomePlan(p, p.Claim == null ? VacantFrames(p, emptyBeds) : [], partners);
                if (choice != null)
                {
                    StartHome(p, choice);
                    if (choice.Former != null) homeSites.AddClaim(people[p.Id]);
                }
                continue;
            }
            var previous = VacantBed(p, emptyBeds);
            if (previous == null) continue;
            var bed = plots[previous.PlotId];
            string remains = bed.Covered ? "a roof" : "a supported beam";
            string detail = $"The empty bed at ({bed.Site.X}, {bed.Site.Y}) still has {remains}. " +
                "Spent an hour taking up residence here.";
            var claim = new HomeClaim(previous.PlotId, previous.Id, tick);
            people[p.Id] = SetGoal(p with { Claim = claim }, Act.Reclaimed, detail);
            homeSites.AddClaim(people[p.Id]);
        }
    }

    private IEnumerable<Person> VacantFrames(Person p, ILookup<Cell, Person> emptyBeds)
    {
        Span<Cell> reach = stackalloc Cell[5];
        Valley.FillNeighbors(p.At, Wraps, reach);
        reach[4] = p.At;
        List<Person> nearby = [];
        foreach (var site in reach) nearby.AddRange(emptyBeds[site]);
        nearby.Sort((a, b) => a.Id.CompareTo(b.Id));

        foreach (var former in nearby)
        {
            var bed = shelters![former.PlotId];
            if (!bed.Parts.Any(part => part.Kind == PartKind.Beam) &&
                !(rules.HasModularHomes && bed.Plan?.HasEarthwork == true)) continue;
            if (!bed.Covered && shelters[p.Id].Parts.Any(part => part.Kind == PartKind.Beam) ||
                CampIndex(bed.Site) >= 0 ||
                rules.HasReclamation && (fires.Any(f => f.OutAt > tick && FireSite(f) == bed.Site) ||
                    LivingHomeAt(bed.Site)) || HasLaterOccupant(former)) continue;
            yield return former;
        }
    }

    private Person? VacantBed(Person p, ILookup<Cell, Person> emptyBeds)
    {
        Person? best = null;
        foreach (var former in VacantFrames(p, emptyBeds))
        {
            var bed = shelters![former.PlotId];
            if (rules.HasModularHomes && !bed.Parts.Any(part => part.Kind == PartKind.Beam)) continue;
            if (former.Id == p.ParentId || former.Id == p.Caregiver?.PersonId) return former;
            if (best == null || bed.Covered && !shelters[best.PlotId].Covered) best = former;
        }
        return best;
    }
}
