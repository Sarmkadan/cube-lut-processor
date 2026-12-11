using System.Globalization;
using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

// Runs the main parse, write, lookup and CLI paths under cultures whose number and case rules differ
// from invariant: comma decimals (de, fr, ru) and dotted/dotless i casing (tr).
[Collection("Culture")]
public sealed class CultureInvarianceTests : IDisposable
{
    private const string DotRows =
        "0.25 0.5 0.75\n" +
        "1.0 0.0 0.0\n" +
        "0.0 1.0 0.0\n" +
        "1.0 1.0 0.0\n" +
        "0.0 0.0 1.0\n" +
        "1.0 0.0 1.0\n" +
        "0.0 1.0 1.0\n" +
        "1.0 1.0 1.0\n";

    private static readonly string[] MixedCaseNames = ["y.CuBe", "w.3DL"];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cube-lut-culture-{Guid.NewGuid():N}");

    public CultureInvarianceTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static void WithCulture(string name, Action body)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        CultureInfo previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = new CultureInfo(name);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            Assert.Equal(name, CultureInfo.CurrentCulture.Name);
            body();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    private static async Task WithCultureAsync(string name, Func<Task> body)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        CultureInfo previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = new CultureInfo(name);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            Assert.Equal(name, CultureInfo.CurrentCulture.Name);
            await body().ConfigureAwait(false);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    private static async Task<int> RunCli(params string[] args)
    {
        using var o = new StringWriter();
        using var e = new StringWriter();
        using var si = new MemoryStream();
        using var so = new MemoryStream();
        return await new CliApp(o, e, si, so).RunAsync(args);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void CubeParse_DotDecimals_ParseCorrectly(string culture)
    {
        WithCulture(culture, () =>
        {
            Lut3D lut = CubeParser.Parse("LUT_3D_SIZE 2\n" + DotRows);

            TestLuts.AssertClose(new Rgb(0.25f, 0.5f, 0.75f), lut[0, 0, 0]);
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void CubeParse_CommaDecimals_AreRejected(string culture)
    {
        WithCulture(culture, () =>
        {
            string text = "LUT_3D_SIZE 2\n0,5 0 0\n" + DotRows[(DotRows.IndexOf('\n') + 1)..];

            Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void CubeParse_LowercaseKeywords_AreRecognised(string culture)
    {
        WithCulture(culture, () =>
        {
            Lut3D lut = CubeParser.Parse("title \"x\"\nlut_3d_size 2\n" + DotRows);

            Assert.Equal("x", lut.Title);
            Assert.Equal(2, lut.Size);
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void CubeWriteThenParse_RoundTrips(string culture)
    {
        WithCulture(culture, () =>
        {
            Lut3D source = TestLuts.Gamma(5, 2.2f);
            var lut = new Lut3D(5, source.Data.ToArray(), null, new Rgb(1.5f, 1.5f, 1.5f));

            string text = LutWriter.ToCubeString(lut);
            Lut3D parsed = CubeParser.Parse(text);

            Assert.DoesNotContain(",", text, StringComparison.Ordinal);
            Assert.Equal(lut.Size, parsed.Size);
            TestLuts.AssertClose(lut.DomainMax, parsed.DomainMax, 1e-5f);
            ReadOnlySpan<float> expected = lut.Data;
            ReadOnlySpan<float> actual = parsed.Data;
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.True(MathF.Abs(expected[i] - actual[i]) <= 1e-5f, $"Entry {i}: expected {expected[i]}, got {actual[i]}");
            }
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void ThreeDlWriteThenParse_RoundTrips(string culture)
    {
        WithCulture(culture, () =>
        {
            Lut3D lut = TestLuts.Gamma(5, 2.2f);
            using var writer = new StringWriter();
            LutWriter.Write3dl(lut, writer);

            Lut3D parsed = ThreeDlParser.Parse(writer.ToString());

            Assert.Equal(lut.Size, parsed.Size);
            float tolerance = 0.5f / 4095f + 1e-6f;
            for (int r = 0; r < lut.Size; r++)
            {
                for (int g = 0; g < lut.Size; g++)
                {
                    for (int b = 0; b < lut.Size; b++)
                    {
                        Assert.True(lut[r, g, b].MaxAbsDifference(parsed[r, g, b]) <= tolerance, $"Entry [{r},{g},{b}]: expected {lut[r, g, b]}, got {parsed[r, g, b]}");
                    }
                }
            }
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void ParseMode_And_ParseFormat_AcceptLowercaseNames(string culture)
    {
        WithCulture(culture, () =>
        {
            Assert.Equal(InterpolationMode.Trilinear, Interpolator.ParseMode("tri"));
            Assert.Equal(InterpolationMode.Trilinear, Interpolator.ParseMode("trilinear"));
            Assert.Equal(InterpolationMode.Tetrahedral, Interpolator.ParseMode("tetra"));
            Assert.Equal(RawPixelFormat.Rgb24, RawFrameApplier.ParseFormat("rgb24"));
            Assert.Equal(RawPixelFormat.Bgra, RawFrameApplier.ParseFormat("bgra"));
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void LutFile_Load_AcceptsMixedCaseExtension(string culture)
    {
        WithCulture(culture, () =>
        {
            string cube = Path.Combine(_dir, "x.cube");
            string threeDl = Path.Combine(_dir, "z.3dl");
            LutFile.Save(Lut3D.Identity(5), cube);
            LutFile.Save(Lut3D.Identity(5), threeDl);
            File.Copy(cube, Path.Combine(_dir, "y.CuBe"));
            File.Copy(threeDl, Path.Combine(_dir, "w.3DL"));

            foreach (string name in MixedCaseNames)
            {
                Lut3D lut = LutFile.Load(Path.Combine(_dir, name));

                Assert.Equal(5, lut.Size);
                TestLuts.AssertClose(new Rgb(1f, 0f, 1f), lut[4, 0, 4], 1e-3f);
            }
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public async Task Cli_Resize_WritesInvariantNumbers(string culture)
    {
        await WithCultureAsync(culture, async () =>
        {
            string input = Path.Combine(_dir, "in.cube");
            string output = Path.Combine(_dir, "out.cube");
            LutFile.Save(TestLuts.Gain(5, 0.5f), input);

            int code = await RunCli("resize", input, "--size", "3", "-o", output);

            Assert.Equal(0, code);
            string text = File.ReadAllText(output);
            Assert.Contains("0.5", text, StringComparison.Ordinal);
            Assert.DoesNotContain(",", text, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public async Task Cli_Validate_ParsesRangeOptionInvariantly(string culture)
    {
        await WithCultureAsync(culture, async () =>
        {
            string path = Path.Combine(_dir, "hot.cube");
            LutFile.Save(TestLuts.Gain(3, 1.5f), path);

            int code = await RunCli("validate", "--strict", "--range-max", "1.5", path);

            Assert.Equal(0, code);
        });
    }
}
