using System.Buffers;
using System.IO.Compression;
using System.Text.Json;
using Firmament.Core;
using Microsoft.Data.Sqlite;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    private bool compressed;
    private JsonSerializerOptions JournalFormat => format == Facts ? IncidentWriter.Options : format;

    // Archived states use the nonnegative hour just before a new age begins.
    private const int Current = -1;

    private static byte[] StartingConditions(Snapshot state, bool omitLabels = false) =>
        JsonSerializer.SerializeToUtf8Bytes(new Header(state.Rules, state.Seed, state.Tick,
            [state.Patches[0]], state.NewAges, state.PopulationLimit),
            omitLabels ? StartingFacts : null);

    private void WriteBlocks<T>(SqliteTransaction transaction, int hour, T value, bool history)
    {
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = history
            ? "INSERT INTO history VALUES ($hour, $part, $size, $bytes)"
            : "INSERT INTO state_parts VALUES ($hour, $part, $size, $bytes)";
        command.Parameters.AddWithValue("$hour", hour);
        var part = command.Parameters.Add("$part", SqliteType.Integer);
        var size = command.Parameters.Add("$size", SqliteType.Integer);
        var bytes = command.Parameters.Add("$bytes", SqliteType.Blob);
        using var output = new BlockStream((index, block) =>
        {
            // A single checkpoint can take several gigabytes. Recheck during large writes.
            if (index > 0 && index % 16 == 0) RequireStorage();
            part.Value = index;
            size.Value = block.Length;
            bytes.Value = JournalCompression.Pack(block.Span);
            if (command.ExecuteNonQuery() != 1) throw new IOException($"Could not store block {index} at hour {hour}.");
            if (keyed && history) HashHistoryRow(hour, index, block.Length, (byte[])bytes.Value);
        });
        if (value is Snapshot state) SnapshotWriter.Write(output, state, keyed ? StartingFacts : Facts);
        else JsonSerializer.Serialize(output, value, JournalFormat);
        output.Finish();
    }

    private void CheckBlocks<T>(int hour, T expected, bool history, JsonSerializerOptions? options = null)
    {
        using var command = db.CreateCommand();
        command.CommandText = history
            ? "SELECT part, size, length(events), events FROM history WHERE hour = $hour ORDER BY part"
            : "SELECT part, size, length(state), state FROM state_parts WHERE hour = $hour ORDER BY part";
        command.Parameters.AddWithValue("$hour", hour);
        using var reader = command.ExecuteReader();
        using var output = new BlockStream((index, block) =>
        {
            if (!reader.Read() || reader.GetInt64(0) != index || reader.GetInt64(1) != block.Length ||
                reader.GetInt64(2) < 1 || reader.GetInt64(2) > BrotliEncoder.GetMaxCompressedLength(block.Length))
                throw new InvalidDataException($"Invalid block {index} at hour {hour}.");
            var raw = ArrayPool<byte>.Shared.Rent(block.Length);
            try
            {
                JournalCompression.Unpack((byte[])reader[3], raw.AsSpan(0, block.Length));
                if (!block.Span.SequenceEqual(raw.AsSpan(0, block.Length)))
                    throw new InvalidDataException($"Replay disagrees with block {index} at hour {hour}.");
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(raw);
            }
        });
        JsonSerializer.Serialize(output, expected, options ?? Facts);
        output.Finish();
        if (reader.Read()) throw new InvalidDataException($"Extra block at hour {hour}.");
    }

    private void WriteHistory(SqliteTransaction transaction, int tick, IEnumerable<Incident> batch)
    {
        if (compressed) WriteBlocks(transaction, tick, batch, history: true);
        else if (Execute(transaction, "INSERT INTO history VALUES ($hour, $events)",
            ("$hour", tick), ("$events", JsonSerializer.SerializeToUtf8Bytes(batch, JournalFormat))) != 1)
            throw new IOException("Could not commit the hourly journal.");
    }

    private bool MatchesState(int slot, Snapshot expected, byte[] state)
    {
        if (!compressed) return Matches(state, Checkpoint(expected));
        if (keyed && state.AsSpan().SequenceEqual(StartingConditions(expected, omitLabels: true)))
        {
            CheckBlocks(slot, expected with { Events = [] }, history: false, StartingFacts);
            return true;
        }
        foreach (var candidate in keyed ? CheckpointText.StartingStates(expected) : [expected])
        {
            if (!state.AsSpan().SequenceEqual(StartingConditions(candidate))) continue;
            try
            {
                CheckBlocks(slot, candidate with { Events = [] }, history: false);
                return true;
            }
            catch (InvalidDataException) when (keyed)
            {
                // The first patch can be positive while later coordinates need a different minus sign.
            }
        }
        return false;
    }

    private byte[] StoreAge(SqliteTransaction transaction, Snapshot before)
    {
        if (!compressed) return Checkpoint(before);
        WriteBlocks(transaction, before.Tick, before with { Events = [] }, history: false);
        return StartingConditions(before, omitLabels: keyed);
    }
}
