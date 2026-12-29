using System.Text.Json.Serialization;

namespace Firmament.Core;

[JsonConverter(typeof(JsonStringEnumConverter<Corner>))]
public enum Corner { NW, NE, SE, SW }

[JsonConverter(typeof(JsonStringEnumConverter<PartKind>))]
public enum PartKind { Post, Beam, Roof }

public record ShelterPart(PartKind Kind, Corner From, Corner To, int BuilderId, int Tick)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CampPole? Pole { get; init; }
}
public record ShelterLesson(int Tick, int? TeacherId)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Practiced { get; init; }
}

// Corners are inside one sleeping place. A post occupies one corner; a roof
// hangs from a high edge and slopes to the ground on the opposite side.
public record ShelterPlot(Cell Site, Corner[] Forks, int Branches, bool Gathered, ShelterPart[] Parts)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HomePlan? Plan { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dwelling? Dwelling { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ClaimReleasedAt { get; init; }

    internal bool Walled => Dwelling?.Mud != null || Plan?.Enclosed == true;
    internal int RoofHours => Frontier.HoursPerYear * (Dwelling?.Door != null ? 3 : Dwelling?.Brace != null ? 2 : 1);
    internal int WallHours => RoofHours + Frontier.HoursPerYear;
    // A door protects the covering and walls. The brace stays with the frame.
    internal int FrameHours => Frontier.HoursPerYear * (Dwelling?.Brace != null ? 5 : 3);

    // Published plots expose both arrays, so a single element can change in place.
    public bool Covered => Roofed(Forks, Parts);

    // A damaged save can be missing a list or a part. Leave that for Restore to report.
    private static bool Roofed(Corner[]? forks, ShelterPart?[]? parts)
    {
        if (forks == null || parts == null) return false;
        foreach (var roof in parts)
        {
            if (roof is not { Kind: PartKind.Roof } || roof.To != Next(roof.From) ||
                !Supports(forks, parts, roof.From) || !Supports(forks, parts, roof.To)) continue;
            foreach (var beam in parts)
                if (beam is { Kind: PartKind.Beam } && beam.From == roof.From && beam.To == roof.To) return true;
        }
        return false;
    }

    private static Corner Next(Corner c) => (Corner)(((int)c + 1) % 4);

    private static bool Supports(Corner[] forks, ShelterPart?[] parts, Corner corner)
    {
        if (forks.Contains(corner)) return true;
        foreach (var post in parts)
            if (post is { Kind: PartKind.Post } && post.From == corner && post.To == corner) return true;
        return false;
    }

    private bool Supports(Corner corner) => Supports(Forks, Parts, corner);

    private int MissingPosts(Corner from) => (Supports(from) ? 0 : 1) + (Supports(Next(from)) ? 0 : 1);

    // Once the supports are in place the beam and the covering each take one piece.
    internal int PiecesToCover => Covered ? 0 : Parts.Any(p => p.Kind == PartKind.Beam) ? 1 :
        Enum.GetValues<Corner>().Min(MissingPosts) + 2;

    internal ShelterPlot Copy() => this with { Forks = [.. Forks], Parts = [.. Parts] };

    internal bool Matches(ShelterPlot? other) =>
        other?.Forks != null && other.Parts != null && other.Site == Site && other.Plan == Plan && other.Dwelling == Dwelling &&
        other.Branches == Branches && other.Gathered == Gathered && other.ClaimReleasedAt == ClaimReleasedAt &&
        other.Forks.SequenceEqual(Forks) && other.Parts.SequenceEqual(Parts);

    internal bool CanWork => !Covered && (Gathered || Branches != 0);

    internal (ShelterPlot After, Act Action, string Detail)? Work(int builder, int hour,
        bool shared = false, CampPole? pole = null)
    {
        if (pole == null ? !CanWork : Covered) return null;

        // Prefer an edge with the fewest missing supports. Clockwise order breaks ties.
        var from = Enum.GetValues<Corner>().MinBy(MissingPosts);
        var to = Next(from);
        var kind = !Supports(from) || !Supports(to) ? PartKind.Post :
            Parts.Any(p => p.Kind == PartKind.Beam) ? PartKind.Roof : PartKind.Beam;
        string place = !shared ? "Tired at home." : $"At the shared bed ({Site.X}, {Site.Y}).";
        if (!Gathered && pole == null)
            return (this with { Gathered = true, Branches = Branches - 1 }, Act.GatheredWood,
                $"{place} Gathered a fallen bough for a {kind.ToString().ToLowerInvariant()}. " +
                $"{Branches - 1} left here. One hour of work raised fatigue by 2.");

        if (kind == PartKind.Post)
        {
            if (Supports(from)) from = to;
            to = from;
        }
        var part = new ShelterPart(kind, from, to, builder, hour) { Pole = pole };
        var plot = this with { Gathered = false, Parts = [.. Parts, part] };
        var (action, detail) = kind switch
        {
            PartKind.Post => (Act.SetPost, $"No tree fork at {from}. Stood a forked branch there instead."),
            PartKind.Beam => (Act.RaisedBeam, $"Rested a branch across the supports at {from} and {to}."),
            _ => (Act.LaidRoof, $"Leaned a leafy bough on the {from}–{to} beam. The bed is covered.")
        };
        if (shared) detail = $"{place} {detail}";
        if (Branches == 0 && !plot.Covered) detail += " No wood left here. The bed is still open.";
        return (plot, action, detail + " One hour of work raised fatigue by 2.");
    }
}

public sealed partial class World
{
    // Home plots are indexed by person. A shared bed belongs to its camp.
    private ShelterPlot[]? shelters;
    private static bool IsWork(Act kind) => kind is Act.GatheredWood or Act.SetPost or Act.RaisedBeam or Act.LaidRoof;
    private const string Forks = "A fallen limb caught between two tree forks holds leaves above the ground. I could copy that.";
    private const string Example = "Tired at home. " + Forks;

