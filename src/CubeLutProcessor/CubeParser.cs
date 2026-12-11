using System.Globalization;

namespace CubeLutProcessor;

/// <summary>Parses Adobe/Resolve style <c>.cube</c> 3D LUT files.</summary>
public static class CubeParser
{
    public static Lut3D ParseFile(string path)
    {
        using var reader = new StreamReader(path);
        return Parse(reader);
    }

    public static Lut3D Parse(string text)
    {
        using var reader = new StringReader(text);
        return Parse(reader);
    }

    public static Lut3D Parse(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        string? title = null;
        int size = 0;
        Rgb min = new(0f, 0f, 0f);
        Rgb max = new(1f, 1f, 1f);
        float[]? data = null;
        int count = 0;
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
            // TITLE is parsed before comment stripping so a '#' inside a quoted title survives.
            if (!IsTitleLine(trimmed))
            {
                int hash = trimmed.IndexOf('#', StringComparison.Ordinal);
                if (hash >= 0)
                {
                    trimmed = trimmed[..hash].Trim();
                }
            }

            if (trimmed.Length == 0)
            {
                continue;
            }

            char first = trimmed[0];
            if (char.IsLetter(first) && !IsNumericToken(trimmed))
            {
                if (data != null && count > 0)
                {
                    throw new LutFormatException("Keyword found after table data started.", lineNumber);
                }

                string[] parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0].ToUpperInvariant())
                {
                    case "TITLE":
                        title = ParseTitle(trimmed);
                        break;
                    case "LUT_3D_SIZE":
                        if (data != null)
                        {
                            throw new LutFormatException("Duplicate LUT_3D_SIZE.", lineNumber);
                        }

                        if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out size))
                        {
                            throw new LutFormatException("LUT_3D_SIZE requires one integer.", lineNumber);
                        }

                        if (size < Lut3D.MinSize || size > Lut3D.MaxSize)
                        {
                            throw new LutFormatException($"LUT_3D_SIZE {size} is outside {Lut3D.MinSize}..{Lut3D.MaxSize}.", lineNumber);
                        }

                        data = new float[size * size * size * 3];
                        break;
                    case "DOMAIN_MIN":
                        min = ParseTriple(parts, 1, lineNumber, "DOMAIN_MIN");
                        break;
                    case "DOMAIN_MAX":
                        max = ParseTriple(parts, 1, lineNumber, "DOMAIN_MAX");
                        break;
                    case "LUT_1D_SIZE":
                    case "LUT_1D_INPUT_RANGE":
                        throw new LutFormatException("1D LUTs are not supported; expected a 3D LUT.", lineNumber);
                    case "LUT_3D_INPUT_RANGE":
                        if (parts.Length != 3)
                        {
                            throw new LutFormatException("LUT_3D_INPUT_RANGE requires two numbers.", lineNumber);
                        }

                        float lo = ParseFloat(parts[1], lineNumber);
                        float hi = ParseFloat(parts[2], lineNumber);
                        min = new Rgb(lo, lo, lo);
                        max = new Rgb(hi, hi, hi);
                        break;
                    default:
                        // Unknown vendor keywords are ignored, as most hosts do.
                        break;
                }

                continue;
            }

            if (data == null)
            {
                throw new LutFormatException("Table data found before LUT_3D_SIZE.", lineNumber);
            }

            string[] values = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (count * 3 >= data.Length)
            {
                throw new LutFormatException($"Too many table rows; expected {size * size * size}.", lineNumber);
            }

            var rgb = ParseTriple(values, 0, lineNumber, "table row");
            data[count * 3] = rgb.R;
            data[(count * 3) + 1] = rgb.G;
            data[(count * 3) + 2] = rgb.B;
            count++;
        }

        if (data == null)
        {
            throw new LutFormatException("Missing LUT_3D_SIZE.");
        }

        if (count * 3 != data.Length)
        {
            throw new LutFormatException($"Expected {size * size * size} table rows but found {count}.");
        }

        if (!(min.R < max.R && min.G < max.G && min.B < max.B))
        {
            throw new LutFormatException("DOMAIN_MIN must be strictly less than DOMAIN_MAX on every channel.");
        }

        return new Lut3D(size, data, min, max, title);
    }

    private static bool IsTitleLine(string trimmed)
    {
        int end = trimmed.IndexOfAny([' ', '\t']);
        string keyword = end < 0 ? trimmed : trimmed[..end];
        return keyword.Equals("TITLE", StringComparison.OrdinalIgnoreCase);
    }

    // Quoted: everything up to the last '"' (a trailing comment is dropped).
    // Unquoted: everything up to the first '#'.
    private static string ParseTitle(string line)
    {
        string rest = line[5..].Trim();
        if (rest.StartsWith('"'))
        {
            int close = rest.LastIndexOf('"');
            if (close > 0)
            {
                return rest[1..close];
            }
        }

        int hash = rest.IndexOf('#', StringComparison.Ordinal);
        if (hash >= 0)
        {
            rest = rest[..hash];
        }

        return rest.Trim();
    }

    private static Rgb ParseTriple(string[] parts, int start, int lineNumber, string what)
    {
        if (parts.Length - start != 3)
        {
            throw new LutFormatException($"{what} requires exactly three numbers.", lineNumber);
        }

        return new Rgb(ParseFloat(parts[start], lineNumber), ParseFloat(parts[start + 1], lineNumber), ParseFloat(parts[start + 2], lineNumber));
    }

    private static bool IsNumericToken(string line)
    {
        int end = line.IndexOfAny([' ', '\t']);
        string token = end < 0 ? line : line[..end];
        return TryParseFloatToken(token, out _);
    }

    // float.TryParse plus the printf-style spellings written by C exporters:
    // nan, inf, infinity, optionally signed, case-insensitive.
    private static bool TryParseFloatToken(string token, out float value)
    {
        if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        bool signed = token.Length > 0 && token[0] is '+' or '-';
        bool negative = token.Length > 0 && token[0] == '-';
        string body = signed ? token[1..] : token;
        if (body.Equals("nan", StringComparison.OrdinalIgnoreCase))
        {
            value = float.NaN;
            return true;
        }

        if (body.Equals("inf", StringComparison.OrdinalIgnoreCase) || body.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            value = negative ? float.NegativeInfinity : float.PositiveInfinity;
            return true;
        }

        value = 0f;
        return false;
    }

    internal static float ParseFloat(string s, int lineNumber)
    {
        if (TryParseFloatToken(s, out float v))
        {
            return v;
        }

        throw new LutFormatException($"'{s}' is not a number.", lineNumber);
    }
}
