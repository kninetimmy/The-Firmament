using System.Text.Json;
using Firmament.Core;

namespace Firmament.Host;

internal sealed partial class Keyframes
{
    // Hold replacements beside their originals until the entire replay and the
    // receipt transaction succeed. A failed audit leaves existing visits alone.
    internal sealed class VisitRepairs(Keyframes files, Action<long> checkSpace) : IDisposable
    {
        internal readonly List<Receipt> Receipts = [];
        private readonly List<(string Temp, string Target)> pending = [];
        private long? existingBytes;
        private long stagedBytes;

        internal void Check(Receipt receipt, Snapshot state, Incident[] recent, byte[] digest)
        {
            string path = files.PathFor(receipt.Hour);
            bool retained = File.Exists(path);
            if (!retained && !NeedsUpgrade(receipt)) return;

            // Retired files stay retired. Their receipts still guard the history.
            byte[] seal = [];
            if (retained)
            {
                try
                {
                    var expected = KeyframeCodec.Encode(state, recent, files.Lanes, null);
                    bool replace = !KeyframeCodec.MatchesIndex(path, expected);
                    if (!replace && CurrentSeal(receipt, expected)) return;

                    // A historical visit borrows the published pages. It cannot
                    // start recovery until a new checkpoint seals the journal.
                    var contents = new Contents(null, Convert.ToHexString(digest), 0, "", expected);
                    var updated = files.Protector.Protect(JsonSerializer.SerializeToUtf8Bytes(contents));
                    if (replace) Stage(path, state, recent, expected);
                    seal = updated;
                }
                catch (Exception error) when (RecoveryCache.CacheError(error))
                {
                    Console.Error.WriteLine($"Cannot restore the shortcut at hour {receipt.Hour}: {error.Message}");
                }
            }
            Receipts.Add(new(receipt.Hour, ReceiptVersion, digest, seal));
        }

        private bool CurrentSeal(Receipt receipt, byte[] expected)
        {
            if (NeedsUpgrade(receipt) || receipt.Seal.Length == 0) return false;
            try { return files.Unseal(receipt).FileDigest.AsSpan().SequenceEqual(expected); }
            catch (Exception error) when (RecoveryCache.CacheError(error)) { return false; }
        }

        private void Stage(string path, Snapshot state, Incident[] recent, byte[] expected)
        {
            string temp = files.Unfinished();
            try
            {
                existingBytes ??= files.DiskBytes;
                void CheckSpace(long extra) => checkSpace(checked(existingBytes.Value + stagedBytes + extra));
                var written = files.WriteFile(temp, state, recent, CheckSpace);
                if (!written.AsSpan().SequenceEqual(expected))
                    throw new InvalidDataException("Historical checkpoint changed while writing.");
                long size = new FileInfo(temp).Length;
                CheckSpace(size);
                stagedBytes += size;
                pending.Add((temp, path));
            }
            catch
            {
                Remove(temp);
                throw;
            }
        }

        internal void Publish()
        {
            foreach (var (temp, target) in pending)
                try { File.Move(temp, target, overwrite: true); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Cannot replace historical checkpoint {target}: {error.Message}");
                }
        }

        public void Dispose()
        {
            foreach (var (temp, _) in pending) Remove(temp);
        }
    }
}
