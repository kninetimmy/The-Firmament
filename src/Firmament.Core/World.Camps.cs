using System.Text.Json.Serialization;

namespace Firmament.Core;

// The observer keeps the founding record. Even a fresh sighting conveys
// neither the builder's identity nor a route to any other site.
public partial record Camp(Cell Site, int BuilderId, int Founded, int LastUsed, int Uses, int DecayHours)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShelterPlot? Shelter { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPortion? Store { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPortion[]? Reserve { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Mandate? Mandate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CouncilTally? Tally { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPole[]? Woodpile { get; init; }

    internal Camp Copy() => this with
    {
        Shelter = Shelter?.Copy(),
        Reserve = Reserve?.ToArray(),
        Woodpile = Woodpile?.ToArray()
    };

    public bool IsRuin(int hour) => hour - LastUsed >= DecayHours;

    internal Camp Use(int hour) => this with { LastUsed = hour, Uses = Uses + 1 };

    internal bool Matches(Camp? other) => other != null && this == other with { Shelter = Shelter } &&
        (Shelter?.Matches(other.Shelter) ?? other.Shelter == null);
}

public partial record CampSight(Cell Site, int Tick, bool Ruins)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Roofed { get; init; }
}

public sealed partial class World
{
    private const int RememberCampHours = 48;
    private readonly List<Camp> camps = [];
    private readonly Dictionary<Cell, int> campIndexes = [];
    private CampSight?[] recentCampSightings = [];

    // A bridge permits a walk over water. It doesn't supply ground for a bed.
    private bool AllowsCamp(Cell site) => !rules.HasDryLandCamps || !Frontier.Water(frontier!.Terrain(site));

    private Person MakeCamp(Person person, bool timber = false, bool river = false)
    {
        var site = person.At;
        var camp = FindCamp(site);
        bool cleared = camp is { Uses: > 0 } && !camp.IsRuin(tick);
        bool roofed = camp?.Shelter?.Covered == true;
        string work = roofed ? "Reused the roofed bed" :
            cleared ? "Reused the cleared bed" : "Cleared stones to the edge of a sleeping place";
        int rest = Math.Min(person.Fatigue - 1, roofed ? 12 : cleared ? 8 : 4);
        string why = river ? "Found food on a river journey." :
            timber ? "Stopped for food on a timber trip." : "Tired after eating far from home.";
        string reason = $"{why} {work} at ({site.X}, {site.Y}). " +
            $"Spent an hour here and recovered {rest} fatigue.";
        var camper = person with { Fatigue = person.Fatigue - 1 - rest };
        if (rules.CanMigrate && person.Goal.PatchId is int patch)
            return ChooseBase(camper, patch, reason);
        return SetGoal(camper, Act.Camped, reason, campSite: site);
    }

    private int RingHours(Cell site) => frontier!.Terrain(site) switch
    {
        'm' or 'f' => 48,
        'd' or 's' => 120,
        _ => 72
    };

    private Camp UseBed(Camp camp, int hour)
    {
        // Clearing a fallen frame starts with a stone ring again.
        if (rules.HasAgingHomes && camp.IsRuin(hour) && camp.DecayHours >= Frontier.HoursPerYear)
            camp = camp with { DecayHours = RingHours(camp.Site) };
        return camp.Use(hour);
    }

    private void UseCamp(Cell site, int personId, int hour, Well? well = null)
    {
        int index = CampIndex(site);
        if (index < 0)
        {
            camps.Add(new(site, personId, hour, hour, well == null ? 1 : 0, RingHours(site))
            {
                Well = well,
                Origin = origins.GetValueOrDefault(site),
                Shelter = rules.HasSharedCamps ? frontier!.Bed(site) : null
            });
            return;
        }
        var camp = camps[index];
        // Digging a well neither clears a bed nor claims the founding of a later settlement.
        if (well != null) camps[index] = camp with { Well = well };
        else if (camp.Uses == 0)
            camps[index] = camp.Use(hour) with
            {
                BuilderId = personId,
                Founded = hour,
                Origin = origins.GetValueOrDefault(site)
            };
        else camps[index] = UseBed(camp, hour);
    }

