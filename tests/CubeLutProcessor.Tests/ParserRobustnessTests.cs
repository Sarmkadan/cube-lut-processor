using System.Globalization;
using System.Text;

namespace CubeLutProcessor.Tests;

public class ParserRobustnessTests
{
    private const string CubeBody = """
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

    private const string ThreeDlBody = """
        Mesh 10 12
        0 1023
        0 0 0
        0 0 1023
        0 1023 0
        0 1023 1023
        1023 0 0
        1023 0 1023
        1023 1023 0
        1023 1023 1023
        """;

    private static string CubeBase(string header = "") =>
        header.Length == 0 ? CubeBody : header + "\n" + CubeBody;

    private static string ThreeDlBase => ThreeDlBody;

    [Fact]
    public void Cube_CrlfLineEndings_Parse()
    {
        var lut = CubeParser.Parse(CubeBase("TITLE \"x\"").Replace("\n", "\r\n", StringComparison.Ordinal));
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(1f, 0f, 0f), lut[1, 0, 0]);
    }

    [Fact]
    public void Cube_MixedLineEndings_Parse()
    {
        string text = "LUT_3D_SIZE 2\r\n0 0 0\n1 0 0\r0 1 0\r\n1 1 0\r0 0 1\n1 0 1\r\n0 1 1\n1 1 1";
        var lut = CubeParser.Parse(text);
        Assert.Equal(2, lut.Size);
        Assert.Equal(new Rgb(0f, 1f, 1f), lut[0, 1, 1]);
    }

    [Fact]
    public void Cube_Utf8BomFile_Parses()
    {
        string path = TestLuts.TempPath(".cube");
        try
        {
            byte[] bom = Encoding.UTF8.GetPreamble();
            byte[] body = Encoding.UTF8.GetBytes(CubeBase("TITLE Bom"));
            File.WriteAllBytes(path, [.. bom, .. body]);
            var lut = CubeParser.ParseFile(path);
            Assert.Equal("Bom", lut.Title);
            Assert.Equal(2, lut.Size);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Cube_Utf8BomInText_Parses()
    {
        var lut = CubeParser.Parse("\uFEFF" + CubeBase());
        Assert.Equal(2, lut.Size);
    }

    [Fact]
    public void ThreeDl_Utf8BomInText_Parses()
    {
        var lut = ThreeDlParser.Parse("\uFEFF3DMESH\n" + ThreeDlBase);
        Assert.Equal(2, lut.Size);
    }

    [Fact]
    public void Cube_TabsBetweenNumbersAndKeywords_Parse()
    {
        string text = "LUT_3D_SIZE\t2\n0\t0\t0\n1\t0\t0\n0\t1\t0\n1\t1\t0\n0\t0\t1\n1\t0\t1\n0\t1\t1\n1\t1\t1\n";
        var lut = CubeParser.Parse(text);
        Assert.Equal(new Rgb(1f, 1f, 1f), lut[1, 1, 1]);
    }

    [Fact]
    public void Cube_UnquotedTitle_IsReadToEndOfLine()
    {
        var lut = CubeParser.Parse("TITLE My Film Look\n" + CubeBase());
        Assert.Equal("My Film Look", lut.Title);
    }

    [Fact]
    public void Cube_UnquotedTitleWithHash_StopsAtHash()
    {
        var lut = CubeParser.Parse("TITLE Warm # comment\n" + CubeBase());
        Assert.Equal("Warm", lut.Title);
    }

    [Fact]
    public void Cube_QuotedTitleWithHash_KeepsHash()
    {
        var lut = CubeParser.Parse("TITLE \"Look #2\"\n" + CubeBase());
        Assert.Equal("Look #2", lut.Title);
    }

    [Fact]
    public void Cube_Size1_IsRejected() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("LUT_3D_SIZE 1\n0 0 0\n"));

    [Fact]
    public void Cube_Size257_IsRejected() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("LUT_3D_SIZE 257\n0 0 0\n"));

    [Fact]
    public void Cube_DuplicateSize_IsRejected()
    {
        string text = "LUT_3D_SIZE 2\nLUT_3D_SIZE 3\n" + string.Join('\n', Enumerable.Repeat("0 0 0", 27));
        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));
        Assert.Equal(2, ex.LineNumber);
    }

    [Fact]
    public void Cube_DuplicateSizeSameValue_IsRejected() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse(CubeBase("LUT_3D_SIZE 2")));

    [Fact]
    public void Cube_KeywordAfterData_IsRejected()
    {
        var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(CubeBase() + "\nTITLE late\n"));
        Assert.Equal(10, ex.LineNumber);
    }

    [Fact]
    public void Cube_KeywordAfterPartialData_IsRejected() =>
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("LUT_3D_SIZE 2\n0 0 0\nDOMAIN_MAX 1 1 1\n"));

    [Fact]
    public void Cube_ExponentNotation_Parses()
    {
        string text = "LUT_3D_SIZE 2\n1e-3 0 0\n1.0E+0 0 0\n0 1e0 0\n0 0 1E-1\n0 0 0\n0 0 0\n0 0 0\n0 0 0\n";
        var lut = CubeParser.Parse(text);
        Assert.Equal(0.001f, lut[0, 0, 0].R, 7);
        Assert.Equal(1f, lut[1, 0, 0].R, 6);
        Assert.Equal(1f, lut[0, 1, 0].G, 6);
        Assert.Equal(0.1f, lut[1, 1, 0].B, 6);
    }

    [Fact]
    public void Cube_CommaDecimal_IsRejectedRegardlessOfCulture()
    {
        string text = "LUT_3D_SIZE 2\n1,5 0 0\n" + string.Join('\n', Enumerable.Repeat("0 0 0", 7));
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var ex = Assert.Throws<LutFormatException>(() => CubeParser.Parse(text));
            Assert.Equal(2, ex.LineNumber);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Cube_EmptyFile_IsRejected()
    {
        Assert.Throws<LutFormatException>(() => CubeParser.Parse(string.Empty));
        Assert.Throws<LutFormatException>(() => CubeParser.Parse("\n\n   \n# only comments\n"));
    }

    [Fact]
    public void ThreeDl_EmptyFile_IsRejected()
    {
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(string.Empty));
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse("3DMESH\n"));
    }

    [Fact]
    public void ThreeDl_MeshDisagreesWithRowCount_IsRejected()
    {
        // Mesh says 2^3 = 8 rows, but nine rows follow.
        string text = ThreeDlBase + "\n0 0 0\n";
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
    }

    [Fact]
    public void ThreeDl_MeshLargerThanRowCount_IsRejected()
    {
        // Mesh says size 4 (64 rows) but only 8 rows follow.
        string text = "0 341 682 1023\n" + string.Join('\n', ThreeDlBase.Split('\n')[^8..]);
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
    }

    [Fact]
    public void ThreeDl_NegativeValue_IsRejected()
    {
        string text = ThreeDlBase.Replace("1023 1023 1023", "1023 -1 1023", StringComparison.Ordinal);
        var ex = Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
        Assert.Equal(10, ex.LineNumber);
    }

    [Fact]
    public void ThreeDl_NegativeMeshValue_IsRejected()
    {
        string text = ThreeDlBase.Replace("Mesh 10 12\n0 1023\n", "Mesh 10 12\n-1 1023\n", StringComparison.Ordinal);
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
    }

    [Fact]
    public void ThreeDl_KeywordAfterData_IsRejected()
    {
        // A late "Mesh" line would silently change the output depth of already-read data.
        string text = ThreeDlBase + "\nMesh 10 16\n";
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(text));
    }

    [Fact]
    public void ThreeDl_HeaderAfterData_IsRejected() =>
        Assert.Throws<LutFormatException>(() => ThreeDlParser.Parse(ThreeDlBase + "\n3DMESH\n"));

    [Fact]
    public void MutatedInput_NeverThrowsNonFormatException()
    {
        const int iterations = 2000;
        var rng = new Random(20261211);
        string[] bases = [CubeBase("TITLE \"Base\""), ThreeDlBase];
        string[] junk = ["TITLE", "TITLE \"", "LUT_3D_SIZE 2", "LUT_3D_SIZE 300", "LUT_3D_SIZE", "Mesh 1 2", "3DMESH", "-1", "1e5", "nan", "#", "\"", "\t", "\r", "1,5", "DOMAIN_MIN 1 1 1", "DOMAIN_MAX 0 0 0"];
        const string alphabet = "0123456789.-+eE,# \t\r\n\"\uFEFFxA\0";

        for (int i = 0; i < iterations; i++)
        {
            string source = bases[i % bases.Length];
            string mutated = Mutate(source, rng, alphabet, junk);
            bool cube = i % bases.Length == 0;
            Exception? failure = Record.Exception(() => { _ = cube ? CubeParser.Parse(mutated) : ThreeDlParser.Parse(mutated); });
            if (failure != null && failure is not LutFormatException)
            {
                Assert.Fail($"Iteration {i} ({(cube ? "cube" : "3dl")}) threw {failure.GetType().Name}: {failure.Message}\nInput:\n{mutated}");
            }
        }
    }

    private static string Mutate(string source, Random rng, string alphabet, string[] junk)
    {
        string text = source;
        int ops = 1 + rng.Next(3);
        for (int k = 0; k < ops; k++)
        {
            var lines = text.Split('\n').ToList();
            int line = rng.Next(lines.Count);
            switch (rng.Next(9))
            {
                case 0 when text.Length > 0:
                    text = text.Remove(rng.Next(text.Length), 1);
                    break;
                case 1:
                    text = text.Insert(rng.Next(text.Length + 1), alphabet[rng.Next(alphabet.Length)].ToString());
                    break;
                case 2 when text.Length > 0:
                    text = text.Remove(rng.Next(text.Length), 1).Insert(rng.Next(text.Length), alphabet[rng.Next(alphabet.Length)].ToString());
                    break;
                case 3:
                    lines.RemoveAt(line);
                    text = string.Join('\n', lines);
                    break;
                case 4:
                    lines.Insert(line, lines[line]);
                    text = string.Join('\n', lines);
                    break;
                case 5:
                    (lines[line], lines[rng.Next(lines.Count)]) = (lines[rng.Next(lines.Count)], lines[line]);
                    text = string.Join('\n', lines);
                    break;
                case 6:
                    text = text[..rng.Next(text.Length + 1)];
                    break;
                case 7:
                    lines.Insert(line, junk[rng.Next(junk.Length)]);
                    text = string.Join('\n', lines);
                    break;
                default:
                    lines[line] = junk[rng.Next(junk.Length)] + " " + lines[line];
                    text = string.Join('\n', lines);
                    break;
            }
        }

        return text;
    }
}
