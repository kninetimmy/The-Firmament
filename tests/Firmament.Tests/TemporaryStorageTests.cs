using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class TemporaryStorageTests
{
    [Fact]
    public void TemporaryPagesStayBesideTheSavesAndDisappearWhenClosed()
    {
        string path;
        using (var file = TemporaryStorage.Open())
        {
            path = file.Name;
            Assert.Equal(Path.Combine(WorldStore.DataDirectory(), "Temp"), Path.GetDirectoryName(path));
            Assert.True(File.Exists(path));
        }
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void StartingAHostClearsOnlyAbandonedPages()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        TemporaryStorage.RemoveAbandoned(folder);
        Assert.False(Directory.Exists(folder));
        Directory.CreateDirectory(folder);
        try
        {
            string PagePath()
            {
                using var page = TemporaryStorage.Open();
                return Path.Combine(folder, Path.GetFileName(page.Name));
            }

            string abandoned = PagePath();
            File.WriteAllText(abandoned, "left by a power cut");
            string unrelated = Path.Combine(folder, "notes.tmp");
            string lookalike = Path.Combine(folder, "firmament-replay-notes.tmp");
            File.WriteAllText(unrelated, "keep");
            File.WriteAllText(lookalike, "keep too");
            using var active = new FileStream(PagePath(), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            active.WriteByte(7);

            TemporaryStorage.RemoveAbandoned(folder);

            Assert.False(File.Exists(abandoned));
            Assert.Equal("keep", File.ReadAllText(unrelated));
            Assert.Equal("keep too", File.ReadAllText(lookalike));
            active.Position = 0;
            Assert.Equal(7, active.ReadByte());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