    private void IndexCamps()
    {
        // Rows append between surveys; a collapsed hole invalidates only the shifted suffix.
        for (int i = campIndexes.Count; i < camps.Count; i++)
            campIndexes.Add(camps[i].Site, i);
    }

    private int CampIndex(Cell site)
    {
        IndexCamps();
        return campIndexes.GetValueOrDefault(site, -1);
    }

    private Camp? FindCamp(Cell site)
    {
        int index = CampIndex(site);
        return index < 0 ? null : camps[index];
    }

    private Camp RequiredCamp(Cell site) =>
        FindCamp(site) ?? throw new InvalidOperationException($"No camp at ({site.X}, {site.Y}).");

    private void VisitCamps()
    {
        foreach (var (index, bed) in campWork)
        {
            var camp = UseBed(camps[index], tick);
            // Keep the frame's deadline even after a storm strips the covering.
            int decay = camp.DecayHours;
            if (rules.HasBranches && bed.Covered)
                decay = rules.HasAgingHomes ? bed.FrameHours : Math.Max(decay, Frontier.HoursPerYear / 4);
            camps[index] = camp with { Shelter = bed, DecayHours = decay };
        }
        campWork.Clear();

        // Commit in person order. Two sleepers on the same ground leave one ring.
        var living = Residents.Living;
        foreach (int id in living)
        {
            var p = people[id];
            if (!UsesCamp(p.Goal.Code) || p.Goal.Since != tick) continue;
            // A stop on a bridge or at the edge of a field leaves no bed.
            if (p.Goal.Code is Act.Camped or Act.TimberStop or Act.Waycamp &&
                (!AllowsCamp(p.At) || rules.HasTownCenters && IsFarmland(p.At))) continue;
            // A newcomer paid on arrival already used the bed's work slot above.
            if (rules.HasTownWork && p.Goal.Code == Act.Adopt && p.Wage != null) continue;
            UseCamp(p.At, p.Id, tick);
            if (p.Goal.Code == Act.Adopt && p.Trek?.March?.Cart is { } load)
            {
                UnloadFoundingCart(p, load);
                people[p.Id] = p with { Trek = null };
            }
        }
        origins.Clear();

        if (camps.Count == 0) return;
        IndexCamps();
        if (recentCampSightings.Length < camps.Count)
            recentCampSightings = new CampSight?[Math.Max(camps.Count, recentCampSightings.Length * 2)];
        else Array.Clear(recentCampSightings);

        var offers = rules.HasTownWork ? WorkOffers() : null;
        int groups = CampSightingGroups ?? CampGroupCount(living.Count, Environment.ProcessorCount);
        if (groups > 1)
            ObserveCampsInParallel(groups, offers);
        else
            ObserveCamps(0, living.Count, events, offers);
    }

    // Short replay fixtures can exercise each partition without changing the process-wide CPU limit.
    internal int? CampSightingGroups { get; init; }

    internal static int CampGroupCount(int residents, int processors) =>
        Math.Clamp(residents / 1024, 1, Math.Min(processors, 8));

    private void ObserveCampsInParallel(int groups, Dictionary<Cell, TownTrade>? offers)
    {
        // Camps and their index are settled. Each group replaces only its own residents.
        int count = Residents.Living.Count;
        var sightings = new List<Incident>[groups];
        Parallel.For(0, groups, group =>
        {
            int start = (int)((long)count * group / groups);
            int end = (int)((long)count * (group + 1) / groups);
            var notices = new List<Incident>();
            ObserveCamps(start, end, notices, offers);
            sightings[group] = notices;
        });

        // Append in resident order, regardless of which group finished first.
        foreach (var notices in sightings) events.AddRange(notices);
    }

