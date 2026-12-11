using System.Globalization;

namespace CubeLutProcessor;

/// <summary>
/// Parses Autodesk/Lustre style <c>.3dl</c> files: an optional input mesh line followed by
/// N^3 integer triples with blue varying fastest.
/// </summary>
public static class ThreeDlParser
{
    private static readonly int[] KnownDepths = [1023, 4095, 65535];

    public static Lut3D ParseFile(string path, int? outputMax = null)
    {
        using var reader = new StreamReader(path);
        return Parse(reader, outputMax);
    }

    public static Lut3D Parse(string text, int? outputMax = null)
    {
        using var reader = new StringReader(text);
        return Parse(reader, outputMax);
    }

    /// <param name="reader">Source text.</param>
    /// <param name="outputMax">Integer code value that maps to 1.0; when null, taken from a <c>Mesh</c> header or detected from the data.</param>
    public static Lut3D Parse(TextReader reader, int? outputMax = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        int meshCount = 0;
        int? meshOutputBits = null;
        var rows = new List<(int R, int G, int B)>();
        const long maxRows = (long)Lut3D.MaxSize * Lut3D.MaxSize * Lut3D.MaxSize;
        int lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            if (lineNumber == 1 && line.Length > 0 && line[0] == '\uFEFF')
            {
                line = line[1..];
            }

            string trimmed = line.Trim();
            int comment = trimmed.IndexOf('#');
            if (comment >= 0)
            {
                trimmed = trimmed[..comment].TrimEnd();
            }

            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                continue;
            }

            if (char.IsLetter(trimmed[0]) || trimmed.StartsWith("3DMESH", StringComparison.OrdinalIgnoreCase))
            {
                // Header keywords such as "3DMESH" are informational; "Mesh <inputBits> <outputBits>" gives the output depth.
                if (rows.Count > 0)
                {
                    throw new LutFormatException("Header keyword found after table data started.", lineNumber);
                }

                meshOutputBits = TryParseMeshOutputBits(trimmed) ?? meshOutputBits;
                continue;
            }

            string[] parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 && parts.Length > 1)
            {
                if (rows.Count > 0 || meshCount > 0)
                {
                    throw new LutFormatException("Unexpected mesh line inside table data.", lineNumber);
                }

                int[] mesh = new int[parts.Length];
                for (int k = 0; k < parts.Length; k++)
                {
                    mesh[k] = ParseInt(parts[k], lineNumber);
                    if (k > 0 && mesh[k] <= mesh[k - 1])
                    {
                        throw new LutFormatException("Mesh values must be strictly increasing.", lineNumber);
                    }
                }

                meshCount = parts.Length;
                continue;
            }

            if (parts.Length != 3)
            {
                throw new LutFormatException("Table row requires exactly three integers.", lineNumber);
            }

            if (rows.Count >= maxRows)
            {
                throw new LutFormatException($"More than {maxRows} table rows.", lineNumber);
            }

            rows.Add((ParseInt(parts[0], lineNumber), ParseInt(parts[1], lineNumber), ParseInt(parts[2], lineNumber)));
        }

        // A size-3 mesh line "a b c" has three numbers and is read as a data row by the loop above.
        if (rows.Count == 28 && meshCount == 0 && rows[0].R < rows[0].G && rows[0].G < rows[0].B)
        {
            meshCount = 3;
            rows.RemoveAt(0);
        }

        if (rows.Count == 0)
        {
            throw new LutFormatException("No table data found.");
        }

        int size = meshCount > 0 ? meshCount : (int)Math.Round(Math.Cbrt(rows.Count));
        if ((long)size * size * size != rows.Count)
        {
            throw new LutFormatException($"Found {rows.Count} rows, which does not match a {size}^3 lattice.");
        }

        if (size < Lut3D.MinSize || size > Lut3D.MaxSize)
        {
            throw new LutFormatException($"Lattice size {size} is outside {Lut3D.MinSize}..{Lut3D.MaxSize}.");
        }

        int maxValue = 0;
        foreach (var (r, g, b) in rows)
        {
            maxValue = Math.Max(maxValue, Math.Max(r, Math.Max(g, b)));
        }

        float scale = outputMax ?? (meshOutputBits is int bits ? (1 << bits) - 1 : DetectDepth(maxValue));
        var data = new float[rows.Count * 3];
        int i = 0;
        for (int r = 0; r < size; r++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int b = 0; b < size; b++)
                {
                    var row = rows[i++];
                    int o = (((b * size) + g) * size + r) * 3;
                    data[o] = row.R / scale;
                    data[o + 1] = row.G / scale;
                    data[o + 2] = row.B / scale;
                }
            }
        }

        return new Lut3D(size, data);
    }

    internal static int DetectDepth(int maxValue)
    {
        foreach (int depth in KnownDepths)
        {
            if (maxValue <= depth)
            {
                return depth;
            }
        }

        return maxValue;
    }

    /// <summary>Returns the output bit depth from a <c>Mesh &lt;inputBits&gt; &lt;outputBits&gt;</c> line, or null if it is not one or the depth is outside 1..16.</summary>
    private static int? TryParseMeshOutputBits(string line)
    {
        string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || !parts[0].Equals("Mesh", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
            || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int outputBits))
        {
            return null;
        }

        return outputBits is >= 1 and <= 16 ? outputBits : null;
    }

    private static int ParseInt(string s, int lineNumber)
    {
        if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
        {
            throw new LutFormatException($"'{s}' is not an integer.", lineNumber);
        }

        if (v < 0)
        {
            throw new LutFormatException($"Negative code value {v}.", lineNumber);
        }

        return v;
    }
}
