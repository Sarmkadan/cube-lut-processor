using System.Text;

namespace CubeLutProcessor.Tests;

// Pins .cube dialect features written by real-world exporters (Resolve, Adobe, FFmpeg, Lattice, hand-written)
// so that parser rewrites cannot silently drop them.
public class CubeDialectTests
{
    private const string IdentityRows = "0 0 0\n1 0 0\n0 1 0\n1 1 0\n0 0 1\n1 0 1\n0 1 1\n1 1 1";

    // Size-2 file body: the given header lines followed by the 8 identity rows.
    private static string Cube(string header, string rows = IdentityRows) => header + "\n" + rows;

    private static void WriteAndParseFile(string text, Encoding encoding, Action<Lut3D> assert)
    {
        string path = TestLuts.TempPath(".cube");
        try
        {
            File.WriteAllText(path, text, encoding);
            assert(CubeParser.ParseFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void AssertIdentity2(Lut3D lut)
    {
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(0f, 0f, 0f), lut[0, 0, 0]);
        Assert.Equal(new Rgb(1f, 0f, 0f), lut[1, 0, 0]);
        Assert.Equal(new Rgb(0f, 1f, 0f), lut[0, 1, 0]);
        Assert.Equal(new Rgb(1f, 1f, 1f), lut[1, 1, 1]);
    }

    [Fact]
    public void Parse_CrLfLineEndings()
    {
        string text = Cube("TITLE \"crlf\"\nLUT_3D_SIZE 2").Replace("\n", "\r\n", StringComparison.Ordinal);

        var lut = CubeParser.Parse(text);

        AssertIdentity2(lut);
        Assert.Equal("crlf", lut.Title);
    }

    [Fact]
    public void Parse_TabsAndRepeatedSpaces()
    {
        string text = "\tLUT_3D_SIZE\t2  \n" +
                      "0\t0   0\n" +
                      "  1  0\t0  \n" +
                      "0 1 0\n" +
                      "1\t1 0\n" +
                      "0\t0\t1\n" +
                      "1   0 1\n" +
                      "0 1      1\n" +
                      "1 1 1\n";

        AssertIdentity2(CubeParser.Parse(text));
    }

    [Fact]
    public void Parse_NoTrailingNewline()
    {
        string text = Cube("LUT_3D_SIZE 2");
        Assert.False(text.EndsWith('\n'));

        AssertIdentity2(CubeParser.Parse(text));
    }

    [Fact]
    public void Parse_LeadingBlankLinesAndCommentOnlyLines()
    {
        string text = "\n\n   \n# exporter banner\n\t# indented comment\n" +
                      "LUT_3D_SIZE 2 # size\n" +
                      "# between header and data\n" +
                      IdentityRows + "\n\n# trailing comment\n\n";

        AssertIdentity2(CubeParser.Parse(text));
    }

    [Fact]
    public void Parse_LowercaseKeywords()
    {
        string text = Cube("lut_3d_size 2\ntitle \"x\"\ndomain_min 0 0 0");

        var lut = CubeParser.Parse(text);

        AssertIdentity2(lut);
        Assert.Equal("x", lut.Title);
        Assert.Equal(new Rgb(0f, 0f, 0f), lut.DomainMin);
        Assert.Equal(new Rgb(1f, 1f, 1f), lut.DomainMax);
    }

    [Fact]
    public void Parse_UnknownKeywordIgnored()
    {
        string text = Cube("LUT_3D_SIZE 2\nLUT_IN_VIDEO_RANGE 0 1\nDOMAIN_MIN 0 0 0\nDOMAIN_MAX 1 1 1\nFOO 1 2 3");

        AssertIdentity2(CubeParser.Parse(text));
    }

    [Fact]
    public void Parse_NumberForms()
    {
        string rows = "+0.5 .5 5.\n" +
                      "1e-3 1E2 -0\n" +
                      "0 0 1\n1 0 1\n0 1 1\n1 1 1\n0 0 0\n1 1 0";

        var lut = CubeParser.Parse(Cube("LUT_3D_SIZE 2", rows));

        TestLuts.AssertClose(new Rgb(0.5f, 0.5f, 5f), lut[0, 0, 0]);
        TestLuts.AssertClose(new Rgb(1e-3f, 100f, 0f), lut[1, 0, 0]);
    }

    [Fact]
    public void Parse_DomainBeforeSize_And_AfterSize()
    {
        string before = Cube("DOMAIN_MIN 0 0 0\nDOMAIN_MAX 2 2 2\nLUT_3D_SIZE 2");
        string after = Cube("LUT_3D_SIZE 2\nDOMAIN_MIN 0 0 0\nDOMAIN_MAX 2 2 2");
        string reversed = Cube("DOMAIN_MAX 2 2 2\nDOMAIN_MIN 0 0 0\nLUT_3D_SIZE 2");

        foreach (string text in new[] { before, after, reversed })
        {
            var lut = CubeParser.Parse(text);
            Assert.Equal(2, lut.Size);
            TestLuts.AssertClose(new Rgb(0f, 0f, 0f), lut.DomainMin);
            TestLuts.AssertClose(new Rgb(2f, 2f, 2f), lut.DomainMax);
        }
    }

    [Fact]
    public void Parse_InputRangeKeyword_SetsUniformDomain()
    {
        var lut = CubeParser.Parse(Cube("LUT_3D_SIZE 2\nLUT_3D_INPUT_RANGE -0.5 1.5"));

        TestLuts.AssertClose(new Rgb(-0.5f, -0.5f, -0.5f), lut.DomainMin);
        TestLuts.AssertClose(new Rgb(1.5f, 1.5f, 1.5f), lut.DomainMax);
    }

    [Fact]
    public void ParseFile_Utf8Bom()
    {
        string text = Cube("TITLE \"bom\"\nLUT_3D_SIZE 2");

        WriteAndParseFile(text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), lut =>
        {
            AssertIdentity2(lut);
            Assert.Equal("bom", lut.Title);
        });
    }

    [Fact]
    public void ParseFile_Utf16LeWithBom()
    {
        string text = Cube("TITLE \"wide\"\nLUT_3D_SIZE 2");

        WriteAndParseFile(text, Encoding.Unicode, lut =>
        {
            AssertIdentity2(lut);
            Assert.Equal("wide", lut.Title);
        });
    }

    [Fact]
    public void ParseFile_Latin1TitleDoesNotThrow()
    {
        string text = Cube("TITLE \"Café\"\nLUT_3D_SIZE 2");

        WriteAndParseFile(text, Encoding.Latin1, lut =>
        {
            AssertIdentity2(lut);
            Assert.NotNull(lut.Title);
            Assert.StartsWith("Caf", lut.Title, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Parse_FourNumbersInRow_ThrowsWithLineNumber()
    {
        // Line 1 is the size, line 4 is the third data row.
        string text = Cube("LUT_3D_SIZE 2", "0 0 0\n1 0 0\n0 1 0 0\n1 1 0\n0 0 1\n1 0 1\n0 1 1\n1 1 1");

        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));

        Assert.Equal(4, ex.LineNumber);
    }

    [Fact]
    public void Parse_KeywordAfterData_Throws()
    {
        string text = Cube("LUT_3D_SIZE 2", IdentityRows + "\nTITLE late");

        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));

        Assert.Contains("Keyword found after table data", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_ExtraRows_ThrowsTooManyRows()
    {
        string text = Cube("LUT_3D_SIZE 2", IdentityRows + "\n0 0 0");

        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));

        Assert.Contains("Too many table rows", ex.Message, StringComparison.Ordinal);
    }
}
