namespace Firmament.Core;

public record Ember(int FireId, Cell Destination, int TakenAt)
{
    public long ColdAt => (long)TakenAt + 8;
}

public sealed partial class World
{
    private const string TookEmber = "Took an ember";
    private const string Carrying = "Carrying an ember";
    private const string Kindled = "Lit a fire";
    private const string LostEmber = "Lost an ember";
    private const string Cooled = "Ember cooled";

    // Removing a glowing stick costs the source one hour of fuel. A keeper
    // can't take the last hour, or use a fire just lit by another carrier.
    private Ember? AvailableEmber(Person p, int index, int hour)
    {
        var fire = fires[index];
        var target = p.Base?.Site ?? Residence(p);
        if (p.SawFireAt == null || !Adult(p, hour) || fire.OutAt - hour < 2 ||
            target == FireSite(fire) || p.Trip is { EndedAt: null }) return null;
        return new(index, target, hour);
    }

    private void TakeEmber(Ember ember)
    {
        var fire = fires[ember.FireId];
        fires[ember.FireId] = fire with { OutAt = fire.OutAt - 1 };
    }

    private string Taking(Ember ember)
    {
        var source = FireSite(fires[ember.FireId]);
        var to = ember.Destination;
        return $"Spent an hour lifting a glowing stick at ({source.X}, {source.Y}). " +
            $"One hour less fuel here. I'll try to light a bough at ({to.X}, {to.Y}) before hour {ember.ColdAt}.";
    }

    private static string OnTheWay(Ember ember) =>
        $"Carrying the ember to ({ember.Destination.X}, {ember.Destination.Y}). It will cool at hour {ember.ColdAt}.";

    private static string Cooling(Ember ember) =>
        $"The stick I took at hour {ember.TakenAt} went cold before I could light a bough.";

    private void CoolEmbers()
    {
        foreach (var p in people)
        {
            if (p.Ember is not { } ember || tick < ember.ColdAt) continue;
            Record(p, Cooled, Cooling(ember), null);
            people[p.Id] = p with { Ember = null };
        }
    }

    private Person BringEmber(Person p, Ember ember)
    {
        var target = ember.Destination;
        if ((p.Base?.Site ?? Residence(p)) == target && p.At != target)
        {
            var walk = Valley.Route(terrain, p, target, 0, Wraps)
                ?? throw new InvalidOperationException($"No ember route back for {p.Name}.");
            return SetGoal(p with { At = walk.Step }, Carrying, OnTheWay(ember));
        }
        var (action, reason) = LightBough(p, ember, tick);
        return SetGoal(p with { Ember = null }, action, reason);
    }

    // Only on arrival can the carrier discover an empty woodpile.
    private (string Action, string Reason) LightBough(Person p, Ember ember, int hour, bool restoring = false)
    {
        var site = ember.Destination;
        string place = $"({site.X}, {site.Y})";
        if ((p.Base?.Site ?? Residence(p)) != site)
            return (LostEmber, $"I gave up the bed at {place} and put down the ember.");
        if (fires.Any(f => hour < f.OutAt && FireSite(f) == site))
            return (LostEmber, $"A fire was already burning at {place}. I put down the ember.");
        var hearth = new Hearth(p.PlotId, hour, hour + BurnHours) { CampSite = p.Base?.Site };
        if (AvailableBough(hearth, hour) is not { } bed)
            return (LostEmber, $"No loose bough available at {place}. The ember went out.");
        SpendBough(hearth, bed, hour, restoring);
        fires.Add(hearth);
        return (Kindled, $"The ember from hour {ember.TakenAt} caught on a bough at {place}. " +
            $"{bed.Branches - 1} left for shelter. Enough fuel until hour {hearth.OutAt}.");
    }

    private void RestoreEmber(Incident e, CampBase? residence, int savedHour)
    {
        var p = people[e.PersonId];
        InvalidDataException Error() => new($"Invalid ember record for {p.Name} at hour {e.Tick}.");
        if (p.Ember is not { } ember || e.Tick <= ember.TakenAt ||
            e != new Incident(e.Tick, p.Id, e.Kind, e.Detail)) throw Error();
        if (e.Kind == Cooled)
        {
            if (e.Tick != ember.ColdAt || e.Detail != Cooling(ember)) throw Error();
        }
        else
        {
            if (e.Tick >= ember.ColdAt) throw Error();
            bool returning = (residence?.Site ?? p.Home) == ember.Destination;
            if (e.Kind == Carrying)
            {
                if (!returning || e.Detail != OnTheWay(ember)) throw Error();
                return;
            }
            if (returning && (e.Tick - ember.TakenAt < FireSite(fires[ember.FireId]).Distance(ember.Destination, Wraps) ||
                e.Tick == savedHour && p.At != ember.Destination)) throw Error();
            if ((e.Kind, e.Detail) != LightBough(p with { Base = residence }, ember, e.Tick, restoring: true))
                throw Error();
        }
        people[p.Id] = p with { Ember = null };
    }
}