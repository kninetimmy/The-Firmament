using System.Text.Json.Serialization;

namespace Firmament.Core;

[JsonConverter(typeof(JsonStringEnumConverter<WeatherKind>))]
public enum WeatherKind { Clear, Storm, Snow, Hurricane, Wildfire, Impact }

public readonly record struct RegionLife(int Capacity, int Forage, int Goats, int Horses, WeatherKind Weather);
public readonly record struct AnimalSite(Cell Site, bool Horse);
public sealed record Ecology(int RegionSize, int Columns, RegionLife[] Regions, IReadOnlyList<AnimalSite> Taken)
{
    public int Index(Cell site) =>
        (site.Y + Frontier.Radius) / RegionSize * Columns + (site.X + Frontier.Circumference / 2) / RegionSize;

    public RegionLife At(Cell site) => Regions[Index(site)];

    internal bool Grazing(Cell site, bool horse, int hour, int seed)
    {
        var area = At(site);
        int number = horse ? area.Horses : area.Goats;
        if (number == 0 || area.Weather is WeatherKind.Wildfire or WeatherKind.Impact ||
            Taken.Contains(new(site, horse))) return false;
        // Daily grazing locations are independent of who looks for tracks.
        int chance = Math.Min(horse ? 26 : 44, number);
        return Frontier.Sample(seed, site.X, site.Y, 1000 + hour / 24 * 2 + (horse ? 1 : 0)) < chance;
    }

    internal IEnumerable<AnimalSite> Encounters(IEnumerable<Person> people, int hour, int seed)
    {
        foreach (var site in people.Where(p => !p.Dead).Select(p => p.At).Distinct())
        {
            if (Grazing(site, false, hour, seed)) yield return new(site, false);
            if (Grazing(site, true, hour, seed)) yield return new(site, true);
        }
    }
}

// Every region takes the same daily step, even on the far side of the planet.
// Terrain samples set carrying capacity once. The next day's herds depend on
// today's forage, losses, neighbouring herds and the animals people took.
internal sealed class Biosphere
{
    private const int Size = 2048;
    private const int Columns = Frontier.Circumference / Size;
    private const int Rows = Frontier.Radius * 2 / Size;
    private readonly Frontier land;
    private readonly bool[] coast = new bool[Columns * Rows];
    private readonly RegionLife[] regions = new RegionLife[Columns * Rows];
    private readonly (int Goats, int Horses)[] moves = new (int, int)[Columns * Rows];
    private readonly List<AnimalSite> taken = [];
    private readonly Ecology grid;

    public Biosphere(Frontier land)
    {
        this.land = land;
        grid = new(Size, Columns, regions, taken);
        for (int i = 0; i < regions.Length; i++)
        {
            int left = (i % Columns - Columns / 2) * Size;
            int top = (i / Columns - Rows / 2) * Size;
            int capacity = 0;
            for (int y = 0; y < Size; y += Size / 4)
                for (int x = 0; x < Size; x += Size / 4)
                {
                    char terrain = land.Terrain(new(left + x + Size / 8, top + y + Size / 8));
                    if (terrain is 'O' or 'o') coast[i] = true;
                    capacity += terrain switch
                    {
                        'g' or 'm' => 30,
                        'f' or 'p' => 22,
                        'r' or 'h' or 's' => 10,
                        'b' or 'd' => 3,
                        _ => 0
                    };
                }
            regions[i] = new(capacity, capacity, capacity / 3, capacity / 6, WeatherKind.Clear);
        }
    }

    public Ecology Capture() => new(Size, Columns, [.. regions], [.. taken]);

    public bool Matches(Ecology saved) =>
        saved.RegionSize == Size && saved.Columns == Columns && saved.Regions != null && saved.Taken != null &&
        saved.Regions.AsSpan().SequenceEqual(regions) && saved.Taken.SequenceEqual(taken);

    public void Resume(Ecology saved)
    {
        saved.Regions.CopyTo(regions, 0);
        taken.AddRange(saved.Taken);
    }

    public WeatherKind WeatherAt(Cell site) => grid.At(site).Weather;

    public bool CanBrowse(Cell site, int portions)
    {
        var area = grid.At(site);
        return area.Forage >= portions && area.Weather is not (WeatherKind.Wildfire or WeatherKind.Impact);
    }

    public bool Browse(Cell site, int portions)
    {
        if (!CanBrowse(site, portions)) return false;
        ref var area = ref regions[grid.Index(site)];
        area = area with { Forage = area.Forage - portions };
        return true;
    }

