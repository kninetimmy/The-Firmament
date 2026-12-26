using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Firmament.Core;

namespace Firmament.Host;

// Walks and food memories account for most of a mature world. Wherever a list of
// cells or sightings appears in a record, including one added by a later rule,
// the JSON keeps its place and length and the values go here as small differences.
internal sealed class Columns
{
    [ThreadStatic] internal static Columns? Current;

    private byte[] buffer = new byte[1 << 16];
    private int length;
    private ReadOnlyMemory<byte> source;

    internal ReadOnlySpan<byte> Written => buffer.AsSpan(0, length);
    internal void Reset() => length = 0;
    internal void Open(ReadOnlyMemory<byte> bytes) => source = bytes;

    private void Ensure(int more)
    {
        if (buffer.Length - length < more)
            Array.Resize(ref buffer, checked((int)Math.Min(Array.MaxLength, Math.Max(2L * buffer.Length, (long)length + more))));
    }

    // Neighbouring steps take one byte. 255 introduces a longer jump.
    internal int Write(ReadOnlySpan<Cell> cells)
    {
        int start = length;
        int x = 0, y = 0;
        while (!cells.IsEmpty)
        {
            var batch = cells[..Math.Min(cells.Length, 4096)];
            cells = cells[batch.Length..];
            Ensure(batch.Length * 11);
            foreach (var cell in batch)
            {
                int dx = unchecked(cell.X - x), dy = unchecked(cell.Y - y);
                if (dx is >= -7 and <= 7 && dy is >= -7 and <= 7)
                    buffer[length++] = (byte)((dx + 7) * 15 + dy + 7);
                else
                {
                    buffer[length++] = 255;
                    Put(dx);
                    Put(dy);
                }
                (x, y) = (cell.X, cell.Y);
            }
        }
        return start;
    }

    internal int Write(ReadOnlySpan<Sighting> sights)
    {
        int start = length;
        Ensure(checked(sights.Length * 15));
        int previous = 0;
        foreach (var s in sights) Put(unchecked(s.PatchId - Swap(ref previous, s.PatchId)));
        foreach (var s in sights) Put(s.Portions);
        previous = 0;
        foreach (var s in sights) Put(unchecked(s.Tick - Swap(ref previous, s.Tick)));
        return start;
    }

    private static int Swap(ref int held, int next)
    {
        int old = held;
        held = next;
        return old;
    }

    private void Put(int value)
    {
        uint rest = (uint)((value << 1) ^ (value >> 31));
        while (rest >= 128)
        {
            buffer[length++] = (byte)(rest | 128);
            rest >>= 7;
        }
        buffer[length++] = (byte)rest;
    }

    private static int Take(ReadOnlySpan<byte> bytes, ref int at)
    {
        uint value = 0;
        for (int shift = 0; shift < 35; shift += 7)
        {
            if (at >= bytes.Length) throw new InvalidDataException("A keyframe column ends early.");
            byte next = bytes[at++];
            value |= (uint)(next & 127) << shift;
            if (next < 128) return (int)(value >> 1) ^ -(int)(value & 1);
        }
        throw new InvalidDataException("Invalid number in a keyframe column.");
    }

    // Every value takes at least one byte. Refuse an impossible count before allocating for it.
    private ReadOnlySpan<byte> Open(int start, int count, int least)
    {
        if (start < 0 || count < 0 || start > source.Length || (long)count * least > source.Length - start)
            throw new InvalidDataException("Invalid keyframe column range.");
        return source.Span[start..];
    }

    internal Cell[] ReadCells(int start, int count)
    {
        var bytes = Open(start, count, 1);
        var cells = new Cell[count];
        int at = 0, x = 0, y = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            if (at >= bytes.Length) throw new InvalidDataException("A keyframe column ends early.");
            int step = bytes[at++];
            if (step < 225)
            {
                x = unchecked(x + step / 15 - 7);
                y = unchecked(y + step % 15 - 7);
            }
            else if (step == 255)
            {
                x = unchecked(x + Take(bytes, ref at));
                y = unchecked(y + Take(bytes, ref at));
            }
            else throw new InvalidDataException("Invalid step in a keyframe column.");
            cells[i] = new(x, y);
        }
        return cells;
    }

    internal Sighting[] ReadSightings(int start, int count)
    {
        var bytes = Open(start, count, 3);
        var ids = new int[count];
        var portions = new int[count];
        int at = 0, id = 0, tick = 0;
        for (int i = 0; i < count; i++) ids[i] = id = unchecked(id + Take(bytes, ref at));
        for (int i = 0; i < count; i++) portions[i] = Take(bytes, ref at);
        var sights = new Sighting[count];
        for (int i = 0; i < count; i++)
            sights[i] = new(ids[i], portions[i], tick = unchecked(tick + Take(bytes, ref at)));
        return sights;
    }
}

// The reader can visit constructor arguments before other properties, so each
// list records where its values start instead of relying on document order.
internal abstract class ColumnConverter<T> : JsonConverter<T>
{
    public override bool HandleNull => true;
    protected abstract bool Missing(T? value);
    protected abstract (int Start, int Count) Store(Columns columns, T value);
    protected abstract T Load(Columns columns, int start, int count);

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        if (Missing(value))
        {
            writer.WriteNullValue();
            return;
        }
        var (start, count) = Store(Columns.Current!, value);
        writer.WriteStartArray();
        writer.WriteNumberValue(start);
        writer.WriteNumberValue(count);
        writer.WriteEndArray();
    }

    public override T? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return default;
        if (reader.TokenType != JsonTokenType.StartArray || !reader.Read()) throw new JsonException("Expected a column range.");
        int start = reader.GetInt32();
        if (!reader.Read()) throw new JsonException("Expected a column length.");
        int count = reader.GetInt32();
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw new JsonException("Expected the end of a column range.");
        return Load(Columns.Current!, start, count);
    }
}

internal sealed class CellColumn : ColumnConverter<Cell[]>
{
    protected override bool Missing(Cell[]? value) => value == null;
    protected override (int, int) Store(Columns columns, Cell[] value) => (columns.Write(value), value.Length);
    protected override Cell[] Load(Columns columns, int start, int count) => columns.ReadCells(start, count);
}

internal sealed class CellListColumn : ColumnConverter<ImmutableList<Cell>>
{
    protected override bool Missing(ImmutableList<Cell>? value) => value == null;
    protected override (int, int) Store(Columns columns, ImmutableList<Cell> value) => (columns.Write([.. value]), value.Count);
    protected override ImmutableList<Cell> Load(Columns columns, int start, int count) => [.. columns.ReadCells(start, count)];
}

internal sealed class CellArrayColumn : ColumnConverter<ImmutableArray<Cell>>
{
    protected override bool Missing(ImmutableArray<Cell> value) => value.IsDefault;
    protected override (int, int) Store(Columns columns, ImmutableArray<Cell> value) => (columns.Write(value.AsSpan()), value.Length);
    protected override ImmutableArray<Cell> Load(Columns columns, int start, int count) =>
        ImmutableCollectionsMarshal.AsImmutableArray(columns.ReadCells(start, count));
}

internal sealed class SightingColumn : ColumnConverter<Sighting[]>
{
    protected override bool Missing(Sighting[]? value) => value == null;
    protected override (int, int) Store(Columns columns, Sighting[] value) => (columns.Write(value), value.Length);
    protected override Sighting[] Load(Columns columns, int start, int count) => columns.ReadSightings(start, count);
}
