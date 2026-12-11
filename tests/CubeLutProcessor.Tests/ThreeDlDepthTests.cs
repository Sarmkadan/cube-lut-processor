using System.Globalization;

namespace CubeLutProcessor.Tests;

public class ThreeDlDepthTests
{
    private const string MeshHeaderText = """
        Mesh 1 12
        0 1023
        0 0 0
        0 0 800
        0 800 0
        0 800 800
        800 0 0
        800 0 800
        800 800 0
        800 800 800
        """;

    [Fact]
    public void RoundTrip_DarkLut_KeepsScale()
    {
        var lut = Lut3D.FromFunction(5, c => c * 0.2f);
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        LutWriter.Write3dl(lut, sw, 4095);
        var back = ThreeDlParser.Parse(sw.ToString());
        Assert.Equal(5, back.Size);
        for (int i = 0; i < lut.Data.Length; i++)
        {
            Assert.True(MathF.Abs(lut.Data[i] - back.Data[i]) <= 0.5f / 4095f + 1e-6f);
        }
    }

    [Fact]
    public void Parse_MeshHeader_OverridesDetection()
    {
        var lut = ThreeDlParser.Parse(MeshHeaderText);
        Assert.Equal(800f / 4095f, lut[1, 1, 1].R);
    }

    [Fact]
    public void Parse_ExplicitOutputMax_WinsOverHeader()
    {
        var lut = ThreeDlParser.Parse(MeshHeaderText, 1023);
        Assert.Equal(800f / 1023f, lut[1, 1, 1].R);
    }

    [Fact]
    public void Write3dl_Size17_EmitsMeshHeader()
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        LutWriter.Write3dl(Lut3D.Identity(17), sw, 4095);
        Assert.StartsWith("3DMESH\nMesh 4 12\n", sw.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Write3dl_Size6_OmitsHeader()
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        LutWriter.Write3dl(Lut3D.Identity(6), sw, 4095);
        Assert.DoesNotContain("3DMESH", sw.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Mesh", sw.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_TooManyRows_Throws() =>
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(new EndlessRowsReader()));

    private sealed class EndlessRowsReader : TextReader
    {
        public override string? ReadLine() => "0 0 0";
    }
}
