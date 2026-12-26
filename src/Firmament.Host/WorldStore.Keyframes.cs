using System.Buffers.Binary;
using System.Security.Cryptography;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

// Save format 5. The hour, its incidents and the clock commit exactly as in
// format 4. The weekly state moves to a keyframe file; the save keeps its receipt.
public sealed partial class WorldStore
{
    private bool keyed;
    internal Keyframes? Keyframes { get; init; }
    private readonly RecentRing ring = new();
    private World.ReplayIndex? points;

    // Running and cached parts of the next seal, so a checkpoint never rereads the journal.
    private IncrementalHash? journalHash;
    private string? agesHash;
    private string? baseHash;

    internal string? KeyframeWarning => keyed ? Keyframes?.Warning : null;
    internal void SeedRecent(long count, IReadOnlyList<Incident> recent) => ring.Seed(count, recent);

    private const string KeyframeTable = """
        CREATE TABLE keyframes (
            hour INTEGER PRIMARY KEY, codec INTEGER NOT NULL, digest BLOB NOT NULL, seal BLOB NOT NULL
        ) STRICT;
        """;

    internal bool IsKeyed()
    {
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return command.ExecuteScalar() is 5L;
    }

    internal IReadOnlyList<Keyframes.Receipt> Receipts()
    {
        using var command = db.CreateCommand();
        command.CommandText = "SELECT hour, codec, digest, seal FROM keyframes ORDER BY hour";
        using var reader = command.ExecuteReader();
        var receipts = new List<Keyframes.Receipt>();
        while (reader.Read())
            receipts.Add(new(reader.GetInt32(0), reader.GetInt32(1), (byte[])reader[2], (byte[])reader[3]));
        return receipts;
    }

    // Keeps the row boundaries and types, like HashRows, but can continue from one hour to the next.
    private void HashHistoryRow(long hour, long part, long size, byte[] events)
    {
        Span<byte> frame = stackalloc byte[3 * sizeof(long) + sizeof(int)];
        BinaryPrimitives.WriteInt64LittleEndian(frame, hour);
        BinaryPrimitives.WriteInt64LittleEndian(frame[8..], part);
        BinaryPrimitives.WriteInt64LittleEndian(frame[16..], size);
        BinaryPrimitives.WriteInt32LittleEndian(frame[24..], events.Length);
        journalHash!.AppendData(frame);
        journalHash.AppendData(events);
    }

    // A recovery that failed partway has already hashed some hours. Never extend that.
    private void RestartJournalHash()
    {
        journalHash?.Dispose();
        journalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    }

