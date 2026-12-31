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
        Converters = { new CellWriter(), new SightingWriter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ProjectActions } }
    };

    // Format 5 starting states and replay receipts share the same rules for
    // generated labels. A sleeper's seal hour remains part of the decision.
    private static readonly JsonSerializerOptions StartingFacts = new(Facts)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ProjectDecisions } }
    };

    internal static void ProjectDecisions(JsonTypeInfo type)
    {
        if (type.Type == typeof(Caravan) || type.Type == typeof(Patch))
        {
            string label = type.Type == typeof(Caravan) ? nameof(Caravan.Reason) : nameof(Patch.Name);
            type.Properties.Single(p => p.Name == label).ShouldSerialize = (_, _) => false;
        }
        else ProjectActions(type);
    }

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
    private sealed record Header(string Rules, int Seed, int Tick, Patch[] Patches, NewAge[]? NewAges,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PopulationLimit);

    public (World World, ClockMode Mode) Load() => Verify(null);

    internal (World World, ClockMode Mode) Load(RecoveryProgress progress) => Verify(null, progress);

    internal void UpgradeCopy(string destination, bool weekly = false, bool compressed = false)
    {
        if (File.Exists(destination)) throw new IOException("The upgrade destination already exists.");
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            using (var copy = new WorldStore(temporary, create: false) { weekly = weekly || compressed, compressed = compressed, Budget = Budget })
                Verify(copy, new RecoveryProgress(Console.Error, TimeProvider.System));
            using (var verification = new IncidentArchive { Replay = new(diskBudget: Budget?.ReplayBytes ?? ReplayArchive.DefaultDiskBudget) })
            using (var check = new WorldStore(temporary, create: false) { Archive = verification, Budget = Budget })
                check.Load(new RecoveryProgress(Console.Error, TimeProvider.System));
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

    private (World World, ClockMode Mode) Verify(WorldStore? copy, RecoveryProgress? progress = null,
        ReplayStart? start = null)
    {
        RequireStorage();
        progress?.Begin("Checking database");
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        var version = command.ExecuteScalar();
        keyed = version is 5L;
        compressed = version is 4L or 5L;
        weekly = version is 3L or 4L or 5L;
        if (keyed && (Keyframes == null || Archive == null)) throw new InvalidOperationException("Format 5 needs a checkpoint folder.");
        format = version switch
        {
            1L => Json,
            2L or 3L or 4L or 5L => Facts,
            _ => throw new InvalidDataException("Missing or unsupported save format. Expected version 1, 2, 3, 4 or 5.")
        };
        if (copy != null && (compressed || !copy.compressed && (weekly || format == Facts && !copy.weekly)))
            throw new InvalidDataException(keyed ? "This world already uses the newest save format."
                : "Choose a newer format with --weekly-checkpoints or --compressed-save.");
        command.CommandText = "PRAGMA quick_check";
        if (command.ExecuteScalar() is not "ok")
            throw new InvalidDataException("SQLite integrity check failed.");

        progress?.Begin("Reading checkpoint");
        command.CommandText = weekly
            ? "SELECT world_id, state, event_count, input_id, id, hour FROM checkpoint JOIN weekly_state USING (id)"
            : "SELECT world_id, state, event_count, input_id, id FROM checkpoint";
        string identity;
        byte[] state;
        long cursor;
        long count;
        long through;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || reader.GetInt64(4) != 1 || !Guid.TryParseExact(reader.GetString(0), "D", out _))
                throw new InvalidDataException("Missing checkpoint or world identity.");
            identity = reader.GetString(0);
            state = (byte[])reader[1];
            count = reader.GetInt64(2);
            cursor = reader.GetInt64(3);
            through = weekly ? reader.GetInt64(5) : 0;
            if (reader.Read() || count < 0 || cursor < 1)
                throw new InvalidDataException("Invalid checkpoint metadata.");
        }
        var header = JsonSerializer.Deserialize<Header>(state) ?? throw new InvalidDataException("Empty checkpoint.");
        if (!weekly) through = header.Tick;
        if (through < header.Tick || through >= int.MaxValue || !keyed && through / Week != header.Tick / Week)
            throw new InvalidDataException("Checkpoint does not cover the committed week.");
        var level = RuleSets.Parse(header.Rules);
        if (header.Tick is < 0 or int.MaxValue || header.Seed < 0 || header.Patches is not [not null, ..] ||
            level.HasAges != (header.NewAges != null))
            throw new InvalidDataException("Invalid checkpoint starting conditions.");
        World.ValidatePopulationLimit(header.Seed, level, header.PopulationLimit);
        if (compressed)
        {
            command.CommandText = level.HasAges
                ? "SELECT 1 FROM state_parts WHERE hour <> -1 AND hour NOT IN (SELECT hour FROM age_checkpoints) LIMIT 1"
                : "SELECT 1 FROM state_parts WHERE hour <> -1 LIMIT 1";
            if (command.ExecuteScalar() != null) throw new InvalidDataException("Unexpected archived state blocks.");
        }
        var ages = header.NewAges ?? [];
        if (ages.Any(a => a == null || a.RequestedAt < 0 || a.FoundedAt <= a.RequestedAt || a.FoundedAt > header.Tick))
            throw new InvalidDataException("Invalid founding interval.");

        int previous = -1;
        long recorded = 0;
        int transition = 0;
        bool verified = false;
        if (start != null)
        {
            progress?.Begin("Checking previously audited history");
            var prefix = start.Prefix;
            var earlier = start.World.Observe();
            if (prefix.Identity != identity || prefix.Version != (long)version || prefix.Hour != earlier.Tick ||
                prefix.Hour > through || prefix.InputId > cursor || earlier.Level != level || earlier.Seed != header.Seed ||
                earlier.PopulationLimit != header.PopulationLimit ||
                earlier.Patches[0].RegrowHours != header.Patches[0].RegrowHours ||
                !ages.AsSpan().StartsWith(earlier.NewAges ?? []) ||
                prefix.History != (keyed ? RereadHistory(prefix.Hour, prefix.InputId, level.HasAges)
                    : HistoryHash(prefix.Hour, prefix.InputId, level.HasAges)))
                throw new InvalidDataException("Saved history no longer extends the audited world.");
            // A weekly checkpoint may predate the cached hour. Only the exact
            // previously audited checkpoint can be skipped; compare newer ones below.
            if (header.Tick <= earlier.Tick)
            {
                if (prefix.Checkpoint != CheckpointHash(state))
                    throw new InvalidDataException("The earlier checkpoint changed.");
                verified = true;
            }
            previous = earlier.Tick;
            recorded = earlier.IncidentCount;
            transition = earlier.NewAges?.Length ?? 0;
        }

        progress?.Begin("Checking clock inputs");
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
                if (reader.GetInt64(0) != ++lastId || tick < lastHour || tick > through ||
                    (start != null && lastId > start.Prefix.InputId && tick < start.Prefix.Hour) ||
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

        progress?.Replay(header.Tick, (int)through, start?.Prefix.Hour);
        var world = start?.World ?? new World(header.Seed, header.Patches[0].RegrowHours != 0, level, header.PopulationLimit);
        Archive?.Bind(world.History, RequireStorage);
        var receipts = new Dictionary<int, Keyframes.Receipt>();
        using var upgrades = keyed ? new Keyframes.VisitRepairs(Keyframes!, RequireStorage) : null;
        string? rebuiltLog = null;
        if (keyed)
        {
            world.History!.HostKeepsPoints = true;
            foreach (var receipt in Receipts())
            {
                if (receipt.Hour > through) throw new InvalidDataException("A checkpoint receipt is newer than the save.");
                // The seal on the starting keyframe covers the receipts before it.
                if ((Keyframes.NeedsUpgrade(receipt) || receipt.Codec == Keyframes.ReceiptVersion) &&
                    (start == null || receipt.Hour > start.Prefix.Hour))
                    receipts.Add(receipt.Hour, receipt);
            }
            if (start == null)
            {
                rebuiltLog = Keyframes!.BeginLog(Archive!);
                ring.Seed(0, []);
            }
        }
        using var archives = db.CreateCommand();
        archives.CommandText = """
            SELECT hour, founded, state, event_count, input_id,
                (SELECT count(*) FROM inputs WHERE hour <= a.hour)
            FROM age_checkpoints a WHERE $after IS NULL OR hour >= $after ORDER BY hour
            """;
        archives.Parameters.AddWithValue("$after", (object?)start?.Prefix.Hour ?? DBNull.Value);
        using var archive = level.HasAges ? archives.ExecuteReader() : null;
        command.CommandText = compressed
            ? "SELECT DISTINCT hour FROM history WHERE $after IS NULL OR hour > $after ORDER BY hour"
            : start == null ? "SELECT hour, events FROM history ORDER BY hour"
            : "SELECT hour, events FROM history WHERE hour > $after ORDER BY hour";
        if (start != null || compressed) command.Parameters.AddWithValue("$after", (object?)start?.Prefix.Hour ?? DBNull.Value);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                Snapshot? captured = null;
                if (transition < ages.Length && ages[transition].RequestedAt == previous)
                {
                    var age = ages[transition++];
                    var before = world.Observe();
                    if (archive == null || !archive.Read() || archive.GetInt64(0) != previous ||
                        archive.GetInt64(1) != age.FoundedAt || archive.GetInt64(3) != recorded ||
                        archive.GetInt64(4) != archive.GetInt64(5) ||
                        !MatchesState(previous, before, (byte[])archive[2]))
                        throw new InvalidDataException($"Invalid pre-founding checkpoint at hour {previous}.");
                    copy?.Execute(transaction!, """
                        INSERT INTO age_checkpoints VALUES ($hour, $founded, $state, $count, $cursor)
                        """, ("$hour", previous), ("$founded", age.FoundedAt), ("$state", copy.StoreAge(transaction!, before)),
                        ("$count", recorded), ("$cursor", archive.GetInt64(4)));
                    if (world.BeginNewAge(transition) is { } reason)
                        throw new InvalidDataException($"Invalid founding at hour {previous}: {reason}");
                }
                else if (previous >= 0)
                {
                    progress?.Advancing.Start();
                    captured = world.AdvanceHour();
                    if (start != null) start.Advances++;
                    progress?.Advancing.Stop();
                }

                if (previous % Week == 0)
                {
                    RequireStorage();
                    copy?.RequireStorage();
                }
                progress?.Matching.Start();
                if (keyed) world.VisitSince(recorded, ring.Add);
                Archive?.Trim(world);
                var (tick, events) = world.ReadJournal();
                if (reader.GetInt64(0) != tick || tick > through)
                    throw new InvalidDataException($"Unexpected history at hour {tick}.");
                var batch = PagedJournal.Since(events, recorded);
                if (compressed) CheckBlocks(tick, batch, history: true);
                else if (!Matches((byte[])reader[1], JsonSerializer.SerializeToUtf8Bytes(batch, format)))
                    throw new InvalidDataException($"Replay disagrees with the incidents at hour {tick}.");
                if (receipts.Remove(tick, out var receipt))
                    VerifyReceipt(receipt, world.CaptureKeyframe(), ring.Detach().InOrder(), upgrades!);
                progress?.Matching.Stop();
                if (tick == header.Tick)
                {
                    progress?.Begin("Checking checkpoint against replay");
                    if (!MatchesState(Current, captured ?? world.Observe(), state))
                        throw new InvalidDataException("Checkpoint disagrees with replay.");
                    verified = true;
                }
                copy?.WriteHistory(transaction!, tick, batch);
                previous = tick;
                recorded = PagedJournal.LengthOf(events);
                progress?.Checked(tick);
                if (tick == header.Tick && tick < through)
                    progress?.Begin("Replaying hours after checkpoint");
            }
        }
        progress?.Begin("Checking journal totals and archives");
        if (receipts.Count > 0) throw new InvalidDataException("A checkpoint receipt has no recorded hour.");
        if (!verified || transition != ages.Length || archive?.Read() == true || previous != through || recorded != count)
            throw new InvalidDataException("Incomplete or inconsistent history at the checkpoint.");
        copy?.InsertCheckpoint(transaction!, identity, previous, count, cursor, world.Observe());
        transaction?.Commit();
        if (weekly)
        {
            var final = world.Observe();
            extinct = final.ExtinctAt == null ? null : final;
        }
        hour = previous;
        eventCount = recorded;
        if (keyed) CompleteKeyedLoad(world, level.HasAges, start?.Prefix.Hour, rebuiltLog);
        if (upgrades?.Receipts.Count > 0)
        {
            using var upgrade = BeginWrite();
            foreach (var receipt in upgrades.Receipts) InsertReceipt(upgrade, receipt);
            upgrade.Commit();
            upgrades.Publish();
            CacheBytes = Keyframes!.DiskBytes;
        }
        progress?.Complete(previous);
        return (world, mode);
    }

    private static bool Matches(byte[] stored, byte[] expected) =>
        stored.AsSpan().SequenceEqual(expected) ||
        JsonElement.DeepEquals(JsonElement.Parse(stored), JsonElement.Parse(expected));
}
