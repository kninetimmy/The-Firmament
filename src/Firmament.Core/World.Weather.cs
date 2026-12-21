using System.Text.Json.Serialization;

namespace Firmament.Core;

public record Damage(int Tick, WeatherKind Cause, bool RoofLost);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Damage? LastDamage { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public WeatherKind LocalWeather { get; init; }
}

public sealed partial class World
{
    private readonly Biosphere? biosphere;

    private bool Grazing(Cell site, bool horse) => biosphere!.Grazing(site, horse, tick, seed);
    private bool TakeWild(Cell site, bool horse) => biosphere!.Take(site, horse, tick, seed);

    private void AdvanceRegions()
    {
        if (tick % 24 != 0) return;
        biosphere!.Dawn(tick / 24, CurrentSeason!.Value, rules.HasWeather, patches[0].RegrowHours > 0);
        if (!rules.HasWeather) return;

        for (int i = 0; i < shelters!.Length; i++)
        {
            var bed = shelters[i];
            if (bed.Covered && Hit(bed.Site)) shelters[i] = bed with { Parts = bed.Parts[..^1] };
        }
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.IsRuin(tick) || !Hit(camp.Site)) continue;
            var cause = biosphere.WeatherAt(camp.Site);
            var bed = camp.Shelter!;
            if (rules.HasConstruction && bed.Covered) camp = LoseGlass(camp);
            camps[i] = camp with
            {
                LastDamage = new(tick, cause, bed.Covered),
                Shelter = bed.Covered ? bed with { Parts = bed.Parts[..^1] } : bed
            };
            DamageField(i, $"{cause} struck the camp.");
            if (camp.Soil?.Clover is { } clover) LoseClover(i, clover, cause.ToString());
        }
    }

    // The regional event is common; the path of destruction varies by site.
    private bool Hit(Cell site) => biosphere!.WeatherAt(site) switch
    {
        WeatherKind.Hurricane => frontier!.Sample(site.X, site.Y, tick / 24 + 300) < 96,
        WeatherKind.Wildfire => frontier!.Sample(site.X, site.Y, tick / 24 + 400) < 128,
        WeatherKind.Impact => true,
        _ => false
    };

    private Patch WeatherFruit(Patch patch)
    {
        if (patch.Portions == 0 || !Hit(patch.Site)) return patch;
        return patch with { Portions = 0 };
    }

    private Person FeelWeather(Person person, ref List<Incident>? observations)
    {
        var weather = biosphere!.WeatherAt(person.At);
        if (weather == WeatherKind.Clear)
            return person.LocalWeather == weather ? person : person with { LocalWeather = weather };
        bool indoors = UnderCover(person);
        bool insulated = rules.HasTextiles && !indoors && weather == WeatherKind.Snow && person.Cloak is { HoursLeft: > 0 };
        if (person.LocalWeather != weather)
        {
            string effect = indoors ? "I am under cover." : insulated
                ? "My padded cloak keeps me warm. I tire at my usual pace." : "Out here I tire twice as fast.";
            (observations ??= []).Add(new(tick, person.Id, Act.SawWeather,
                $"{weather} at ({person.At.X}, {person.At.Y}). {effect}")
            {
                CampSite = person.Base?.Site == person.At ? person.At : null
            });
        }
        if (insulated) return WearCloak(person, ref observations);
        return person with
        {
            LocalWeather = weather,
            Fatigue = indoors ? person.Fatigue : Math.Min(100, person.Fatigue + 1)
        };
    }

    private bool UnderCover(Person p) =>
        p.At == Residence(p) && shelters![p.PlotId].Covered ||
        p.Base?.Site == p.At && RequiredCamp(p.At).Shelter!.Covered;

    private Decision? ShelterFromWeather(Person p)
    {
        if (p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane) ||
            p.Fatigue >= Tired || p.Goal.Code is Act.Sleep or Act.SleepUnderRoof or Act.Resting ||
            !UnderCover(p)) return null;
        return () => (SetGoal(p, Act.TookShelter, $"{p.LocalWeather} outside. I'll stay under the roof.",
            campSite: p.Base?.Site == p.At ? p.At : null), null);
    }
}
