using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CubeLutProcessor;
using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

public sealed class LutFileContractTests
{
    [Theory]
    [InlineData(".cube")]
    [InlineData(".3dl")]
    public void Load_UppercaseAndMixedCaseExtensions_Dispatch(string ext)
    {
        string path = TestLuts.TempPath(ext);
        string upper = Path.ChangeExtension(path, ext.ToUpperInvariant());
        string mixed = Path.ChangeExtension(
            path,
            new string(ext.Select((c, i) => i % 2 == 1 ? char.ToUpperInvariant(c) : c).ToArray()));

        try
        {
            LutFile.Save(Lut3D.Identity(3), path);
            File.Copy(path, upper, overwrite: true);
            File.Copy(path, mixed, overwrite: true);

            Assert.Equal(3, LutFile.Load(path).Size);
            Assert.Equal(3, LutFile.Load(upper).Size);
            Assert.Equal(3, LutFile.Load(mixed).Size);
        }
        finally
        {
            File.Delete(path);
            File.Delete(upper);
            File.Delete(mixed);
        }
    }

    [Fact]
    public void Load_DoubleExtension_UsesLast()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"cube-lut-test-{Guid.NewGuid():N}.v2.cube");

        try
        {
            LutFile.Save(Lut3D.Identity(2), path);
            Assert.Equal(2, LutFile.Load(path).Size);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_NoExtension_ThrowsFormatExceptionNamingEmptyExtension()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"cube-lut-test-{Guid.NewGuid():N}");

        var ex = Assert.Throws<LutFormatException>(() => LutFile.Load(path));
        Assert.Contains("Unsupported LUT extension ''", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingFile_ThrowsFileNotFound()
    {
        string path = TestLuts.TempPath(".cube");
        Assert.Throws<FileNotFoundException>(() => LutFile.Load(path));
    }

    [Fact]
    public void Load_DirectoryPath_ThrowsUnauthorizedOrIO()
    {
        string dir = TestLuts.TempPath(".cube");
        Directory.CreateDirectory(dir);
        try
        {
            Exception ex = Record.Exception(() => LutFile.Load(dir));
            Assert.True(
                ex is UnauthorizedAccessException or IOException,
                $"Unexpected exception: {ex?.GetType()}");
        }
        finally
        {
            Directory.Delete(dir);
        }
    }

    [Fact]
    public void Load_EmptyCubeFile_ThrowsMissingSize()
    {
        string path = TestLuts.TempPath(".cube");
        try
        {
            File.WriteAllText(path, string.Empty);
            var ex = Assert.Throws<LutFormatException>(() => LutFile.Load(path));
            Assert.Contains("Missing LUT_3D_SIZE.", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_EmptyThreeDlFile_ThrowsNoTableData()
    {
        string path = TestLuts.TempPath(".3dl");
        try
        {
            File.WriteAllText(path, string.Empty);
            var ex = Assert.Throws<LutFormatException>(() => LutFile.Load(path));
            Assert.Contains("No table data found.", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_ToMissingDirectory_ThrowsDirectoryNotFound()
    {
        string dir = Path.Combine(
            Path.GetTempPath(),
            $"cube-lut-missing-{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "out.cube");

        Assert.Throws<DirectoryNotFoundException>(() => LutFile.Save(Lut3D.Identity(2), path));
        Assert.False(Directory.Exists(dir));
    }

    [Theory]
    [InlineData(".cube", 2)]
    [InlineData(".cube", 17)]
    [InlineData(".3dl", 2)]
    [InlineData(".3dl", 17)]
    public void SaveLoad_RoundTrip_BothFormats_KeepSize(string ext, int size)
    {
        string path = TestLuts.TempPath(ext);
        try
        {
            LutFile.Save(Lut3D.Identity(size), path);
            Assert.Equal(size, LutFile.Load(path).Size);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Cli_Validate_MissingFile_ExitsOne()
    {
        string path = TestLuts.TempPath(".cube");
        using var o = new StringWriter();
        using var e = new StringWriter();
        using var si = new MemoryStream();
        using var so = new MemoryStream();

        int code = await new CliApp(o, e, si, so).RunAsync(["validate", path]);

        Assert.Equal(1, code);
        string text = o.ToString() + e.ToString();
        Assert.True(
            text.Contains(path, StringComparison.Ordinal) ||
            text.Contains("Could not find", StringComparison.OrdinalIgnoreCase),
            $"Output did not mention the missing file: {text}");
    }
}
