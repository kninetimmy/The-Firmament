using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Firmament.Core;

namespace Firmament.Host;

// Format 5 used the machine's minus sign in coordinates. Old databases
// do not record the culture, and a backup may have no checkpoint files.
internal static class CheckpointText
{
    private static readonly Lazy<string[]> Signs = new(() =>
        [.. CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c => c.NumberFormat.NegativeSign).Distinct(StringComparer.Ordinal)]);

    private static string LocalSign => CultureInfo.CurrentCulture.NumberFormat.NegativeSign;

    // The starting state and age archives include patch names. Write the
    // invariant spelling, preserving the original on-screen name in the world.
    internal static Snapshot PatchNames(Snapshot state, string sign = "-")
    {
        string from = LocalSign;
        if (from == sign) return state;
        return state with
        {
            Patches = [.. state.Patches.Select(p => p.Site.X < 0 || p.Site.Y < 0
                ? p with { Name = p.Name.Replace(from, sign, StringComparison.Ordinal) } : p)]
        };
    }

    internal static IEnumerable<Snapshot> StartingStates(Snapshot state)
    {
        yield return PatchNames(state);
        if (!state.Patches.Any(p => p.Site.X < 0 || p.Site.Y < 0)) yield break;
        foreach (string sign in Signs.Value.Prepend(LocalSign).Distinct(StringComparer.Ordinal))
            if (sign != "-") yield return PatchNames(state, sign);
    }

    // Only used for receipt 1. Reproduce the old bytes, including the
    // original wording. A different sign must still match the entire digest.
    internal static bool MatchesOriginal(byte[] digest, Snapshot state, Incident[] recent, int lanes)
    {
        string from = LocalSign;
        var minus = new Regex($@"(?<![\p{{L}}\d]){Regex.Escape(from)}(?=\d)", RegexOptions.CultureInvariant);
        foreach (string sign in Signs.Value)
        {
            if (sign == from) continue;
            var options = new JsonSerializerOptions(KeyframeCodec.Json)
            {
                TypeInfoResolver = KeyframeCodec.Json.TypeInfoResolver!.WithAddedModifier(type =>
                {
                    if (type.Type != typeof(Goal) && type.Type != typeof(Incident) && type.Type != typeof(Patch) &&
                        type.Type != typeof(Encounter) && type.Type != typeof(Caravan)) return;
                    foreach (var property in type.Properties)
                        if (property.PropertyType == typeof(string) && property.Get is { } get)
                            property.Get = obj => get(obj) is string text ? minus.Replace(text, sign) : null;
                })
            };
            if (digest.AsSpan().SequenceEqual(KeyframeCodec.Encode(state, recent, lanes, null, options: options))) return true;
        }
        return false;
    }
}
