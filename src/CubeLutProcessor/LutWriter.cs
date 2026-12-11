using System.Globalization;
using System.Numerics;

namespace CubeLutProcessor;

/// <summary>Serialises <see cref="Lut3D"/> instances to <c>.cube</c> and <c>.3dl</c>.</summary>
public static class LutWriter
{
    public static void WriteCube(Lut3D lut, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentNullException.ThrowIfNull(writer);
        var inv = CultureInfo.InvariantCulture;
        if (!string.IsNullOrEmpty(lut.Title))
        {
            writer.Write("TITLE \"");
            writer.Write(SanitizeTitle(lut.Title));
            writer.Write("\"\n");
        }

        writer.Write(string.Create(inv, $"LUT_3D_SIZE {lut.Size}\n"));
        if (lut.DomainMin != new Rgb(0f, 0f, 0f) || lut.DomainMax != new Rgb(1f, 1f, 1f))
        {
            writer.Write(string.Create(inv, $"DOMAIN_MIN {F(lut.DomainMin.R)} {F(lut.DomainMin.G)} {F(lut.DomainMin.B)}\n"));
            writer.Write(string.Create(inv, $"DOMAIN_MAX {F(lut.DomainMax.R)} {F(lut.DomainMax.G)} {F(lut.DomainMax.B)}\n"));
        }

        var d = lut.Data;
        for (int i = 0; i < d.Length; i += 3)
        {
            writer.Write(F(d[i]));
            writer.Write(' ');
            writer.Write(F(d[i + 1]));
            writer.Write(' ');
            writer.Write(F(d[i + 2]));
            writer.Write('\n');
        }
    }

    /// <summary>
    /// Writes a .3dl with a 10-bit input mesh and integer output scaled to <paramref name="outputMax"/>.
    /// When <paramref name="outputMax"/> + 1 and <c>Size - 1</c> are both powers of two, a <c>3DMESH</c> line and
    /// a <c>Mesh</c> header recording the bit depths are written first so that readers keep the output scale.
    /// </summary>
    public static void Write3dl(Lut3D lut, TextWriter writer, int outputMax = 4095)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentOutOfRangeException.ThrowIfLessThan(outputMax, 1);
        int n = lut.Size;
        if (BitOperations.IsPow2((uint)outputMax + 1) && BitOperations.IsPow2((uint)(n - 1)))
        {
            writer.Write("3DMESH\n");
            writer.Write(string.Create(CultureInfo.InvariantCulture, $"Mesh {BitOperations.Log2((uint)(n - 1))} {BitOperations.Log2((uint)outputMax + 1)}\n"));
        }

        var mesh = new string[n];
        for (int i = 0; i < n; i++)
        {
            mesh[i] = ((int)Math.Round(i * 1023.0 / (n - 1))).ToString(CultureInfo.InvariantCulture);
        }

        writer.Write(string.Join(' ', mesh));
        writer.Write('\n');
        for (int r = 0; r < n; r++)
        {
            for (int g = 0; g < n; g++)
            {
                for (int b = 0; b < n; b++)
                {
                    var c = lut[r, g, b];
                    writer.Write(string.Create(CultureInfo.InvariantCulture, $"{Q(c.R, outputMax)} {Q(c.G, outputMax)} {Q(c.B, outputMax)}\n"));
                }
            }
        }
    }

    // Control characters would break the single-line TITLE header, so they become spaces.
    private static string SanitizeTitle(string title)
    {
        char[] chars = title.Replace("\"", "'", StringComparison.Ordinal).ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] < ' ')
            {
                chars[i] = ' ';
            }
        }

        return new string(chars);
    }

    public static string ToCubeString(Lut3D lut)
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        WriteCube(lut, sw);
        return sw.ToString();
    }

    private static string F(float v)
    {
        var inv = CultureInfo.InvariantCulture;
        if (!float.IsFinite(v))
        {
            return v.ToString(inv);
        }

        // "R" is the shortest string that parses back to the same float, but it may use exponent notation
        // (e.g. "1E-08"), which some hosts reject. Expand it to fixed notation by moving the decimal point.
        string s = v.ToString("R", inv);
        int e = s.IndexOf('E');
        if (e < 0)
        {
            return s.Contains('.', StringComparison.Ordinal) ? s : s + ".0";
        }

        string mantissa = s[..e];
        int exponent = int.Parse(s[(e + 1)..], NumberStyles.AllowLeadingSign, inv);
        bool negative = mantissa[0] == '-';
        if (negative)
        {
            mantissa = mantissa[1..];
        }

        int dot = mantissa.IndexOf('.', StringComparison.Ordinal);
        string digits = dot < 0 ? mantissa : mantissa.Remove(dot, 1);
        int pointPos = (dot < 0 ? mantissa.Length : dot) + exponent;
        string body;
        if (pointPos <= 0)
        {
            body = "0." + new string('0', -pointPos) + digits;
        }
        else if (pointPos >= digits.Length)
        {
            body = digits + new string('0', pointPos - digits.Length) + ".0";
        }
        else
        {
            body = digits[..pointPos] + "." + digits[pointPos..];
        }

        return negative ? "-" + body : body;
    }

    private static int Q(float v, int max)
    {
        if (float.IsNaN(v))
        {
            return 0;
        }

        return (int)Math.Round(Math.Clamp(v, 0f, 1f) * max);
    }
}
