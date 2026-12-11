using CubeLutProcessor;
using CubeLutProcessor.Cli;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public sealed class CliAppTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cube-lut-cli-{Guid.NewGuid():N}");

    public CliAppTests() => Directory.CreateDirectory(_dir);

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

    [Fact]
    public async Task Compose_WritesComposedLut()
    {
        string a = Save(TestLuts.Negative(5), "a.cube");
        string b = Save(TestLuts.Negative(5), "b.3dl");
        string outPath = Path.Combine(_dir, "ab.cube");
        var r = await Run([], "compose", a, b, "-o", outPath);
        Assert.Equal(0, r.Code);
        var lut = LutFile.Load(outPath);
        TestLuts.AssertClose(new Rgb(0.25f, 0.5f, 0.75f), lut[1, 2, 3], 1e-3f);
    }

    [Fact]
    public async Task Validate_BadLut_ExitsOneAndReportsNaN()
    {
        string path = Path.Combine(_dir, "bad.cube");
        await File.WriteAllTextAsync(path, "LUT_3D_SIZE 2\n0 0 0\n1 0 0\n0 1 0\nnan 1 0\n0 0 1\n1 0 1\n0 1 1\n1 1 1\n");
        var r = await Run([], "validate", path);
        Assert.Equal(1, r.Code);
        Assert.Contains("non-finite", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_MisspelledStrict_ReturnsUsageError()
    {
        string path = Save(TestLuts.Gain(3, 1.5f), "hot-typo.cube");
        var r = await Run([], "validate", "--strcit", path);
        Assert.Equal(2, r.Code);
        Assert.Contains("Unknown option", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_StrictFailsOnWarnings()
    {
        string path = Save(TestLuts.Gain(3, 1.5f), "hot.cube");
        Assert.Equal(0, (await Run([], "validate", path)).Code);
        Assert.Equal(1, (await Run([], "validate", path, "--strict")).Code);
    }

    [Fact]
    public async Task Resize_ChangesSize()
    {
        string path = Save(Lut3D.Identity(5), "id.cube");
        string outPath = Path.Combine(_dir, "id33.cube");
        var r = await Run([], "resize", path, "--size", "33", "-o", outPath);
        Assert.Equal(0, r.Code);
        Assert.Equal(33, LutFile.Load(outPath).Size);
    }

    [Fact]
    public async Task Pipe_TransformsRawFrames()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        byte[] frame = [0, 128, 255, 10, 20, 30];
        var r = await Run(frame, "pipe", "--lut", path, "--width", "2", "--height", "1", "--pix-fmt", "rgb24", "--interp", "tri");
        Assert.Equal(0, r.Code);
        Assert.Equal(new byte[] { 255, 127, 0, 245, 235, 225 }, r.Stdout);
        Assert.Contains("processed 1 frames", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pipe_VideoSizeOption_TransformsFrame()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        byte[] frame = [0, 128, 255, 10, 20, 30];
        var r = await Run(frame, "pipe", "--lut", path, "--video-size", "2x1", "--interp", "tri");
        Assert.Equal(0, r.Code);
        Assert.Equal(new byte[] { 255, 127, 0, 245, 235, 225 }, r.Stdout);
    }

    [Fact]
    public async Task Pipe_HugeGeometry_ReturnsUsageError()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        var r = await Run([], "pipe", "--lut", path, "--width", "100000", "--height", "100000");
        Assert.Equal(2, r.Code);
        Assert.Contains("too large", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pipe_ZeroWidth_ReturnsUsageError()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        var r = await Run([], "pipe", "--lut", path, "--width", "0", "--height", "1");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task Pipe_BadVideoSize_ReturnsUsageError()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        var r = await Run([], "pipe", "--lut", path, "--video-size", "1920");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task Pipe_GeometryCheckedBeforeLutLoad()
    {
        string missing = Path.Combine(_dir, "missing.cube");
        var r = await Run([], "pipe", "--lut", missing, "--width", "0", "--height", "1");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task Pipe_UnknownPixFmt_ReturnsUsageError()
    {
        string path = Save(TestLuts.Negative(5), "neg.cube");
        var r = await Run([], "pipe", "--lut", path, "--video-size", "2x1", "--pix-fmt", "yuv420p");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task UnknownCommand_ReturnsUsageError()
    {
        var r = await Run([], "explode");
        Assert.Equal(2, r.Code);
        Assert.Contains("Unknown command", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Apply_MissingLut_ReturnsUsageError()
    {
        var r = await Run([], "apply", "in.png", "out.png");
        Assert.Equal(2, r.Code);
    }

    [Fact]
    public async Task Apply_MixedLutAliases_PreserveCommandLineOrder()
    {
        string input = WriteInputPng();
        string gain = Save(TestLuts.Gain(9, 0.5f), "gain.cube");
        string neg = Save(TestLuts.Negative(9), "neg.cube");

        string out1 = Path.Combine(_dir, "out.png");
        var r1 = await Run([], "apply", input, out1, "-l", gain, "--lut", neg);
        Assert.Equal(0, r1.Code);
        AssertNearPixel(out1, 230, 204, 179);

        string out2 = Path.Combine(_dir, "out2.png");
        var r2 = await Run([], "apply", input, out2, "--lut", neg, "-l", gain);
        Assert.Equal(0, r2.Code);
        AssertNearPixel(out2, 102, 77, 51);
    }

    [Fact]
    public async Task Apply_EqualsSyntaxAndShortAlias_KeepOrder()
    {
        string input = WriteInputPng();
        string gain = Save(TestLuts.Gain(9, 0.5f), "gain.cube");
        string neg = Save(TestLuts.Negative(9), "neg.cube");

        string output = Path.Combine(_dir, "out.png");
        var r = await Run([], "apply", input, output, "--lut=" + gain, "-l", neg);
        Assert.Equal(0, r.Code);
        AssertNearPixel(output, 230, 204, 179);
    }

    private string WriteInputPng()
    {
        string path = Path.Combine(_dir, "in.png");
        using var bmp = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(new SKColor(51, 102, 153));
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static void AssertNearPixel(string path, int r, int g, int b)
    {
        using var decoded = SKBitmap.Decode(path);
        SKColor c = decoded.GetPixel(3, 3);
        Assert.InRange(c.Red, r - 1, r + 1);
        Assert.InRange(c.Green, g - 1, g + 1);
        Assert.InRange(c.Blue, b - 1, b + 1);
    }
}
