namespace Firmament.Host;

internal static class TemporaryStorage
{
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
        return new FileStream(Path.Combine(folder, Path.GetRandomFileName()), options);
    }

    // These files disappear when a host exits or is killed. A power cut can leave them behind.
    internal static void RemoveAbandoned(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string file in Directory.EnumerateFiles(folder))
        {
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
