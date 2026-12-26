using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Firmament.Core;

namespace Firmament.Host;

// A world with keyframes keeps its readable pages between sessions. The running
// hash covers each block's length and digest, so opening never reads the text.
internal sealed partial class IncidentArchive
{
    private const int FrameSize = 2 * sizeof(int) + SHA256.HashSizeInBytes;
    private IncrementalHash? chain;
    private int logged;

    internal (int Pages, string Chain) LogPosition()
    {
        lock (gate) return (logged, Convert.ToHexString(chain!.GetCurrentHash()));
    }

    // The clock can keep appending while the drive catches up.
    internal void SyncLog()
    {
        FileStream log;
        lock (gate)
        {
            log = file!;
            log.Flush();
        }
        RandomAccess.FlushToDisk(log.SafeFileHandle);
    }

    internal ImmutableList<IIncidentPage> OpenLog(string path, int pages, string? expected)
    {
        lock (gate)
        {
            CloseLog();
            chain = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete);
            var found = ImmutableList.CreateBuilder<IIncidentPage>();
            for (int i = 0; i < pages; i++) found.Add(new Page(this, file, Next(file), Next(file)));
            if (expected != null && Convert.ToHexString(chain.GetCurrentHash()) != expected)
                throw new InvalidDataException("The readable journal pages changed.");
            // Drop pages newer than the keyframe. Replay writes them again.
            file.SetLength(file.Position);
            logged = pages;
            return found.ToImmutable();
        }

        Block Next(FileStream source)
        {
            var frame = new byte[FrameSize];
            source.ReadExactly(frame);
            int raw = BinaryPrimitives.ReadInt32LittleEndian(frame), size = BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(4));
            if (raw <= 0 || size <= 0 || size > source.Length - source.Position)
                throw new InvalidDataException("Invalid journal page.");
            chain!.AppendData(frame);
            var block = new Block(source.Position, size, raw, frame[8..]);
            source.Position += size;
            return block;
        }
    }

    // Called under the gate. Returns where the block itself begins.
    private long WriteFrame(FileStream log, int raw, int size, byte[] digest)
    {
        var frame = new byte[FrameSize];
        BinaryPrimitives.WriteInt32LittleEndian(frame, raw);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), size);
        digest.CopyTo(frame, 8);
        chain!.AppendData(frame);
        log.Write(frame);
        return log.Position;
    }

    internal void CloseLog()
    {
        lock (gate)
        {
            chain?.Dispose();
            chain = null;
            file?.Dispose();
            file = null;
            logged = 0;
            latest = null;
        }
    }
}
