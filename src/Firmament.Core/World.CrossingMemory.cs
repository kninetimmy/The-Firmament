using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record FailedPassage(Cell Launch, int Heading, int ReturnedAt);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableList<FailedPassage>? FailedPassages { get; init; }
}

public sealed partial class World
{
    // Measure the year from the return, not from provisioning: the
    // crossing itself can take longer than a season.
    private Person RememberFailedPassage(Person sailor, SeaCrossing ship)
    {
        var recent = (sailor.FailedPassages ?? []).RemoveAll(f => tick - f.ReturnedAt >= Frontier.HoursPerYear);
        return sailor with { FailedPassages = recent.Add(new(ship.Launch, ship.Heading, tick)) };
    }

    private bool AvoidsPassage(Person sailor, Cell launch, int heading) =>
        sailor.FailedPassages?.Exists(f => f.Launch == launch && f.Heading == heading &&
            tick - f.ReturnedAt < Frontier.HoursPerYear) == true;

    private static void ValidateCrossingMemory(Person sailor, Snapshot state)
    {
        if (sailor.FailedPassages is not { } failures) return;
        InvalidDataException Error() => new($"Invalid crossing memory for {sailor.Name} at hour {state.Tick}.");
        if (!state.Level.HasCrossingMemory || failures.Count == 0) throw Error();
        HashSet<(Cell, int)> routes = [];
        int previous = 0;
        foreach (var f in failures)
        {
            if (f == null || f.ReturnedAt <= previous || f.ReturnedAt > state.Tick ||
                !Adult(sailor, f.ReturnedAt) || sailor.Dead && f.ReturnedAt >= sailor.Goal.Since ||
                !Frontier.Contains(f.Launch, state.Wraps) || f.Heading is < 0 or > 3 ||
                !Frontier.Contains(Valley.Neighbors(f.Launch, state.Wraps)[f.Heading], state.Wraps) ||
                !routes.Add((f.Launch, f.Heading))) throw Error();
            previous = f.ReturnedAt;
        }
        if (previous - failures[0].ReturnedAt >= Frontier.HoursPerYear) throw Error();
    }
}
