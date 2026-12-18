namespace Firmament.Core;

public record CampPole(int SupplierId, Cell Tree, int StoredAt);

public sealed partial class World
{
    internal const int WoodpileCapacity = 2;
    private const string StockRun = "Woodpile expedition";
    private const string StoredPole = "Stocked woodpile";
    private const string Renewed = "Renewed camp roof";
    private const string LostPole = "Woodpile lost";
    private const string GavePole = "Shared a pole";
    private const string GotPole = "Received a pole";

    public static bool IsSettlementEvent(Incident e) =>
        e.Kind is StockRun or StoredPole or Renewed or LostPole or GavePole or GotPole || e.Exchange != null ||
        e.Tree != null && e.CampSite != null && IsWork(e.Kind);

    // Only the builder standing at the bed can inspect the stock. Reserve the
    // same work slot as a delivery, a fire or construction on the common frame.
    private Decision? SettlementWork(Person p, ShelterPlot bed, int index, List<(int Id, int Patch)> packers)
    {
        if (index < 0)
        {
            if (bed.Covered || bed.Gathered || bed.Branches != 0 || p.Sites == null) return null;
            foreach (var sight in p.Sites)
            {
                if (sight.Site.Distance(p.At, Wraps) != 1) continue;
                int nearby = camps.FindIndex(c => c.Site == sight.Site);
                if (HasSpare(nearby))
                    return () => (BuildNextDoor(p, bed, sight.Site, RemoveSpare(nearby)), null);
            }
            return null;
        }

        var camp = camps[index];
        if (camp.IsRuin(tick) || campWork.ContainsKey(index)) return null;
        if (camp.Woodpile != null && !bed.Gathered && bed.Parts.Any(part => part.Kind == PartKind.Beam) &&
            (!bed.Covered || tick - bed.Parts[^1].Tick >= Frontier.HoursPerYear - 24))
            return () => (RenewRoof(p, bed, index), null);

        // Take a supply trip after sleeping, while there is still a roof to
        // come back to. The trip can fail like any other search for a stem.
        if (!bed.Covered || (camp.Woodpile?.Length ?? 0) >= WoodpileCapacity ||
            p.Goal.Action != "Rested" || p.Hunger >= Hungry / 2 || !Adult(p, tick) ||
            p.Provision != null || ChildOf(p.Id, tick) != null) return null;
        return () =>
        {
            campWork.Add(index, bed);
            return (StartExpedition(p, packers, stocking: true), null);
        };
    }

    private Person StorePole(Person p, int index, Cell tree)
    {
        var camp = camps[index];
        var pole = new CampPole(p.Id, tree, tick);
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Woodpile = [.. camp.Woodpile ?? [], pole] };
        string detail = $"Left a pole from ({tree.X}, {tree.Y}) at ({p.At.X}, {p.At.Y}). " +
            "Keep one for the shared roof. A neighbor can use the spare.";
        return PoleWork(p with { TimberFrom = null }, StoredPole, detail, camp.Site, pole);
    }

    private string Origin(CampPole pole) =>
        $"{people[pole.SupplierId].Name} brought it from ({pole.Tree.X}, {pole.Tree.Y}) at hour {pole.StoredAt}.";

    private Person RenewRoof(Person p, ShelterPlot bed, int index)
    {
        var camp = camps[index];
        var pile = camp.Woodpile!;
        var pole = pile[0];
        var frame = bed.Covered ? bed with { Parts = bed.Parts[..^1] } : bed;
        var work = frame.Work(p.Id, tick, shared: true, pole: pole)
            ?? throw new InvalidOperationException("Missing shared frame for a replacement roof.");
        campWork.Add(index, work.After);
        camps[index] = camp with { Woodpile = pile.Length == 1 ? null : pile[1..] };
        string when = bed.Covered ? "before the old covering wore out" : "after the old covering failed";
        return PoleWork(p, Renewed,
            $"Used a pole at ({p.At.X}, {p.At.Y}) {when}. Kept the beam. {Origin(pole)}", camp.Site, pole);
    }

    private bool HasSpare(int index)
    {
        var camp = camps[index];
        return !camp.IsRuin(tick) && camp.Woodpile is { Length: > 1 } &&
            camp.Shelter!.Covered && !campWork.ContainsKey(index);
    }

    private CampPole? TakeSpare(int index) => HasSpare(index) ? RemoveSpare(index) : null;

    private CampPole RemoveSpare(int index)
    {
        var camp = camps[index];
        var pile = camp.Woodpile!;
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Woodpile = pile[..^1] };
        return pile[^1];
    }

    private Person BuildNextDoor(Person p, ShelterPlot bed, Cell site, CampPole pole)
    {
        var work = bed.Work(p.Id, tick, pole: pole)
            ?? throw new InvalidOperationException("Cannot use the spare pole at this home.");
        shelters![p.PlotId] = work.After;
        var part = work.After.Parts[^1].Kind.ToString().ToLowerInvariant();
        string detail = $"Used a shared pole from ({site.X}, {site.Y}) for a {part} at " +
            $"({bed.Site.X}, {bed.Site.Y}). {Origin(pole)}";
        return PoleWork(p, work.Action, detail, site, pole);
    }

    private Person PoleWork(Person p, string action, string detail, Cell site, CampPole pole)
    {
        events.Add(new Incident(tick, p.Id, action, detail, null) { CampSite = site, Tree = pole.Tree });
        return p with { Goal = new(action, detail, tick), Fatigue = Math.Min(100, p.Fatigue + 1) };
    }

    private void LoseWoodpile(Camp camp)
    {
        foreach (var pole in camp.Woodpile!)
        {
            string detail = $"The bed at ({camp.Site.X}, {camp.Site.Y}) fell to ruin. Lost one pole. {Origin(pole)}";
            events.Add(new Incident(tick, pole.SupplierId, LostPole, detail, null)
            {
                CampSite = camp.Site,
                Tree = pole.Tree
            });
        }
    }
}