    private void ObserveCamps(int start, int end, ICollection<Incident> incidents, Dictionary<Cell, TownTrade>? offers)
    {
        void Notice(Person person, Act kind, string detail, Cell? site = null) =>
            incidents.Add(new(tick, person.Id, kind, detail) { CampSite = site });

        // Carry distant sightings through the sort. Only visible camps get a fresh observation.
        List<(int Index, CampSight? Distant)> candidates = [];
        List<CampSight> memories = [];
        Span<Cell> neighbors = stackalloc Cell[4];
        var living = Residents.Living;
        for (int i = start; i < end; i++)
        {
            ref var p = ref people[living[i]];
            if (rules.HasWellLifecycle) p = ForgetDryWells(p, p.At, incidents);
            candidates.Clear();
            memories.Clear();
            if (campIndexes.TryGetValue(p.At, out int here)) candidates.Add((here, null));
            Valley.FillNeighbors(p.At, Wraps, neighbors);
            foreach (var neighbor in neighbors)
                if (campIndexes.TryGetValue(neighbor, out int adjacent)) candidates.Add((adjacent, null));
            // Reuse the resident's array only if every sighting is distant, still remembered
            // and already in founding order. Even an unchanged visible bed gets a new hour.
            bool unchanged = candidates.Count == 0 && p.Sites is not { Length: 0 };
            foreach (var sight in p.Sites ?? [])
            {
                if (!RememberCamp(p, sight) || p.At.Distance(sight.Site, Wraps) <= 1 ||
                    !campIndexes.TryGetValue(sight.Site, out int remembered))
                {
                    unchanged = false;
                    continue;
                }
                if (unchanged && candidates.Count > 0 && candidates[^1].Index >= remembered) unchanged = false;
                candidates.Add((remembered, sight));
            }
            if (unchanged) continue;

            // Both the sightings and the journal use camp founding order.
            candidates.Sort(static (a, b) => a.Index.CompareTo(b.Index));
            var wells = p.KnownWells;
            foreach (var (index, distant) in candidates)
            {
                if (distant == null)
                {
                    var camp = camps[index];
                    if (camp.Well is { Stage: not Well.Silted } well)
                    {
                        if (wells.IsDefault || !wells.Contains(camp.Site))
                        {
                            wells = wells.IsDefault ? [camp.Site] : wells.Add(camp.Site);
                            Notice(p, Act.FoundWater, $"Saw fresh water in the {WellName(camp.Site)} at ({camp.Site.X}, {camp.Site.Y}).",
                                camp.Site);
                        }
                        if (rules.HasWellLifecycle) p = RememberWaterHole(p, camp.Site, well);
                    }
                    if (camp.Uses == 0) continue;
                    var old = PriorSighting(p, camp.Site);
                    var sight = CurrentCampSighting(index, camp, offers);
                    if (old?.Ruins != sight.Ruins && !(UsesCamp(p.Goal.Code) && p.At == camp.Site))
                    {
                        string place = $"({camp.Site.X}, {camp.Site.Y})";
                        if (sight.Ruins && camp.Debris != null)
                            Notice(p, Act.FoundRuins, $"A fallen frame lies among the stones at {place}.", camp.Site);
                        else if (sight.Ruins)
                            Notice(p, Act.FoundRuins, $"Only a ring of stones at {place}. Who cleared this ground?");
                        else
                            Notice(p, Act.SawCamp, $"A sleeping place edged with stones at {place}.");
                    }
                    if (sight.Roofed && old?.Roofed != true)
                        Notice(p, Act.SawRoof, $"A supported roof covers the bed at ({camp.Site.X}, {camp.Site.Y}).");
                    if (rules.HasFoodTallies && p.Goal.Code == Act.SoughtGranary && old?.FoodTally is { } report &&
                        camp.Granary is not { Stock.Count: > 0 })
                        Notice(p, Act.FoundEmptyBin,
                            $"The tally at {BoatPoint(camp.Site)} showed {Portions(report.Portions)} at hour {report.MarkedAt}. " +
                            "I got here and found nothing to eat.", camp.Site);
                    memories.Add(sight);
                }
                else memories.Add(distant);
            }
            if (memories.Count > 0 || p.Sites != null || wells != p.KnownWells)
                p = p with { Sites = memories.Count == 0 ? null : memories.ToArray(), KnownWells = wells };
        }
    }

