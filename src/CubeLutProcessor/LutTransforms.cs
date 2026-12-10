namespace CubeLutProcessor;

/// <summary>Chains several LUTs into a single equivalent LUT.</summary>
public static class LutComposer
{
    /// <summary>
    /// Builds a LUT equivalent to applying <paramref name="luts"/> in order. The result uses the
    /// domain of the first LUT and <paramref name="size"/> (default: largest input size).
    /// </summary>
    public static Lut3D Compose(IReadOnlyList<Lut3D> luts, int? size = null, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(luts);
        if (luts.Count == 0)
        {
            throw new ArgumentException("At least one LUT is required.", nameof(luts));
        }

        var interp = Interpolator.For(mode);
        int n = size ?? luts.Max(l => l.Size);
        var first = luts[0];
        return Lut3D.FromFunction(
            n,
            c =>
            {
                foreach (var lut in luts)
                {
                    c = interp.Sample(lut, c);
                }

                return c;
            },
            first.DomainMin,
            first.DomainMax,
            first.Title);
    }

    public static Lut3D Compose(Lut3D first, Lut3D second, int? size = null, InterpolationMode mode = InterpolationMode.Tetrahedral) =>
        Compose([first, second], size, mode);
}

/// <summary>Resamples a LUT to a different lattice size.</summary>
public static class LutResizer
{
    public static Lut3D Resize(Lut3D lut, int size, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(lut);
        var interp = Interpolator.For(mode);
        return Lut3D.FromFunction(size, c => interp.Sample(lut, c), lut.DomainMin, lut.DomainMax, lut.Title);
    }
}

/// <summary>
/// Approximates the inverse of a LUT by per-lattice-point fixed-point iteration.
/// Works well for monotonic, smooth grades; non-invertible LUTs yield a best-effort result.
/// </summary>
public static class LutInverter
{
    public static Lut3D Invert(Lut3D lut, int? size = null, int iterations = 40, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        var interp = Interpolator.For(mode);
        var min = lut.DomainMin;
        var max = lut.DomainMax;
        return Lut3D.FromFunction(
            size ?? lut.Size,
            target =>
            {
                var x = target.Clamp(min, max);
                for (int i = 0; i < iterations; i++)
                {
                    var err = target - interp.Sample(lut, x);
                    if (MathF.Abs(err.R) + MathF.Abs(err.G) + MathF.Abs(err.B) < 1e-6f)
                    {
                        break;
                    }

                    x = (x + err).Clamp(min, max);
                }

                return x;
            },
            min,
            max,
            lut.Title is null ? null : lut.Title + " (inverse)");
    }
}