    private void HashHistory(long after, long through)
    {
        using var command = db.CreateCommand();
        command.CommandText = "SELECT hour, part, size, events FROM history WHERE hour > $after AND hour <= $through ORDER BY hour, part";
        command.Parameters.AddWithValue("$after", after);
        command.Parameters.AddWithValue("$through", through);
        using var reader = command.ExecuteReader();
        while (reader.Read()) HashHistoryRow(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), (byte[])reader[3]);
    }

    // Each seal covers the receipts before it, so old evidence is protected like old hours.
    private string KeyedHistory(int through, long cursor, bool ages) =>
        HashRows(rows => rows("SELECT id, hour, mode FROM inputs WHERE id <= $end ORDER BY id", cursor)) +
        Convert.ToHexString(journalHash!.GetCurrentHash()) +
        HashRows(rows => rows("SELECT hour, codec, digest FROM keyframes WHERE hour < $end ORDER BY hour", through)) +
        (agesHash ??= !ages ? "" : HashRows(rows =>
        {
            rows("SELECT hour, founded, state, event_count, input_id FROM age_checkpoints WHERE hour < $end ORDER BY hour", through);
            rows("SELECT hour, part, size, state FROM state_parts WHERE hour >= 0 AND hour < $end ORDER BY hour, part", through);
        }));

    // Reads the journal once from founding. Later hours extend the same running hash.
    private string RereadHistory(int through, long cursor, bool ages)
    {
        RestartJournalHash();
        HashHistory(-1, through);
        agesHash = null;
        return KeyedHistory(through, cursor, ages);
    }

    // Replay has now checked every hour. Leave the next seal ready to extend.
    private void CompleteKeyedLoad(World world, bool ages, int? start, string? rebuiltLog)
    {
        if (start == null) RestartJournalHash();
        HashHistory(start ?? -1, hour);
        // Read the stored starting states now. The clock should never wait for them.
        agesHash = baseHash = null;
        CurrentPrefix(ages);
        points = world.History;
        RecoveredTrail = (eventCount, ring.Detach().InOrder());
        if (rebuiltLog != null) Keyframes!.KeepLog(rebuiltLog);
        CacheBytes = Keyframes!.DiskBytes;
    }

    // The starting state kept in the save changes only when an age is founded.
    private string BaseHash() => CheckpointHash([]);

    private JournalPrefix CurrentPrefix(bool ages)
    {
        using var command = db.CreateCommand();
        command.CommandText = "SELECT world_id, input_id FROM checkpoint";
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidDataException("Missing checkpoint.");
        long cursor = reader.GetInt64(1);
        return new(reader.GetString(0), 5, hour, cursor, KeyedHistory(hour, cursor, ages), baseHash ??= BaseHash());
    }

    private void OfferKeyframe(World world)
    {
        var state = world.CaptureKeyframe();
        if (state.Tick != hour || state.IncidentCount != eventCount)
            throw new InvalidOperationException("Only a committed hour can become a checkpoint.");
        points = world.History;
        var (pages, chain) = Archive!.LogPosition();
        if (pages != KeyframeCodec.PagesBefore(eventCount))
        {
            // Never seal a keyframe that names different pages than the log holds.
            Keyframes!.Skipped(hour, $"{pages} journal pages do not line up with {eventCount} incidents.");
            return;
        }
        string source = db.DataSource;
        long others = Archive.DiskBytes + CacheBytes;
        Keyframes!.Offer(new(state, ring.Detach(), CurrentPrefix(state.Level.HasAges), chain, Archive, extra =>
        {
            if (Budget?.Check(source, others + extra) is { Pause: true } status) throw new IOException(status.Message);
        }));
    }

    private void InsertReceipt(SqliteTransaction transaction, Keyframes.Receipt receipt)
    {
        if (Execute(transaction, "INSERT OR REPLACE INTO keyframes VALUES ($hour, $codec, $digest, $seal)",
            ("$hour", receipt.Hour), ("$codec", receipt.Codec), ("$digest", receipt.Digest), ("$seal", receipt.Seal)) != 1)
            throw new IOException("Could not record the checkpoint receipt.");
    }

    private void VerifyReceipt(Keyframes.Receipt receipt, Snapshot state, Incident[] recent, Keyframes.VisitRepairs upgrades)
    {
        int lanes = Keyframes!.Lanes;
        var digest = KeyframeCodec.ReplayDigest(state, recent, lanes);
        var expected = receipt.Codec switch
        {
            1 => KeyframeCodec.OriginalDigest(state, recent, lanes),
            2 => KeyframeCodec.Version2Digest(state, recent, lanes),
            Keyframes.ReceiptVersion => digest,
            _ => throw new InvalidDataException("Unsupported checkpoint receipt.")
        };
        if (!receipt.Digest.AsSpan().SequenceEqual(expected) &&
            (receipt.Codec != 1 || !CheckpointText.MatchesOriginal(receipt.Digest, state, recent, lanes)))
            throw new InvalidDataException($"Replay disagrees with the checkpoint receipt at hour {receipt.Hour}.");

        upgrades.Check(receipt, state, recent, digest);
    }

    // The receipt is already committed. Trouble with old files must not look like a failed save.
    private void Received(Keyframes.Receipt receipt)
    {
        try
        {
            points?.Add(Keyframes!.Point(receipt));
            foreach (int old in Keyframes!.Surplus(Receipts().Select(r => r.Hour)))
            {
                points?.Drop(old);
                Keyframes.Remove(Keyframes.PathFor(old));
            }
            CacheBytes = Keyframes.DiskBytes;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not tidy old checkpoints: {error.Message}");
        }
    }

    // Record outstanding work before a clean stop. With a world, also leave a keyframe at
    // the last hour so the next open has nothing to replay.
    internal void Settle(World? world)
    {
        if (!keyed || hour < 0) return;
        RecordPending();
        if (world != null && !Receipts().Any(r => r.Hour == hour && File.Exists(Keyframes!.PathFor(hour)))) WriteKeyframe(world);
    }

    // Waits for the file, and replaces one from an earlier host version at the same hour.
    internal void WriteKeyframe(World world)
    {
        RecordPending();
        OfferKeyframe(world);
        RecordPending();
    }

    private void RecordPending()
    {
        if (Keyframes!.Take(wait: true) is not { } receipt) return;
        try
        {
            using var transaction = BeginWrite();
            InsertReceipt(transaction, receipt);
            transaction.Commit();
        }
        catch (Exception error) when (error is SqliteException or IOException)
        {
            Keyframes.Skipped(receipt.Hour, error.Message);
            return;
        }
        Received(receipt);
    }
}
