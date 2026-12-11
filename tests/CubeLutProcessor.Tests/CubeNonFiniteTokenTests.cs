using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class CubeNonFiniteTokenTests
{
    private const string Body = """
        LUT_3D_SIZE 2
        0 0 0
        1 0 0
        0 1 0
        1 1 0
        0 0 1
        1 0 1
        0 1 1
        1 1 1
        """;

    private static string WithFirstRow(string row) =>
        Body.Replace("0 0 0\n", row + "\n", StringComparison.Ordinal);

    [Fact]
    public void Parse_InfRow_IsKeptForValidation()
    {
        var lut = CubeParser.Parse(WithFirstRow("inf 0 0"));
        Assert.True(float.IsPositiveInfinity(lut[0, 0, 0].R));
    }

    [Fact]
    public void Parse_NegativeInf()
    {
        var lut = CubeParser.Parse(WithFirstRow("-inf 0 0"));
        Assert.True(float.IsNegativeInfinity(lut[0, 0, 0].R));
    }

    [Theory]
    [InlineData("-nan")]
    [InlineData("+NaN")]
    public void Parse_SignedNaN(string token)
    {
        var lut = CubeParser.Parse(WithFirstRow($"{token} 0 0"));
        Assert.True(float.IsNaN(lut[0, 0, 0].R));
    }

    [Fact]
    public void Parse_InfinityWord()
    {
        var lut = CubeParser.Parse(WithFirstRow("Infinity 0 0"));
        Assert.True(float.IsPositiveInfinity(lut[0, 0, 0].R));

        var negative = CubeParser.Parse(WithFirstRow("-INFINITY 0 0"));
        Assert.True(float.IsNegativeInfinity(negative[0, 0, 0].R));
    }

    [Fact]
    public void Parse_KeywordNamedInfoIsStillIgnored()
    {
        string text = Body.Replace("LUT_3D_SIZE 2\n", "LUT_3D_SIZE 2\nINFO_VENDOR 1\n", StringComparison.Ordinal);
        var lut = CubeParser.Parse(text);
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(1f, 0f, 0f), lut[1, 0, 0]);
    }

    [Fact]
    public void Validate_ParsedInf_ReportsNonFiniteWithCoordinates()
    {
        var lut = CubeParser.Parse(WithFirstRow("inf 0 0"));
        var report = LutValidator.Validate(lut);
        Assert.False(report.IsValid);
        var issue = Assert.Single(report.Issues, i => i.Code == "non-finite");
        Assert.Equal(0, issue.EntryIndex);
        Assert.Contains("r=0, g=0, b=0", issue.Message, StringComparison.Ordinal);
    }
}
