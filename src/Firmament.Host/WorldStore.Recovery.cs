using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    // Write only. The reader regenerates these projections, never invents missing prose.
    private static readonly JsonSerializerOptions Facts = new(JsonSerializerDefaults.Strict)
    {
        IgnoreReadOnlyProperties = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ProjectActions } }
    };

    private static void ProjectActions(JsonTypeInfo type)
    {
        if (type.Type != typeof(Incident) && type.Type != typeof(Goal) && type.Type != typeof(Encounter)) return;
        foreach (var property in type.Properties)
        {
            if (property.Name == nameof(Goal.Code))
            {
                property.CustomConverter = new JsonNumberEnumConverter<Act>();
                property.ShouldSerialize = (_, _) => true;
            }
            else if (property.Name is nameof(Incident.Kind) or nameof(Incident.Detail) or
                nameof(Goal.Action) or nameof(Goal.Reason))
                property.ShouldSerialize = (_, _) => false;
        }
    }

    // Only the starting conditions and recorded founding requests drive replay.
    // All other fields, including the results of each request, must match afterwards.
    private sealed record Header(string Rules, int Seed, int Tick, Patch[] Patches, NewAge[]? NewAges);

    public (World World, ClockMode Mode) Load() => Verify(null);

    internal void UpgradeCopy(string destination)
    {
        if (File.Exists(destination)) throw new IOException("The upgrade destination already exists.");
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            using (var copy = new WorldStore(temporary, create: false)) Verify(copy);
            using (var check = new WorldStore(temporary, create: false)) check.Load();
            // Never publish a partial copy or replace a save created during verification.
            foreach (string suffix in new[] { "-journal", "-wal", "-shm" })
                if (File.Exists(destination + suffix) || File.Exists(temporary + suffix))
                    throw new IOException("Cannot move a save with SQLite sidecars.");
            File.Move(temporary, destination);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private (World World, ClockMode Mode) Verify(WorldStore? copy)
    {
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        format = command.ExecuteScalar() switch
        {
            1L => Json,
            2L => Facts,
            _ => throw new InvalidDataException("Missing or unsupported save format. Expected version 1 or 2.")
        };
        if (copy != null && format != Json)
            throw new InvalidDataException("Only format 1 worlds need an upgrade.");
        command.CommandText = "PRAGMA quick_check";
        if (command.ExecuteScalar() is not "ok")
            throw new InvalidDataException("SQLite integrity check failed.");

        command.CommandText = "SELECT world_id, state, event_count, input_id, id FROM checkpoint";
        string identity;
        byte[] state;
        long cursor;
        long count;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || reader.GetInt64(4) != 1 || !Guid.TryParseExact(reader.GetString(0), "D", out _))
                throw new InvalidDataException("Missing checkpoint or world identity.");
            identity = reader.GetString(0);
            state = (byte[])reader[1];
            count = reader.GetInt64(2);
            cursor = reader.GetInt64(3);
            if (reader.Read() || count < 0 || cursor < 1)
                throw new InvalidDataException("Invalid checkpoint metadata.");
        }
        var header = JsonSerializer.Deserialize<Header>(state) ?? throw new InvalidDataException("Empty checkpoint.");
        var level = RuleSets.Parse(header.Rules);
        if (header.Tick is < 0 or int.MaxValue || header.Seed < 0 || header.Patches is not [not null, ..] ||
            level.HasAges != (header.NewAges != null))
            throw new InvalidDataException("Invalid checkpoint starting conditions.");
        var ages = header.NewAges ?? [];
        if (ages.Any(a => a == null || a.RequestedAt < 0 || a.FoundedAt <= a.RequestedAt || a.FoundedAt > header.Tick))
            throw new InvalidDataException("Invalid founding interval.");

        using var transaction = copy?.BeginWrite();
        copy?.CreateSchema(transaction!, level.HasAges);
        var mode = ClockMode.Paused;
        command.CommandText = "SELECT id, hour, mode FROM inputs ORDER BY id";
        using (var reader = command.ExecuteReader())
        {
            long lastId = 0;
            long lastHour = 0;
            while (reader.Read())
            {
                long tick = reader.GetInt64(1);
                long value = reader.GetInt64(2);
                if (reader.GetInt64(0) != ++lastId || tick < lastHour || tick > header.Tick ||
                    ages.Any(a => tick > a.RequestedAt && tick < a.FoundedAt) ||
                    (lastId == 1 && tick != 0) || value is < 0 or > 2)
                    throw new InvalidDataException($"Invalid clock input {lastId}.");
                mode = (ClockMode)value;
                lastHour = tick;
                copy?.Execute(transaction!, "INSERT INTO inputs VALUES ($id, $hour, $mode)",
                    ("$id", lastId), ("$hour", tick), ("$mode", value));
            }
            if (lastId != cursor) throw new InvalidDataException("Incomplete clock journal.");
        }

        var world = new World(header.Seed, header.Patches[0].RegrowHours != 0, level);
        using var archives = db.CreateCommand();
        archives.CommandText = """
            SELECT hour, founded, state, event_count, input_id,
                (SELECT count(*) FROM inputs WHERE hour <= a.hour)
            FROM age_checkpoints a ORDER BY hour
            """;
        using var archive = level.HasAges ? archives.ExecuteReader() : null;
        int previous = -1;
        int recorded = 0;
        int transition = 0;
        command.CommandText = "SELECT hour, events FROM history ORDER BY hour";
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                if (transition < ages.Length && ages[transition].RequestedAt == previous)
                {
                    var age = ages[transition++];
                    var before = world.Observe();
                    if (archive == null || !archive.Read() || archive.GetInt64(0) != previous ||
                        archive.GetInt64(1) != age.FoundedAt || archive.GetInt64(3) != recorded ||
                        archive.GetInt64(4) != archive.GetInt64(5) ||
                        !Matches((byte[])archive[2], Checkpoint(before)))
                        throw new InvalidDataException($"Invalid pre-founding checkpoint at hour {previous}.");
                    copy?.Execute(transaction!, """
                        INSERT INTO age_checkpoints VALUES ($hour, $founded, $state, $count, $cursor)
                        """, ("$hour", previous), ("$founded", age.FoundedAt), ("$state", copy.Checkpoint(before)),
                        ("$count", recorded), ("$cursor", archive.GetInt64(4)));
                    if (world.BeginNewAge(transition) is { } reason)
                        throw new InvalidDataException($"Invalid founding at hour {previous}: {reason}");
                }
                else if (previous >= 0) world.Advance();

                var (tick, events) = world.ReadJournal();
                if (reader.GetInt64(0) != tick || tick > header.Tick)
                    throw new InvalidDataException($"Unexpected history at hour {tick}.");
                var batch = events.Skip(recorded);
                if (!Matches((byte[])reader[1], JsonSerializer.SerializeToUtf8Bytes(batch, format)))
                    throw new InvalidDataException($"Replay disagrees with the incidents at hour {tick}.");
                copy?.Execute(transaction!, "INSERT INTO history VALUES ($hour, $events)",
                    ("$hour", tick), ("$events", JsonSerializer.SerializeToUtf8Bytes(batch, Facts)));
                previous = tick;
                recorded = events.Count;
            }
        }
        if (transition != ages.Length || archive?.Read() == true || previous != header.Tick || recorded != count)
            throw new InvalidDataException("Incomplete or inconsistent history at the checkpoint.");
        var final = world.Observe();
        if (!Matches(state, Checkpoint(final)))
            throw new InvalidDataException("Checkpoint disagrees with replay.");
        copy?.Execute(transaction!, """
            INSERT INTO checkpoint VALUES (1, $world, $state, $count, $cursor)
            """, ("$world", identity), ("$state", copy.Checkpoint(final)), ("$count", count), ("$cursor", cursor));
        transaction?.Commit();
        hour = previous;
        eventCount = recorded;
        return (world, mode);
    }

    private static bool Matches(byte[] stored, byte[] expected) =>
        stored.AsSpan().SequenceEqual(expected) ||
        JsonElement.DeepEquals(JsonElement.Parse(stored), JsonElement.Parse(expected));
}
