using System.Security.Cryptography;
using Firmament.Core;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    // RecoveryCache authenticates this record together with its snapshot.
    // Both scans run under the same exclusive SQLite lock as their respective loads.
    internal sealed record JournalPrefix(string Identity, long Version, int Hour, long InputId,
        string History, string Checkpoint);

    internal sealed record ReplayStart(World World, JournalPrefix Prefix)
    {
        internal int Advances { get; set; }
    }

    internal JournalPrefix CapturePrefix(Snapshot audited)
    {
        if (hour < 0 || audited.Tick != hour || audited.IncidentCount != eventCount)
            throw new InvalidOperationException("Expected the last audited hour.");
        using var command = db.CreateCommand();
        command.CommandText = weekly
            ? "SELECT world_id, input_id, state FROM checkpoint JOIN weekly_state USING (id)"
            : "SELECT world_id, input_id, state FROM checkpoint";
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidDataException("Missing audited checkpoint.");
        var cursor = reader.GetInt64(1);
        return new(reader.GetString(0), compressed ? 4 : weekly ? 3 : format == Facts ? 2 : 1, hour, cursor,
            HistoryHash(hour, cursor, audited.Level.HasAges), CheckpointHash((byte[])reader[2]));
    }

    internal (World World, ClockMode Mode) LoadAfter(ReplayStart start, RecoveryProgress? progress = null) =>
        Verify(null, progress, start);

    private string CheckpointHash(byte[] state) => compressed
        ? HashRows(rows =>
        {
            rows("SELECT state FROM weekly_state WHERE id = $end", 1);
            rows("SELECT part, size, state FROM state_parts WHERE hour = $end ORDER BY part", Current);
        })
        : Convert.ToHexString(SHA256.HashData(state));

    private string HistoryHash(int through, long cursor, bool ages) => HashRows(rows =>
    {
        rows("SELECT id, hour, mode FROM inputs WHERE id <= $end ORDER BY id", cursor);
        rows(compressed
            ? "SELECT hour, part, size, events FROM history WHERE hour <= $end ORDER BY hour, part"
            : "SELECT hour, events FROM history WHERE hour <= $end ORDER BY hour", through);
        // An age requested at the cached hour can be a *new* transition.
        if (ages)
        {
            rows("SELECT hour, founded, state, event_count, input_id FROM age_checkpoints WHERE hour < $end ORDER BY hour", through);
            if (compressed)
                rows("SELECT hour, part, size, state FROM state_parts WHERE hour >= 0 AND hour < $end ORDER BY hour, part", through);
        }
    });

    private string HashRows(Action<Action<string, long>> write)
    {
        using var hash = SHA256.Create();
        using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        using var writer = new BinaryWriter(sink);
        write(Rows);
        sink.FlushFinalBlock();
        return Convert.ToHexString(hash.Hash!);

        void Rows(string sql, long end)
        {
            using var command = db.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("$end", end);
            using var reader = command.ExecuteReader();
            // Preserve SQL types and row boundaries even if a damaged file lost its STRICT schema.
            while (reader.Read())
            {
                writer.Write(true);
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    switch (reader.GetValue(i))
                    {
                        case long number:
                            writer.Write((byte)1);
                            writer.Write(number);
                            break;
                        case byte[] bytes:
                            writer.Write((byte)2);
                            writer.Write(bytes.Length);
                            writer.Write(bytes);
                            break;
                        default:
                            throw new InvalidDataException("Unexpected value in saved history.");
                    }
                }
            }
            writer.Write(false);
        }
    }
}
