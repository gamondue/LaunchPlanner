using System.Text;
using LaunchPlanner.Core.Persistence;

namespace LaunchPlanner.Tests;

public sealed class DataFolderSeederTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "LaunchPlannerSeed " + Guid.NewGuid().ToString("N"));

    private static readonly Dictionary<string, string> Assets = new()
    {
        ["LaunchPlanner schedule.txt"] = "eventi",
        ["LaunchPlanner schedule_DEBUG.txt"] = "eventi di prova",
    };

    private static Stream Open(string name) => new MemoryStream(Encoding.UTF8.GetBytes(Assets[name]));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void Seed_CreatesFolderAndCopiesFiles_WhenFolderDoesNotExist()
    {
        var copied = DataFolderSeeder.Seed(root, Assets.Keys, Open);

        Assert.True(copied);
        foreach (var (name, text) in Assets)
            Assert.Equal(text, File.ReadAllText(Path.Combine(root, name)));
    }

    [Fact]
    public void Seed_CopiesFiles_WhenFolderIsEmpty()
    {
        Directory.CreateDirectory(root);

        var copied = DataFolderSeeder.Seed(root, Assets.Keys, Open);

        Assert.True(copied);
        Assert.Equal(Assets.Count, Directory.GetFiles(root).Length);
    }

    [Fact]
    public void Seed_LeavesFolderUntouched_WhenItContainsAFile()
    {
        Directory.CreateDirectory(root);
        var existing = Path.Combine(root, "LaunchPlanner schedule.txt");
        File.WriteAllText(existing, "dell'utente");

        var copied = DataFolderSeeder.Seed(root, Assets.Keys, Open);

        Assert.False(copied);
        Assert.Equal("dell'utente", File.ReadAllText(existing));
        Assert.Single(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public void Seed_LeavesFolderUntouched_WhenItContainsOnlyASubfolder()
    {
        Directory.CreateDirectory(Path.Combine(root, "vuota"));

        var copied = DataFolderSeeder.Seed(root, Assets.Keys, Open);

        Assert.False(copied);
        Assert.Single(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public void Seed_ThrowsIOException_WhenAnAssetCannotBeOpened()
    {
        Assert.ThrowsAny<IOException>(() =>
            DataFolderSeeder.Seed(root, ["mancante.txt"], _ => throw new FileNotFoundException("mancante.txt")));
    }
}
