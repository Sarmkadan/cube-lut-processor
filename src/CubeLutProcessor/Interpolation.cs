namespace CubeLutProcessor;

/// <summary>Interpolation strategy used to sample between lattice points.</summary>
public enum InterpolationMode
{
    Trilinear,
    Tetrahedral,
}

/// <summary>Samples a <see cref="Lut3D"/> at an arbitrary input colour.</summary>
public interface IInterpolator
{
    Rgb Sample(Lut3D lut, Rgb input);
}

/// <summary>Factory and shared helpers for interpolators.</summary>
public static class Interpolator
{
    public static IInterpolator Trilinear { get; } = new TrilinearInterpolator();

    public static IInterpolator Tetrahedral { get; } = new TetrahedralInterpolator();

    public static IInterpolator For(InterpolationMode mode) => mode switch
    {
        InterpolationMode.Trilinear => Trilinear,
        InterpolationMode.Tetrahedral => Tetrahedral,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown interpolation mode."),
    };

    /// <summary>Parses "trilinear"/"tri" or "tetrahedral"/"tetra" (case-insensitive).</summary>
    public static InterpolationMode ParseMode(string value) => value.ToUpperInvariant() switch
    {
        "TRI" or "TRILINEAR" => InterpolationMode.Trilinear,
        "TETRA" or "TETRAHEDRAL" => InterpolationMode.Tetrahedral,
        _ => throw new ArgumentException($"Unknown interpolation '{value}'. Use 'trilinear' or 'tetra'.", nameof(value)),
    };

    /// <summary>Maps one channel into lattice coordinates, returning the lower index and fraction.</summary>
    internal static void Locate(float value, float min, float max, int size, out int index, out float frac)
    {
        float t = (value - min) / (max - min);
        if (float.IsNaN(t))
        {
            t = 0f;
        }

        t = Math.Clamp(t, 0f, 1f) * (size - 1);
        index = (int)t;
        if (index >= size - 1)
        {
            index = size - 2;
        }

        frac = t - index;
    }
}

internal sealed class TrilinearInterpolator : IInterpolator
{
    public Rgb Sample(Lut3D lut, Rgb input)
    {
        int n = lut.Size;
        Interpolator.Locate(input.R, lut.DomainMin.R, lut.DomainMax.R, n, out int r0, out float fr);
        Interpolator.Locate(input.G, lut.DomainMin.G, lut.DomainMax.G, n, out int g0, out float fg);
        Interpolator.Locate(input.B, lut.DomainMin.B, lut.DomainMax.B, n, out int b0, out float fb);
        float[] d = lut.RawData;
        int strideG = n * 3;
        int strideB = n * n * 3;
        int o = lut.Offset(r0, g0, b0);
        Span<float> result = stackalloc float[3];
        for (int c = 0; c < 3; c++)
        {
            int p = o + c;
            float c000 = d[p];
            float c100 = d[p + 3];
            float c010 = d[p + strideG];
            float c110 = d[p + strideG + 3];
            float c001 = d[p + strideB];
            float c101 = d[p + strideB + 3];
            float c011 = d[p + strideB + strideG];
            float c111 = d[p + strideB + strideG + 3];
            float c00 = c000 + ((c100 - c000) * fr);
            float c10 = c010 + ((c110 - c010) * fr);
            float c01 = c001 + ((c101 - c001) * fr);
            float c11 = c011 + ((c111 - c011) * fr);
            float c0 = c00 + ((c10 - c00) * fg);
            float c1 = c01 + ((c11 - c01) * fg);
            result[c] = c0 + ((c1 - c0) * fb);
        }

        return new Rgb(result[0], result[1], result[2]);
    }
}

internal sealed class TetrahedralInterpolator : IInterpolator
{
    public Rgb Sample(Lut3D lut, Rgb input)
    {
        int n = lut.Size;
        Interpolator.Locate(input.R, lut.DomainMin.R, lut.DomainMax.R, n, out int r0, out float fr);
        Interpolator.Locate(input.G, lut.DomainMin.G, lut.DomainMax.G, n, out int g0, out float fg);
        Interpolator.Locate(input.B, lut.DomainMin.B, lut.DomainMax.B, n, out int b0, out float fb);

        var c000 = lut[r0, g0, b0];
        var c111 = lut[r0 + 1, g0 + 1, b0 + 1];
        Rgb result;
        if (fr > fg)
        {
            if (fg > fb)
            {
                var c100 = lut[r0 + 1, g0, b0];
                var c110 = lut[r0 + 1, g0 + 1, b0];
                result = c000 + ((c100 - c000) * fr) + ((c110 - c100) * fg) + ((c111 - c110) * fb);
            }
            else if (fr > fb)
            {
                var c100 = lut[r0 + 1, g0, b0];
                var c101 = lut[r0 + 1, g0, b0 + 1];
                result = c000 + ((c100 - c000) * fr) + ((c101 - c100) * fb) + ((c111 - c101) * fg);
            }
            else
            {
                var c001 = lut[r0, g0, b0 + 1];
                var c101 = lut[r0 + 1, g0, b0 + 1];
                result = c000 + ((c001 - c000) * fb) + ((c101 - c001) * fr) + ((c111 - c101) * fg);
            }
        }
        else
        {
            if (fb > fg)
            {
                var c001 = lut[r0, g0, b0 + 1];
                var c011 = lut[r0, g0 + 1, b0 + 1];
                result = c000 + ((c001 - c000) * fb) + ((c011 - c001) * fg) + ((c111 - c011) * fr);
            }
            else if (fb > fr)
            {
                var c010 = lut[r0, g0 + 1, b0];
                var c011 = lut[r0, g0 + 1, b0 + 1];
                result = c000 + ((c010 - c000) * fg) + ((c011 - c010) * fb) + ((c111 - c011) * fr);
            }
            else
            {
                var c010 = lut[r0, g0 + 1, b0];
                var c110 = lut[r0 + 1, g0 + 1, b0];
                result = c000 + ((c010 - c000) * fg) + ((c110 - c010) * fr) + ((c111 - c110) * fb);
            }
        }

        return result;
    }
}
