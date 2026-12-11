using CubeLutProcessor;
using CubeLutProcessor.Cli;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public sealed class CliCommandTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cube-lut-cmd-{Guid.NewGuid():N}");

    public CliCommandTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static async Task<(int Code, string Out, string Err, byte[] Stdout)> Run(byte[] stdin, params string[] args)
    {
        using var o = new StringWriter();
        using var e = new StringWriter();
        using var si = new MemoryStream(stdin);
        using var so = new MemoryStream();
        int code = await new CliApp(o, e, si, so).RunAsync(args);
        return (code, o.ToString(), e.ToString(), so.ToArray());
    }

    private string Save(Lut3D lut, string name)
    {
        string path = Path.Combine(_dir, name);
        LutFile.Save(lut, path);
        return path;
    }

    private string WriteInputPng(SKColor color)
    {
        string path = Path.Combine(_dir, "in.png");
        using var bmp = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(color);
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static void AssertPixel(string path, int r, int g, int b, int tolerance)
    {
        using var decoded = SKBitmap.Decode(path);
        SKColor c = decoded.GetPixel(3, 3);
        Assert.InRange(c.Red, r - tolerance, r + tolerance);
        Assert.InRange(c.Green, g - tolerance, g + tolerance);
        Assert.InRange(c.Blue, b - tolerance, b + tolerance);
    }

    [Fact]
    public async Task NoArguments_PrintsUsageAndReturnsTwo()
    {
        var r = await Run([]);
        Assert.Equal(2, r.Code);
        Assert.Contains("Usage:", r.Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("help")]
    public async Task HelpFlag_ReturnsZero(string flag)
    {
        var r = await Run([], flag);
        Assert.Equal(0, r.Code);
        Assert.Contains("Usage:", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invert_Gain_WritesInverseLut()
    {
        string input = Save(TestLuts.Gain(9, 0.5f), "gain.cube");
        string outPath = Path.Combine(_dir, "inv.cube");
        var r = await Run([], "invert", input, "-o", outPath);
        Assert.Equal(0, r.Code);
        Assert.Contains("inverted:", r.Out, StringComparison.Ordinal);

        var inverse = LutFile.Load(outPath);
        var sampled = Interpolator.Tetrahedral.Sample(inverse, new Rgb(0.1f, 0.25f, 0.4f));
        TestLuts.AssertClose(new Rgb(0.2f, 0.5f, 0.8f), sampled, 1e-3f);
    }

    [Fact]
    public async Task Invert_MissingOutput_ReturnsUsageError()
    {
        string input = Save(TestLuts.Gain(9, 0.5f), "gain.cube");
        var r = await Run([], "invert", input);
        Assert.Equal(2, r.Code);
        Assert.Contains("Missing required option -o", r.Err, StringComparison.Ordinal);
        Assert.Contains("cube-lut --help", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Apply_SingleLut_WritesGradedPng()
    {
        string input = WriteInputPng(new SKColor(10, 128, 240));
        string lut = Save(TestLuts.SwapRb(5), "swap.cube");
        string outPath = Path.Combine(_dir, "out.png");
        var r = await Run([], "apply", input, outPath, "--lut", lut);
        Assert.Equal(0, r.Code);
        Assert.Contains("wrote", r.Out, StringComparison.Ordinal);
        AssertPixel(outPath, 240, 128, 10, 0);
    }

    [Fact]
    public async Task Apply_TwoLuts_AreComposedInOrder()
    {
        string input = WriteInputPng(new SKColor(10, 128, 240));
        string gain = Save(TestLuts.Gain(9, 0.5f), "gain.cube");
        string neg = Save(TestLuts.Negative(9), "neg.cube");
        string outPath = Path.Combine(_dir, "out.png");
        var r = await Run([], "apply", input, outPath, "--lut", gain, "--lut", neg);
        Assert.Equal(0, r.Code);
        AssertPixel(outPath, 250, 191, 135, 1);
    }

    [Fact]
    public async Task Apply_UnsupportedOutputExtension_ReturnsOne()
    {
        string input = WriteInputPng(new SKColor(10, 128, 240));
        string lut = Save(TestLuts.SwapRb(5), "swap.cube");
        var r = await Run([], "apply", input, Path.Combine(_dir, "out.bmp"), "--lut", lut);
        Assert.Equal(1, r.Code);
        Assert.Contains("Unsupported output image format", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Apply_MissingInputImage_ReturnsOne()
    {
        string lut = Save(TestLuts.SwapRb(5), "swap.cube");
        var r = await Run([], "apply", Path.Combine(_dir, "missing.png"), Path.Combine(_dir, "out.png"), "--lut", lut);
        Assert.Equal(1, r.Code);
        Assert.Contains("error:", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resize_ToThreeDl_ConvertsFormat()
    {
        string input = Save(Lut3D.Identity(5), "id.cube");
        string outPath = Path.Combine(_dir, "out.3dl");
        var r = await Run([], "resize", input, "--size", "9", "-o", outPath);
        Assert.Equal(0, r.Code);
        Assert.Equal(9, LutFile.Load(outPath).Size);
    }

    [Fact]
    public async Task Resize_MissingSize_ReturnsUsageError()
    {
        string input = Save(Lut3D.Identity(5), "id.cube");
        var r = await Run([], "resize", input, "-o", Path.Combine(_dir, "out.cube"));
        Assert.Equal(2, r.Code);
        Assert.Contains("resize requires --size", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resize_NonIntegerSize_ReturnsUsageError()
    {
        string input = Save(Lut3D.Identity(5), "id.cube");
        var r = await Run([], "resize", input, "--size", "abc", "-o", Path.Combine(_dir, "out.cube"));
        Assert.Equal(2, r.Code);
        Assert.Contains("expects an integer", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Compose_SingleLut_ReturnsUsageError()
    {
        string input = Save(TestLuts.Negative(5), "neg.cube");
        var r = await Run([], "compose", input, "-o", Path.Combine(_dir, "out.cube"));
        Assert.Equal(2, r.Code);
        Assert.Contains("compose requires at least two LUTs", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Compose_ExplicitSize_IsHonoured()
    {
        string a = Save(TestLuts.Negative(5), "a.cube");
        string b = Save(TestLuts.Negative(5), "b.cube");
        string outPath = Path.Combine(_dir, "ab.cube");
        var r = await Run([], "compose", a, b, "--size", "7", "-o", outPath);
        Assert.Equal(0, r.Code);
        Assert.Equal(7, LutFile.Load(outPath).Size);
    }

    [Fact]
    public async Task Validate_ParseErrorFile_ContinuesWithNextFile()
    {
        string bad = Path.Combine(_dir, "bad.cube");
        await File.WriteAllTextAsync(bad, "LUT_3D_SIZE 2\n0 0 zero\n");
        string good = Save(Lut3D.Identity(2), "good.cube");
        var r = await Run([], "validate", bad, good);
        Assert.Equal(1, r.Code);
        Assert.Contains($"{bad}: FAIL parse error", r.Out, StringComparison.Ordinal);
        Assert.Contains($"{good}: OK", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_CustomRange_AcceptsHdrLut()
    {
        string path = Save(TestLuts.Gain(3, 1.5f), "hdr.cube");
        var r = await Run([], "validate", path, "--strict", "--range-max", "2");
        Assert.Equal(0, r.Code);
    }

    [Fact]
    public async Task Validate_BadRangeValue_ReturnsUsageError()
    {
        string path = Save(TestLuts.Gain(3, 1.5f), "hdr.cube");
        var r = await Run([], "validate", path, "--range-max", "abc");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task Load_UnknownLutExtension_ReturnsOne()
    {
        var r = await Run([], "resize", Path.Combine(_dir, "look.txt"), "--size", "9", "-o", Path.Combine(_dir, "o.cube"));
        Assert.Equal(1, r.Code);
        Assert.Contains("Unsupported LUT extension", r.Err, StringComparison.Ordinal);
    }
}