    private Person? StudyShelter(Person person, ShelterPlot bed, bool shared = false)
    {
        string lesson;
        if ((shared || person.Claim != null) && bed.Parts.Any(part => part.Kind == PartKind.Beam))
            lesson = "Spent an hour tracing the old beam to its two supports. I could lay leafy boughs across it.";
        else if (bed.Forks.Length == 2) lesson = shared ? Forks : Example;
        else return null;
        if (shared) lesson = $"At the shared bed ({bed.Site.X}, {bed.Site.Y}). {lesson}";
        return SetGoal(person with { Lesson = new(tick, null) }, Act.Study, lesson, campSite: shared ? bed.Site : null);
    }

    private Person? WorkOnShelter(Person person, ShelterPlot bed)
    {
        if (person.Lesson == null) return StudyShelter(person, bed);
        if (rules.HasReclamation && WeatheredBeam(person, bed) is { } beam) return Dismantle(person, bed, beam);
        if (bed.Work(person.Id, tick) is not { } work) return null;
        shelters![person.PlotId] = work.After;
        if (person.Claim is { } claim && work.Action == Act.LaidRoof &&
            (!rules.HasReclamation || bed.Parts.Any(part => part.Kind == PartKind.Beam && part.Tick < claim.Since)))
            return SetGoal(person with { Fatigue = person.Fatigue + 1 }, Act.Repaired,
                $"Reused the old beam at ({bed.Site.X}, {bed.Site.Y}). {work.Detail}");
        return SetGoal(person with { Fatigue = person.Fatigue + 1 }, work.Action, work.Detail);
    }

    private static string Demonstration(Person teacher, Cell site) =>
        $"Watched {teacher.Name} lean leafy branches on a supported beam at ({site.X}, {site.Y}). I could try that at home.";

    private void WatchRoofing((Person Person, int? Claim)[] plans)
    {
        List<int> nearby = [];
        foreach (int builderId in Residents.Living)
        {
            var builder = plans[builderId].Person;
            // This pass still has both addresses. Settling overseas erases the
            // sailor's claim, so the old plot must keep the date of departure.
            if (builder.Goal.Code == Act.Adopt && rules.HasAgingHomes && builder.Claim == null &&
                people[builderId].Claim is { } old)
                shelters![old.PlotId] = shelters[old.PlotId] with { ClaimReleasedAt = tick };
            if (builder.Goal.Code is not (Act.LaidRoof or Act.Repaired or Act.Renewed) || builder.Goal.Since != tick) continue;
            FindNearby(builder.At, nearby);
            foreach (int id in nearby)
            {
                var witness = plans[id].Person;
                if (!CanLearn(witness, tick) || witness.Lesson != null ||
                    witness.Goal.Code is Act.Resting or Act.Rested or Act.Fed or Act.Gave or Act.Received || UsesCamp(witness.Goal.Code) ||
                    witness.At.Distance(builder.At, Wraps) > 1) continue;

                plans[witness.Id].Person = witness with { Lesson = new(tick, builder.Id) };
                Record(witness, Act.Learn, Demonstration(builder, builder.At), null);
            }
        }
    }

    // Rebuild local stock and every placed part from the journal. Opening a
    // checkpoint does not have to run a second simulation from hour zero.
    private void RestoreShelterWork(Incident e, int last)
    {
        int id = e.PersonId;
        var lesson = people[id].Lesson;
        if (shelters == null || e.Tick <= last || e.PatchId != null || lesson == null || e.CampSite != null ||
            (last == 0 && lesson.Practiced))
            throw new InvalidDataException($"Invalid shelter history at hour {e.Tick}.");

        var bed = shelters[id];
        if (last == 0)
        {
            if (lesson.Tick == e.Tick)
            {
                if (lesson.TeacherId is not int teacher)
                {
                    if (bed.Forks.Length == 2 && e.Code == Act.Study && e.Detail == Example) return;
                }
                else if (teacher >= 0 && teacher < people.Length && teacher != id && e.Code == Act.Learn)
                {
                    bool Watched(ShelterPlot plot) => plot.Parts.Any(p => p.Kind == PartKind.Roof &&
                        p.BuilderId == teacher && p.Tick == e.Tick) && e.Detail == Demonstration(people[teacher], plot.Site);
                    if (Watched(shelters[teacher]) || camps.Any(c => c.Shelter != null && Watched(c.Shelter))) return;
                }
            }
            throw new InvalidDataException($"Invalid shelter lesson for {people[id].Name}.");
        }

        if (bed.Work(id, e.Tick) is not { } work || e.Code != work.Action || e.Detail != work.Detail)
            throw new InvalidDataException($"Invalid shelter work for {people[id].Name} at hour {e.Tick}.");
        shelters[id] = work.After;
    }

    private void CheckShelters(Snapshot saved, int[] lastWork)
    {
        if (saved.Shelters?.Length != shelters?.Length)
            throw new InvalidDataException("Shelter sites do not match the founding group.");
        foreach (var person in people)
        {
            int id = person.Id;
            if ((lastWork[id] > 0) != (person.Lesson != null))
                throw new InvalidDataException($"Missing shelter history for {person.Name}.");
            if (shelters == null) continue;
            if (!shelters[id].Matches(saved.Shelters![id]))
                throw new InvalidDataException($"Saved shelter disagrees with {person.Name}'s work.");
        }
    }
}
