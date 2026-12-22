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
    public void StartingAHostClearsAbandonedPagesWithoutDisturbingAnotherHost()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        TemporaryStorage.RemoveAbandoned(folder);
        Assert.False(Directory.Exists(folder));
        Directory.CreateDirectory(folder);
        try
        {
            string abandoned = Path.Combine(folder, "abandoned");
            File.WriteAllText(abandoned, "left by a power cut");
            using var active = new FileStream(Path.Combine(folder, "active"), FileMode.CreateNew,
                FileAccess.ReadWrite, FileShare.None);
            active.WriteByte(7);

            TemporaryStorage.RemoveAbandoned(folder);

            Assert.False(File.Exists(abandoned));
            active.Position = 0;
            Assert.Equal(7, active.ReadByte());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
