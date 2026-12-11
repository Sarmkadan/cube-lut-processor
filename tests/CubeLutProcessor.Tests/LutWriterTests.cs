using System.Globalization;
using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class LutWriterTests
{
    [Fact]
    public void WriteCube_NoTitleUnitDomain_WritesOnlySizeAndRows()
    {
        string output = LutWriter.ToCubeString(Lut3D.Identity(2));
        string[] lines = Lines(output);

        Assert.Equal("LUT_3D_SIZE 2", lines[0]);
        Assert.DoesNotContain(lines, l => l.StartsWith("TITLE", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("DOMAIN", StringComparison.Ordinal));
        Assert.Equal(9, lines.Length);
    }

    [Fact]
    public void WriteCube_Title_IsQuotedAndInnerQuotesReplaced()
    {
        string output = LutWriter.ToCubeString(Lut3D.Identity(2, "My \"best\" look"));

        Assert.Contains(Lines(output), l => l == "TITLE \"My 'best' look\"");
    }

    [Fact]
    public void WriteCube_CustomDomain_WritesBothDomainLines()
    {
        var lut = Lut3D.FromFunction(2, c => c, new Rgb(-0.5f, 0f, 0f), new Rgb(2f, 1f, 1f));
        string[] lines = Lines(LutWriter.ToCubeString(lut));

        Assert.Contains(lines, l => l.StartsWith("DOMAIN_MIN -0.5 ", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("DOMAIN_MAX 2.0 ", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteCube_UsesLfLineEndings()
    {
        string output = LutWriter.ToCubeString(Lut3D.Identity(2, "Title"));

        Assert.DoesNotContain('\r', output);
    }

    [Fact]
    public void WriteCube_RowOrder_IsRedFastest()
    {
        string[] rows = DataRows(LutWriter.ToCubeString(Lut3D.Identity(2)));

        Assert.Equal(8, rows.Length);
        float[] second = ParseFloats(rows[1]);
        Assert.Equal(1f, second[0]);
        Assert.Equal(0f, second[1]);
        Assert.Equal(0f, second[2]);
    }

    [Fact]
    public void WriteCube_NullArguments_Throw()
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentNullException>(() => LutWriter.WriteCube(null!, sw));
        Assert.Throws<ArgumentNullException>(() => LutWriter.WriteCube(Lut3D.Identity(2), null!));
        Assert.Throws<ArgumentNullException>(() => LutWriter.ToCubeString(null!));
    }

    [Fact]
    public void Write3dl_MeshLine_Size5()
    {
        string output = Write3dl(Lut3D.Identity(5), 4095);

        Assert.Contains(Lines(output), l => l == "0 256 512 767 1023");
    }

    [Fact]
    public void Write3dl_RowOrder_IsBlueFastest()
    {
        string[] rows = Write3dlRows(Lut3D.Identity(2), 1023);

        Assert.True(rows.Length >= 3, $"Expected at least 3 data rows, got {rows.Length}");
        AssertRow(rows[0], 0f, 0f, 0f);
        AssertRow(rows[1], 0f, 0f, 1023f);
        AssertRow(rows[2], 0f, 1023f, 0f);
    }

    [Fact]
    public void Write3dl_ClampsAndHandlesNaN()
    {
        var lut = Lut3D.FromFunction(2, c =>
            c.R == 0f && c.G == 0f && c.B == 0f ? new Rgb(float.NaN, 1.7f, -0.3f) : c);

        string[] rows = Write3dlRows(lut, 4095);

        AssertRow(rows[0], 0f, 4095f, 0f);
    }

    [Fact]
    public void Write3dl_CustomOutputMax_ScalesCodes()
    {
        string[] rows = Write3dlRows(Lut3D.Identity(2), 65535);

        AssertRow(rows[^1], 65535f, 65535f, 65535f);
    }

    [Fact]
    public void Write3dl_OutputMaxZero_Throws()
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentOutOfRangeException>(() => LutWriter.Write3dl(Lut3D.Identity(2), sw, 0));
    }

    [Fact]
    public void ToCubeString_UnderGermanCulture_UsesDots()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string output = LutWriter.ToCubeString(TestLuts.Gain(2, 0.5f));

            Assert.Contains("0.5", output, StringComparison.Ordinal);
            Assert.DoesNotContain(',', output);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    private static string Write3dl(Lut3D lut, int outputMax)
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        LutWriter.Write3dl(lut, sw, outputMax);
        return sw.ToString();
    }

    // Data rows of a .cube file: exactly three numeric tokens.
    private static string[] DataRows(string output) =>
        Lines(output).Where(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == 3
            && l.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(IsNumber)).ToArray();

    // Data rows of a .3dl file: three-token lines that follow the mesh line, which is located by content
    // (the line made of exactly `size` integers) rather than by its index.
    private static string[] Write3dlRows(Lut3D lut, int outputMax)
    {
        string[] lines = Lines(Write3dl(lut, outputMax));
        int mesh = Array.FindIndex(lines, l => IsIntegerList(l, lut.Size));
        Assert.True(mesh >= 0, "Mesh line not found.");
        return lines.Skip(mesh + 1)
            .Where(l => IsIntegerList(l, 3))
            .ToArray();
    }

    private static bool IsIntegerList(string line, int count)
    {
        string[] tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length == count && tokens.All(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    private static bool IsNumber(string token) =>
        float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    private static void AssertRow(string line, float r, float g, float b)
    {
        float[] v = ParseFloats(line);
        Assert.Equal(3, v.Length);
        Assert.Equal(r, v[0]);
        Assert.Equal(g, v[1]);
        Assert.Equal(b, v[2]);
    }

    private static float[] ParseFloats(string line) =>
        line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => float.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();
}
