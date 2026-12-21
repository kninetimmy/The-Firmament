using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record CanalWork(int PersonId, int Tick);
public sealed record Canal(Cell Site, Cell Intake, int GrowerId, CanalWork Dug, CanalWork? Opened = null);
public sealed record Diversion(Canal Canal, int Tick, int Drawn, int Seeped, Cell? Tail, int? TailGrowerId);

public sealed partial record FieldPlot
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Canal? Canal { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Diversion? Diversion { get; init; }
}

public partial record Incident
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Diversion? Diversion { get; init; }
}

public sealed partial class World
{
    private const int CanalHour = 12;

    private static bool IsIrrigationEvent(Act action) => action is >= Act.DugCanal and <= Act.ExhaustedFlow;

    // A shallow cut serves this row only. The next resident can finish the bank
    // after a meal, rest or other work interrupts the first digger.
    private Decision? CanalDecision(Person p, int index, Camp camp, FieldPlot field)
    {
        if (field.Canal?.Opened != null || field.Diversion != null || tick >= field.RipeAt) return null;
        int until = CanalHour - tick % 24;
        if (until <= 0) until += 24;
        if (until >= field.RipeAt - tick || field.Canal == null && until < 2) return null;

        Canal canal;
        Act action;
        string detail;
        if (field.Canal is { } cut)
        {
            canal = cut with { Opened = new(p.Id, tick) };
            action = Act.OpenedCanal;
            detail = $"Spent an hour banking earth across the stream at {BoatPoint(cut.Intake)} to open the canal dug by " +
                $"{people[cut.Dug.PersonId].Name} at hour {cut.Dug.Tick}. The next flow is due at hour {tick + until}.";
        }
        else
        {
            // A trickle has no spare flow. One hour's earthwork cannot span a broad river.
            if (frontier!.Shore(p.At) is not { Code: '~' or 'w' } river ||
                frontier.RiverAt(river.Site) is not { Radius: 1 })
                return null;
            canal = new(p.At, river.Site, field.GrowerId, new(p.Id, tick));
            action = Act.DugCanal;
            detail = $"Spent an hour digging from the row sown at hour {field.SownAt} to the river at " +
                $"{BoatPoint(river.Site)}. The bank still needs opening.";
        }

        return () =>
        {
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Field = field with { Canal = canal } };
            return (FieldAction(p with { Fatigue = p.Fatigue + 1 }, camp, field, action, detail), null);
        };
    }

    // Only excess flow is available to fields. Each bend gets one noon pulse;
    // the uppermost intake draws first, with camp order breaking exact ties.
    private void Irrigate(List<(int Index, Canal Canal)> intakes)
    {
        foreach (var bend in intakes.GroupBy(i => frontier!.RiverAt(i.Canal.Intake)!.Value))
        {
            int left = CurrentSeason == Season.Summer ? 1 : 2;
            Diversion? last = null;
            foreach (var (index, canal) in bend.OrderBy(i => bend.Key.Along(i.Canal.Intake)))
            {
                if (left == 0 && last != null)
                {
                    var head = RequiredCamp(last.Canal.Site);
                    RecordField(people[last.Canal.GrowerId], head, head.Field!, Act.ExhaustedFlow,
                        $"Taking the last measure here left {people[canal.GrowerId].Name}'s canal dry " +
                        $"at {BoatPoint(canal.Site)}. The bank there opened at hour {canal.Opened!.Tick}.");
                    WaterRow(index, last, Act.DryCanal,
                        $"The canal at {BoatPoint(last.Canal.Site)} took the last measure from this bend.");
                    continue;
                }

                int seeped = frontier!.Terrain(canal.Site) == 'b' ? 1 : 0;
                int tail = left > seeped + 1 ? DownstreamField(canal.Site, bend.Key) : -1;
                var lower = tail < 0 ? null : camps[tail];
                int drawn = Math.Min(left, seeped + 1) + (lower == null ? 0 : 1);
                left -= drawn;
                last = new(canal, tick, drawn, seeped, lower?.Site, lower?.Field!.GrowerId);
                string source = $"The canal opened at hour {canal.Opened!.Tick} drew {drawn} " +
                    $"water measure{(drawn == 1 ? "" : "s")} from {BoatPoint(canal.Intake)}. ";
                if (seeped > 0) source += "One soaked into the sand. ";
                if (drawn == seeped)
                {
                    WaterRow(index, last, Act.DryCanal, source + "None reached the row.");
                    continue;
                }

                WaterRow(index, last, Act.Irrigated, source + "One reached this row." +
                    (lower == null ? "" : $" One ran downstream to {BoatPoint(lower.Site)}."));
                if (lower != null)
                    WaterRow(tail, last, Act.ReceivedRunoff, $"One measure reached this row downstream from " +
                        $"the canal at {BoatPoint(canal.Site)}, opened at hour {canal.Opened.Tick}.");
            }
        }
    }

    // Tailwater can cross at most two connected plots along the fall of the bank.
    private int DownstreamField(Cell site, Waterways.Reach reach)
    {
        int dx = reach.To.X - reach.From.X;
        int dy = reach.To.Y - reach.From.Y;
        for (int step = 0; step < 2; step++)
        {
            site = Math.Abs(dx) > Math.Abs(dy)
                ? site with { X = Frontier.Longitude(site.X + Math.Sign(dx)) }
                : site with { Y = site.Y + Math.Sign(dy) };
            if (!Arable(site) || reach.Along(site) > reach.Along(reach.To)) break;
            int index = CampIndex(site);
            if (index < 0 || camps[index].Field is not { } field) continue;
            if (field is { TendedAt: not null, Canal: null, Diversion: null } && tick < field.RipeAt) return index;
            break;
        }
        return -1;
    }

    private void WaterRow(int index, Diversion diversion, Act action, string detail)
    {
        var camp = camps[index];
        var field = camp.Field!;
        bool wet = action != Act.DryCanal;
        field = field with { Diversion = diversion, Yield = field.Yield + (wet ? 1 : 0) };
        camps[index] = camp with { Field = field };
        RecordField(people[field.GrowerId], camp, field, action, detail +
            $" Row sown at hour {field.SownAt}: {(wet ? "one extra portion if it ripens" : "no extra yield")}.");
    }
}
