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
        if (p.LastPotFiredAt is not int practice || CurrentSeason != Season.Winter ||
            p.Fatigue < Tired - 2 || p.Base?.Site != p.At || MealDue(p)) return null;
        int index = LocalWorkCamp(p);
        if (index < 0 || RoofDue(camps[index].Shelter!)) return null;
        var bed = camps[index].Shelter!;
        if (bed.Branches == 0 && !HasSpare(index)) return null;
        return () =>
        {
            var hearth = new Hearth(p.PlotId, tick, tick + BurnHours) { CampSite = p.At };
            string fuel;
            if (bed.Branches > 0)
            {
                SpendBough(hearth, bed, tick, restoring: false);
                fuel = "Used one fallen bough.";
            }
            else
            {
                var pole = RemoveSpare(index);
                fuel = $"Burned the spare pole. {Origin(pole)}";
            }
            fires.Add(hearth);
            string detail = $"I lit shavings by friction to fire a pot at hour {practice}. " +
                $"Tried it again at {BoatPoint(p.At)} for warmth before sleep. {fuel} Enough until hour {hearth.OutAt}.";
            return (FireGoal(p, Act.LitHearth, detail, fires.Count - 1), null);
        };
    }
}
