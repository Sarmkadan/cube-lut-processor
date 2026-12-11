using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class CubeTitleRoundTripTests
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

    [Fact]
    public void Parse_TitleWithHash_KeepsFullTitle()
    {
        var lut = CubeParser.Parse("TITLE \"Look #5\"\n" + Body);
        Assert.Equal("Look #5", lut.Title);
    }

    [Fact]
    public void Parse_TitleWithTrailingComment_DropsComment()
    {
        var lut = CubeParser.Parse("TITLE \"Warm\" # made in Resolve\n" + Body);
        Assert.Equal("Warm", lut.Title);
    }

    [Fact]
    public void Parse_UnquotedTitleWithComment_DropsComment()
    {
        var lut = CubeParser.Parse("TITLE Warm # x\n" + Body);
        Assert.Equal("Warm", lut.Title);
    }

    [Fact]
    public void Write_TitleWithNewline_DoesNotInjectLines()
    {
        var lut = new Lut3D(2, Enumerable.Repeat(0.5f, 24).ToArray(), title: "a\nLUT_3D_SIZE 99");
        string text = LutWriter.ToCubeString(lut);
        var parsed = CubeParser.Parse(text);
        Assert.Equal(2, parsed.Size);
        Assert.Equal("a LUT_3D_SIZE 99", parsed.Title);
    }

    [Fact]
    public void RoundTrip_TitleWithHash()
    {
        var lut = new Lut3D(2, Enumerable.Repeat(0.5f, 24).ToArray(), title: "Look #5");
        var parsed = CubeParser.Parse(LutWriter.ToCubeString(lut));
        Assert.Equal("Look #5", parsed.Title);
    }
}
