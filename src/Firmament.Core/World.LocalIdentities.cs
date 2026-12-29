namespace Firmament.Core;

public sealed partial class World
{
    // A move can change Home. The original plot and birth hour stay with a
    // person for life. This draw is never a record ID or a relationship key.
    private int DecisionKey(Person p)
    {
        if (!rules.HasLocalIdentities) return p.Id;
        var site = p.BirthHome ?? p.Home;
        return Frontier.SampleNumber(seed, site.X, site.Y, p.BornAt!.Value);
    }

    private string ChildName(Person parent, Cell plot, int hour, int earlier)
    {
        if (rules.HasLocalIdentities)
        {
            string given = Names[frontier!.Sample(plot.X, plot.Y, hour) % Names.Length];
            string family = parent.Name[(parent.Name.LastIndexOf(' ') + 1)..];
            return $"{given} {family}";
        }

        int index = earlier + people.Count(p => p.BornAt > 0 && p.ParentId != null);
        string name = Names[index % Names.Length];
        return index < Names.Length ? name : $"{name} {1 + index / Names.Length}";
    }
}
