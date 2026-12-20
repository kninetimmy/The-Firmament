using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CheckpointsAndEventsKeepTheOriginalCellBytes(int version)
    {
        var state = new World(rules: RuleSet.Boats).Observe();
        var edge = new Cell(int.MinValue, int.MaxValue);
        state.People[0] = state.People[0] with
        {
            Trail = [new(0, -1), edge],
            Voyage = new(0, [edge], WaterFrom: new Cell(int.MaxValue, int.MinValue), FishFrom: null)
        };
        state = state with { Events = [state.Events[0] with { RiverStep = edge }, state.Events[1]] };
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(state, ClockMode.Paused, legacy: version == 1, weekly: version == 3);

        var original = new JsonSerializerOptions(JsonSerializerDefaults.Strict) { IgnoreReadOnlyProperties = true };
        if (version != 1)
            original.TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OriginalActionProjection } };
        Assert.Equal((long)version, Scalar(FileName, "PRAGMA user_version"));
        var checkpoint = version == 3 ? "SELECT state FROM weekly_state" : "SELECT state FROM checkpoint";
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(state with { Events = [] }, original),
            (byte[])Scalar(FileName, checkpoint));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(state.Events, original),
            (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 0"));
    }

    // Keep the pre-converter save contract independent of the writer under test.
    private static void OriginalActionProjection(JsonTypeInfo type)
    {
        if (type.Type != typeof(Incident) && type.Type != typeof(Goal) && type.Type != typeof(Encounter)) return;
        foreach (var property in type.Properties)
        {
            if (property.Name == "Code")
            {
                property.CustomConverter = new JsonNumberEnumConverter<Act>();
                property.ShouldSerialize = (_, _) => true;
            }
            else if (property.Name is "Kind" or "Detail" or "Action" or "Reason")
                property.ShouldSerialize = (_, _) => false;
        }
    }
}
