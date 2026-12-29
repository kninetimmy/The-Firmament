namespace Firmament.Core;

public sealed partial class World
{
    private bool WarmBed(Cell site)
    {
        for (int i = firstWarm; i < fires.Count; i++)
        {
            var fire = fires[i];
            if (fire.LitAt < tick && tick < fire.OutAt && FireSite(fire) == site) return true;
        }
        return false;
    }

    // A potter can repeat the friction lighting used at the pit. Keep the
    // roof's last pole and don't start a fire until somebody needs warmth.
    private Decision? WinterHearth(Person p)
    {
        if (p.LastPotFiredAt == null && p.FiringLesson == null || CurrentSeason != Season.Winter ||
            p.Fatigue < Tired - 2 || p.Base?.Site != p.At || MealDue(p)) return null;
        int index = LocalWorkCamp(p);
        if (index < 0 || RoofDue(camps[index].Shelter!)) return null;
        var bed = camps[index].Shelter!;
        if (bed.Branches == 0 && !HasSpare(index)) return null;
        return () =>
        {
            var hearth = new Hearth(p.PlotId, tick, tick + BurnHours) { CampSite = p.At };
            string fuel;
            Cell? tree = null;
            if (bed.Branches > 0)
            {
                SpendBough(hearth, bed, tick, restoring: false);
                fuel = "Used one fallen bough.";
            }
            else
            {
                var pole = RemoveSpare(index);
                tree = pole.Tree;
                fuel = $"Burned the spare pole. {Origin(pole)}";
            }
            fires.Add(hearth);
            string source = p.LastPotFiredAt is int practice
                ? $"I lit shavings by friction to fire a pot at hour {practice}."
                : $"{people[p.FiringLesson!.TeacherId].Name} showed me how to light shavings at hour {p.FiringLesson.Tick}.";
            string detail = $"{source} " +
                $"Tried it again at {BoatPoint(p.At)} for warmth before sleep. {fuel} Enough until hour {hearth.OutAt}.";
            events.Add(FireRecord(p, Act.LitHearth, detail, fires.Count - 1) with { CampSite = p.At, Tree = tree });
            return (p with { Goal = new(Act.LitHearth, detail, tick) }, null);
        };
    }
}
