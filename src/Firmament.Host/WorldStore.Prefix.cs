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
        if (hour < 0 || audited.Tick != hour || audited.Events.Count != eventCount)
            throw new InvalidOperationException("Expected the last audited hour.");
        using var command = db.CreateCommand();
        command.CommandText = weekly
            ? "SELECT world_id, input_id, state FROM checkpoint JOIN weekly_state USING (id)"
            : "SELECT world_id, input_id, state FROM checkpoint";
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidDataException("Missing audited checkpoint.");
        var cursor = reader.GetInt64(1);
        return new(reader.GetString(0), weekly ? 3 : format == Facts ? 2 : 1, hour, cursor,
            HistoryHash(hour, cursor, audited.Level.HasAges), CheckpointHash((byte[])reader[2]));
    }

    internal (World World, ClockMode Mode) LoadAfter(ReplayStart start, RecoveryProgress? progress = null) =>
        Verify(null, progress, start);

    private static string CheckpointHash(byte[] state) => Convert.ToHexString(SHA256.HashData(state));

    private string HistoryHash(int through, long cursor, bool ages)
    {
        using var hash = SHA256.Create();
        using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        using var writer = new BinaryWriter(sink);
        Rows("SELECT id, hour, mode FROM inputs WHERE id <= $end ORDER BY id", cursor);
        Rows("SELECT hour, events FROM history WHERE hour <= $end ORDER BY hour", through);
        // An age requested at the cached hour can be a *new* transition.
        if (ages)
            Rows("SELECT hour, founded, state, event_count, input_id FROM age_checkpoints WHERE hour < $end ORDER BY hour", through);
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
