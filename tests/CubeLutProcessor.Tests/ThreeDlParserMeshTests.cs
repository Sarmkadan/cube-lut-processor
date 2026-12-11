namespace CubeLutProcessor.Tests;

public class ThreeDlParserMeshTests
{
    // Blue varies fastest, then green, then red; values are 0, 512 and 1023.
    private static IEnumerable<string> Lattice3Rows()
    {
        int[] levels = [0, 512, 1023];
        foreach (int r in levels)
        {
            foreach (int g in levels)
            {
                foreach (int b in levels)
                {
                    yield return $"{r} {g} {b}";
                }
            }
        }
    }

    [Fact]
    public void Parse_SizeThreeMesh_IsRecognised()
    {
        string text = string.Join('\n', ["0 512 1023", .. Lattice3Rows()]);
        var lut = ThreeDlParser.Parse(text);
        Assert.Equal(3, lut.Size);
        Assert.Equal(1f, lut[2, 2, 2].R, 5);
        Assert.Equal(1f, lut[2, 2, 2].G, 5);
        Assert.Equal(1f, lut[2, 2, 2].B, 5);
    }

    [Fact]
    public void Parse_InlineComment_IsIgnored()
    {
        string text = """
            0 1023
            0 0 0 # black
            0 0 1023
            0 1023 0
            0 1023 1023
            1023 0 0
            1023 0 1023
            1023 1023 0
            1023 1023 1023
            """;
        var lut = ThreeDlParser.Parse(text);
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(0f, 0f, 0f), lut[0, 0, 0]);
        Assert.Equal(new Rgb(1f, 1f, 1f), lut[1, 1, 1]);
    }

    [Fact]
    public void Parse_NonAscendingMesh_Throws()
    {
        string text = string.Join('\n', ["1023 0", .. Lattice3Rows().Take(8)]);
        var ex = Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
        Assert.Equal(1, ex.LineNumber);
    }

    [Fact]
    public void Parse_TwentySevenRowsNoMesh_StillSizeThree()
    {
        var lut = ThreeDlParser.Parse(string.Join('\n', Lattice3Rows()));
        Assert.Equal(3, lut.Size);
    }
}
