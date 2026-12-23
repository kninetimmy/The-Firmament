using System.Globalization;
using System.Runtime.InteropServices;

namespace Firmament.Host;

internal readonly record struct StorageStatus(bool Pause, string? Message);

internal sealed class StorageBudget(long worldBytes, long reserveBytes, long replayBytes, Func<string, long> available)
{
    private const long GB = 1_000_000_000;
    public long ReplayBytes { get; } = replayBytes;

    internal static StorageBudget FromEnvironment(Func<string, string?> read)
    {
        long Limit(string key, int fallback, bool allowZero = false)
        {
            string? setting = read(key);
            if (setting == null) return fallback * GB;
            if (!int.TryParse(setting, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                value < (allowZero ? 0 : 1))
                throw new ArgumentException($"{key} must be a whole number of GB, at least {(allowZero ? 0 : 1)}.");
            return value * GB;
        }

        return new(Limit("FIRMAMENT_WORLD_GB", 200), Limit("FIRMAMENT_RESERVE_GB", 50),
            Limit("FIRMAMENT_REPLAY_GB", 4, allowZero: true), FreeSpace);
    }

    // The local data folder may be a junction to a different volume on Windows.
    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string directory, out long free, out long total, out long unused);

    private static long FreeSpace(string directory)
    {
        if (!OperatingSystem.IsWindows()) return new DriveInfo(directory).AvailableFreeSpace;
        if (GetDiskFreeSpaceEx(directory, out long free, out _, out _)) return free;
        throw new IOException($"Cannot measure free space on the save volume (Windows error {Marshal.GetLastWin32Error()}).");
    }

    internal StorageStatus Check(string path, long temporaryBytes)
    {
        try
        {
            long free = available(Path.GetDirectoryName(Path.GetFullPath(path))!);
            long used = checked(Length(path) + Length(path + "-wal") + Length(path + "-shm") + temporaryBytes);
            if (free <= reserveBytes)
                return new(true, $"Save drive reached its {reserveBytes / GB} GB reserve. Free space before resuming.");
            if (used >= worldBytes)
                return new(true, $"World reached its {worldBytes / GB} GB budget. Save and exit or increase the budget.");
            if (free - reserveBytes <= reserveBytes / 10)
                return new(false, $"Save drive is approaching its {reserveBytes / GB} GB reserve.");
            if (worldBytes - used <= worldBytes / 10)
                return new(false, $"World is approaching its {worldBytes / GB} GB budget.");
            return default;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(true, $"Cannot check storage: {e.Message}");
        }
    }

    private static long Length(string path)
    {
        try { return new FileInfo(path).Length; }
        catch (FileNotFoundException) { return 0; }
    }
}
