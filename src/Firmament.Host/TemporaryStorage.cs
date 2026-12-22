namespace Firmament.Host;

internal static class TemporaryStorage
{
    private const string Prefix = "firmament-replay-";

    // Replay pages and snapshots can outgrow the save. Keep them on its drive.
    internal static string Folder => Path.Combine(WorldStore.DataDirectory(), "Temp");

    internal static FileStream Open()
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        string folder = Directory.CreateDirectory(Folder).FullName;
        return new FileStream(Path.Combine(folder, $"{Prefix}{Guid.NewGuid():N}.tmp"), options);
    }

    // These files disappear when a host exits or is killed. A power cut can leave them behind.
    internal static void RemoveAbandoned(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string file in Directory.EnumerateFiles(folder, Prefix + "*.tmp"))
        {
            var id = Path.GetFileNameWithoutExtension(file).AsSpan(Prefix.Length);
            if (id.Length != 32 || !Guid.TryParseExact(id, "N", out _)) continue;
            try
            {
                File.Delete(file);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Another running host still has this one open.
            }
        }
    }
}
