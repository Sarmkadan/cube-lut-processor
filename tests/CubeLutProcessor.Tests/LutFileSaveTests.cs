namespace CubeLutProcessor.Tests;

public sealed class LutFileSaveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cube-lut-save-{Guid.NewGuid():N}");

    public LutFileSaveTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Save_UnsupportedExtension_DoesNotCreateFile()
    {
        string path = Path.Combine(_dir, "x.lut");

        Assert.Throws<LutFormatException>(() => LutFile.Save(Lut3D.Identity(3), path));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Save_UnsupportedExtension_KeepsExistingContent()
    {
        string path = Path.Combine(_dir, "notes.txt");
        File.WriteAllText(path, "keep");

        Assert.Throws<LutFormatException>(() => LutFile.Save(Lut3D.Identity(3), path));
        Assert.Equal("keep", File.ReadAllText(path));
    }

    [Fact]
    public void Save_3dlWithCustomDomain_ThrowsAndWritesNothing()
    {
        string path = Path.Combine(_dir, "domain.3dl");
        var lut = Lut3D.FromFunction(3, c => c, new Rgb(0f, 0f, 0f), new Rgb(2f, 2f, 2f));

        Assert.Throws<LutFormatException>(() => LutFile.Save(lut, path));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Save_Success_LeavesNoTempFiles()
    {
        string path = Path.Combine(_dir, "ok.cube");
        var lut = Lut3D.Identity(5);

        LutFile.Save(lut, path);

        Assert.Single(Directory.GetFiles(_dir));
        Assert.Equal(lut.Size, LutFile.Load(path).Size);
    }

    [Fact]
    public void Save_OverwritesExistingLut()
    {
        string path = Path.Combine(_dir, "over.cube");
        LutFile.Save(Lut3D.Identity(5), path);

        LutFile.Save(Lut3D.Identity(9), path);

        Assert.Equal(9, LutFile.Load(path).Size);
    }

    [Fact]
    public void Save_NullLut_ThrowsArgumentNull_AndCreatesNoFile()
    {
        string path = Path.Combine(_dir, "null.cube");

        Assert.Throws<ArgumentNullException>(() => LutFile.Save(null!, path));
        Assert.False(File.Exists(path));
    }
}
