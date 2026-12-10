using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class ParserTests
{
    private const string TwoCube = """
        # comment
        TITLE "Tiny"
        LUT_3D_SIZE 2
        DOMAIN_MIN 0 0 0
        DOMAIN_MAX 1 1 1
        0 0 0
        1 0 0
        0 1 0
        1 1 0
        0 0 1
        1 0 1
        0 1 1
        1 1 1 # trailing comment
        """;

    [Fact]
    public void CubeParse_ValidFile_ReadsHeaderAndRedFastestOrder()
    {
        var lut = CubeParser.Parse(TwoCube);
        Assert.Equal(2, lut.Size);
        Assert.Equal("Tiny", lut.Title);
        Assert.Equal(new Rgb(1f, 0f, 0f), lut[1, 0, 0]);
        Assert.Equal(new Rgb(0f, 0f, 1f), lut[0, 0, 1]);
    }

    [Fact]
    public void CubeParse_MissingRows_ThrowsWithCount()
    {
        string text = string.Join('\n', TwoCube.Split('\n')[..^1]);
        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));
        Assert.Contains("found 7", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CubeParse_BadNumber_ReportsLine()
    {
        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse("LUT_3D_SIZE 2\n0 0 zero\n"));
        Assert.Equal(2, ex.LineNumber);
    }

    [Fact]
    public void CubeParse_DataBeforeSize_Throws() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("0 0 0\nLUT_3D_SIZE 2\n"));

    [Fact]
    public void CubeParse_OneDimensionalLut_IsRejected() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("LUT_1D_SIZE 4\n0 0 0\n"));

    [Fact]
    public void CubeParse_InvertedDomain_Throws()
    {
        string text = TwoCube.Replace("DOMAIN_MAX 1 1 1", "DOMAIN_MAX 1 0 1", StringComparison.Ordinal);
        Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));
    }

    [Fact]
    public void CubeParse_NaNValue_IsKeptForValidation()
    {
        string text = TwoCube.Replace("1 1 0\n", "nan 1 0\n", StringComparison.Ordinal);
        var lut = CubeParser.Parse(text);
        Assert.True(float.IsNaN(lut[1, 1, 0].R));
    }

    [Fact]
    public void CubeRoundTrip_PreservesValuesAndDomain()
    {
        var lut = Lut3D.FromFunction(9, c => new Rgb(c.R * 0.9f, c.G, 1f - c.B), new Rgb(-0.1f, 0f, 0f), new Rgb(1.5f, 1f, 1f), "Round");
        var back = CubeParser.Parse(LutWriter.ToCubeString(lut));
        Assert.Equal(lut.Size, back.Size);
        Assert.Equal(lut.DomainMin, back.DomainMin);
        Assert.Equal(lut.DomainMax, back.DomainMax);
        Assert.Equal("Round", back.Title);
        for (int i = 0; i < lut.Data.Length; i++)
        {
            Assert.Equal(lut.Data[i], back.Data[i], 5);
        }
    }

    [Fact]
    public void ThreeDlParse_MeshAndBlueFastestOrder()
    {
        string text = """
            0 1023
            0 0 0
            0 0 4095
            0 4095 0
            0 4095 4095
            4095 0 0
            4095 0 4095
            4095 4095 0
            4095 4095 4095
            """;
        var lut = ThreeDlParser.Parse(text);
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(0f, 0f, 1f), lut[0, 0, 1]);
        Assert.Equal(new Rgb(1f, 0f, 0f), lut[1, 0, 0]);
    }

    [Fact]
    public void ThreeDlRoundTrip_MatchesWithinQuantisation()
    {
        var lut = TestLuts.Gamma(17, 0.8f);
        using var sw = new StringWriter();
        LutWriter.Write3dl(lut, sw, 4095);
        var back = ThreeDlParser.Parse(sw.ToString());
        Assert.Equal(17, back.Size);
        for (int i = 0; i < lut.Data.Length; i++)
        {
            Assert.True(MathF.Abs(lut.Data[i] - back.Data[i]) <= 0.5f / 4095f + 1e-6f);
        }
    }

    [Fact]
    public void ThreeDlParse_RowCountNotCube_Throws() =>
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse("0 0 0\n1 1 1\n2 2 2\n"));

    [Theory]
    [InlineData(800, 1023)]
    [InlineData(4000, 4095)]
    [InlineData(60000, 65535)]
    public void ThreeDlDetectDepth_PicksSmallestFittingDepth(int max, int expected) =>
        Assert.Equal(expected, ThreeDlParser.DetectDepth(max));

    [Fact]
    public void LutFile_UnknownExtension_Throws() =>
        Assert.Throws<LutFormatException>(() => LutFile.Load("grade.png"));
}
