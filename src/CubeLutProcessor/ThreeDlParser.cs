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
    /// <param name="outputMax">Integer code value that maps to 1.0; detected from the data when null.</param>
    public static Lut3D Parse(TextReader reader, int? outputMax = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        int meshCount = 0;
        var rows = new List<(int R, int G, int B)>();
        int lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                continue;
            }

            if (char.IsLetter(trimmed[0]))
            {
                // Header keywords such as "3DMESH" or "Mesh 4 12" are informational.
                continue;
            }

            string[] parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 && parts.Length > 1)
            {
                if (rows.Count > 0 || meshCount > 0)
                {
                    throw new LutFormatException("Unexpected mesh line inside table data.", lineNumber);
                }

                foreach (string p in parts)
                {
                    ParseInt(p, lineNumber);
                }

                meshCount = parts.Length;
                continue;
            }

            if (parts.Length != 3)
            {
                throw new LutFormatException("Table row requires exactly three integers.", lineNumber);
            }

            rows.Add((ParseInt(parts[0], lineNumber), ParseInt(parts[1], lineNumber), ParseInt(parts[2], lineNumber)));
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

        float scale = outputMax ?? DetectDepth(maxValue);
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