    public bool Grazing(Cell site, bool horse, int hour, int seed) => grid.Grazing(site, horse, hour, seed);

    public bool Take(Cell site, bool horse, int hour, int seed)
    {
        if (!Grazing(site, horse, hour, seed)) return false;
        ref var area = ref regions[grid.Index(site)];
        area = horse ? area with { Horses = area.Horses - 1 } : area with { Goats = area.Goats - 1 };
        taken.Add(new(site, horse));
        return true;
    }

    public void Dawn(int day, Season season, bool weather, bool regrowth)
    {
        taken.Clear();
        Array.Clear(moves);
        int impact = weather ? ImpactRegion(day) : -1;
        for (int i = 0; i < regions.Length; i++)
        {
            var old = regions[i];
            var sky = i == impact ? WeatherKind.Impact :
                weather ? Forecast(i, day, season) : WeatherKind.Clear;
            int growth = regrowth ? old.Capacity / (season switch
            {
                Season.Spring => 5,
                Season.Summer => 8,
                Season.Autumn => 10,
                _ => 24
            }) : 0;
            int food = Math.Min(old.Capacity, old.Forage + growth);
            int demand = (old.Goats + 2 * old.Horses + 7) / 8;
            int goats = old.Goats, horses = old.Horses;
            switch (sky)
            {
                case WeatherKind.Storm: food = Math.Min(old.Capacity, food + growth); break;
                case WeatherKind.Snow: demand += (demand + 1) / 2; break;
                case WeatherKind.Hurricane: food /= 2; break;
                case WeatherKind.Wildfire: food /= 4; break;
                case WeatherKind.Impact: food = goats = horses = 0; break;
            }
            if (food < demand)
            {
                goats -= (goats + 7) / 8;
                horses -= (horses + 7) / 8;
            }
            else if (regrowth && day % 7 == 0 && food > old.Capacity / 2)
            {
                // Browsers and grazers share food but need different breeding habitat.
                if (goats >= 2 && goats < old.Capacity / 2) goats += (goats + 5) / 6;
                if (horses >= 2 && horses < old.Capacity / 4) horses += (horses + 7) / 8;
            }
            regions[i] = new(old.Capacity, Math.Max(0, food - demand), goats, horses, sky);
        }

        // Choose from a single post-grazing survey. A migrant cannot cross
        // several regions in one day just because its destination comes later.
        for (int i = 0; i < regions.Length; i++)
        {
            var here = regions[i];
            if (here.Forage * 4 >= here.Capacity || here.Goats + here.Horses == 0) continue;
            int to = i;
            void Consider(int next)
            {
                if (regions[next].Forage > regions[to].Forage) to = next;
            }
            int x = i % Columns;
            Consider(i - x + (x + Columns - 1) % Columns);
            Consider(i - x + (x + 1) % Columns);
            if (i >= Columns) Consider(i - Columns);
            if (i + Columns < regions.Length) Consider(i + Columns);
            if (to == i) continue;
            int g = here.Goats / 6, h = here.Horses / 6;
            moves[i].Goats -= g;
            moves[i].Horses -= h;
            moves[to].Goats += g;
            moves[to].Horses += h;
        }
        for (int i = 0; i < regions.Length; i++)
        {
            var area = regions[i];
            regions[i] = area with { Goats = area.Goats + moves[i].Goats, Horses = area.Horses + moves[i].Horses };
        }
    }

    private WeatherKind Forecast(int index, int day, Season season)
    {
        int roll = land.Sample(index, day, 60);
        if (roll == 0 && coast[index] && season is Season.Summer or Season.Autumn) return WeatherKind.Hurricane;
        if (roll == 1 && season == Season.Summer && regions[index].Capacity > 0) return WeatherKind.Wildfire;
        if (season == Season.Winter && roll < 80) return WeatherKind.Snow;
        return roll < 20 ? WeatherKind.Storm : WeatherKind.Clear;
    }

    // One impact somewhere on the planet per 32,768-day interval (about 1,170 years).
    private int ImpactRegion(int day)
    {
        int interval = (day - 1) / 32768;
        int when = (land.Sample(interval, 0, 61) << 7) | (land.Sample(interval, 0, 62) >> 1);
        if ((day - 1) % 32768 != when) return -1;
        return land.Sample(interval, 0, 63) * Rows / 256 * Columns + land.Sample(interval, 0, 64) * Columns / 256;
    }
}