    private CampSight CurrentCampSighting(int index, Camp camp, Dictionary<Cell, TownTrade>? offers)
    {
        // The camps and offers are settled for this entire pass. A racing worker
        // may build an equal sighting; the resident's own prior evidence still decides what gets reported.
        ref var slot = ref recentCampSightings[index];
        var sight = Volatile.Read(ref slot);
        if (sight != null) return sight;

        bool ruins = camp.IsRuin(tick);
        bool roofed = camp.Shelter?.Covered == true;
        sight = new(camp.Site, tick, ruins)
        {
            Roofed = roofed,
            FoodTally = !ruins && roofed && camp.Granary is { Stock.Count: > 0 } &&
                camp.Commons?.FoodTally is { } tally && tick < tally.Until ? tally : null,
            Work = offers?.GetValueOrDefault(camp.Site) ?? TownTrade.None
        };
        Volatile.Write(ref slot, sight);
        return sight;
    }

    // Only the current cell and its four neighbors need a prior sighting.
    private static CampSight? PriorSighting(Person p, Cell site)
    {
        foreach (var sight in p.Sites ?? [])
            if (sight.Site == site) return sight;
        return null;
    }

    private bool RememberCamp(Person p, CampSight sight) =>
        rules.HasRememberedTimber && p.Rebuild?.Site == sight.Site ||
        tick - sight.Tick < (rules.HasBranches && sight.Roofed && p.Base?.Site == sight.Site
            ? Frontier.HoursPerYear / 4 : RememberCampHours);

    private void RestoreCampUse(Incident use, Goal previous, CampBase?[] bases)
    {
        if (!rules.HasCamps || use.CampSite is not { } site || !Frontier.Contains(site, Wraps) ||
            Frontier.InVale(site) || people[use.PersonId].Trail?.Contains(site) != true)
            throw new InvalidDataException($"Invalid camp use at hour {use.Tick}.");
        if (use.Code is Act.Camped or Act.Adopt)
        {
            bool meal = previous.Code == Act.Ate || (rules.HasTimberRules && previous.Code == Act.TrailMeal);
            if (!meal || previous.Since != use.Tick - 1 || previous.PatchId is not int patch ||
                patches[patch].Site.Distance(site, Wraps) > 1 || bases[use.PersonId] != null ||
                (use.Code == Act.Adopt && patch != use.PatchId))
                throw new InvalidDataException($"Missing meal before camping at hour {use.Tick}.");
        }
        if (use.Code is not (Act.Camped or Act.Waycamp)) RestoreMigration(use, site, bases);
        if (use.Code == Act.Leave) return;
        UseCamp(site, use.PersonId, use.Tick);
    }

    private void CheckCamps(Snapshot saved)
    {
        if (rules.HasCamps != (saved.Camps != null) || (saved.Camps != null && camps.Count != saved.Camps.Length))
            throw new InvalidDataException("Saved camps disagree with their history.");
        for (int i = 0; i < camps.Count; i++)
        {
            if (!camps[i].Matches(saved.Camps![i]) ||
                camps[i].Store is { } portion && SpoiledAtCamp(camps[i], portion, saved.Tick))
                throw new InvalidDataException("Saved camp or shelter disagrees with its history.");
        }
        foreach (var p in people)
        {
            if (!rules.HasOutposts && !p.KnownWells.IsDefault)
                throw new InvalidDataException($"Unexpected well sightings for {p.Name}.");
            if (p.Sites == null) continue;
            var seen = new HashSet<Cell>();
            if (p.Sites.Length == 0) throw new InvalidDataException($"Empty list of camp sightings for {p.Name}.");
            foreach (var sight in p.Sites)
            {
                if (sight == null || !seen.Add(sight.Site) || (sight.Roofed && !rules.HasSharedCamps) ||
                    camps.Find(c => c.Site == sight.Site) is not { } camp ||
                    sight.Tick < camp.Founded || saved.Tick - sight.Tick is < 0 or >= RememberCampHours ||
                    p.Trail?.Any(c => c.Distance(sight.Site, Wraps) <= 1) != true ||
                    (sight.Tick >= camp.LastUsed && sight.Ruins != camp.IsRuin(sight.Tick)))
                    throw new InvalidDataException($"Invalid camp sighting for {p.Name}.");
            }
        }
    }
}
