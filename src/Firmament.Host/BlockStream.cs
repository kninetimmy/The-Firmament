using System.Buffers;
using System.IO.Compression;

namespace Firmament.Host;

// One JSON value can span many SQLite rows. The last row can be short.
// Serialization and replay use the same boundaries regardless of write sizes.
internal sealed class BlockStream(Action<int, ReadOnlyMemory<byte>> consume) : Stream
{
    internal const int BlockSize = 4 << 20;
    private readonly byte[] buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
    private bool disposed;
    private int used;
    private int index;

    public override void Write(byte[] source, int offset, int count) => Write(source.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> source)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        while (!source.IsEmpty)
        {
            int count = Math.Min(BlockSize - used, source.Length);
            source[..count].CopyTo(buffer.AsSpan(used));
            source = source[count..];
            used += count;
            if (used == BlockSize) Emit();
        }
    }

    private void Emit()
    {
        consume(index++, buffer.AsMemory(0, used));
        used = 0;
    }

    public void Finish()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (used > 0) Emit();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            ArrayPool<byte>.Shared.Return(buffer);
        }
        base.Dispose(disposing);
    }

    public override bool CanWrite => true;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}

internal static class JournalCompression
{
    public static byte[] Pack(ReadOnlySpan<byte> raw)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BrotliEncoder.GetMaxCompressedLength(raw.Length));
        try
        {
            if (!BrotliEncoder.TryCompress(raw, buffer, out int size, quality: 1, window: 22))
                throw new InvalidDataException("Could not compress saved data.");
            return buffer.AsSpan(0, size).ToArray();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static void Unpack(ReadOnlySpan<byte> packed, Span<byte> raw)
    {
        using var decoder = new BrotliDecoder();
        if (decoder.Decompress(packed, raw, out int read, out int written) != OperationStatus.Done ||
            read != packed.Length || written != raw.Length)
            throw new InvalidDataException("Invalid compressed data or length.");
    }
}
