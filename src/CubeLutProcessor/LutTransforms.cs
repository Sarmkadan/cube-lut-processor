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
/// Outcome of <see cref="LutInverter.InvertWithStatistics"/>. Errors are the per-point residual
/// max channel |LUT(x) - target| in LUT output units, measured at the value stored in <see cref="Inverse"/>.
/// </summary>
/// <param name="Inverse">The inverse LUT, on the same domain as the source LUT.</param>
/// <param name="MaxError">Largest residual over all lattice points.</param>
/// <param name="MeanError">Mean residual over all lattice points.</param>
/// <param name="NonConvergedCount">
/// Points whose residual stayed above the convergence tolerance. Their stored values are the best
/// in-domain candidate found, not a solution; targets outside the LUT's reachable range land here.
/// </param>
public sealed record LutInversionResult(Lut3D Inverse, float MaxError, float MeanError, int NonConvergedCount);

/// <summary>
/// Inverts a LUT by solving LUT(x) = target at every lattice point of the output grid. Each solve is a
/// damped Newton iteration with a 3x3 finite-difference Jacobian taken from the same interpolator, and a
/// backtracking line search that keeps iterates inside the domain. When a solve does not converge, the
/// nearest coarse-grid sample of the LUT is tried as a seed and as a candidate.
/// </summary>
public static class LutInverter
{
    private const float ConvergenceTolerance = 1e-5f;
    private const float FiniteDifferenceScale = 1e-3f;
    private const float ArmijoFactor = 1e-4f;
    private const int MaxBacktracks = 20;
    private const int CoarseGridSize = 17;
    private const float SingularDeterminant = 1e-8f;

    public static Lut3D Invert(Lut3D lut, int? size = null, int iterations = 40, InterpolationMode mode = InterpolationMode.Tetrahedral) =>
        InvertWithStatistics(lut, size, iterations, mode).Inverse;

    /// <summary>
    /// Inverts <paramref name="lut"/> and reports residual statistics. <paramref name="iterations"/> caps the
    /// Newton steps per point and must be at least 1. Never throws on unreachable targets; check
    /// <see cref="LutInversionResult.NonConvergedCount"/> to see which points are best-effort.
    /// </summary>
    public static LutInversionResult InvertWithStatistics(Lut3D lut, int? size = null, int iterations = 40, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        var interp = Interpolator.For(mode);
        var min = lut.DomainMin;
        var max = lut.DomainMax;
        var coarse = BuildCoarseGrid(interp, lut, min, max);
        float maxError = 0f;
        double sumError = 0;
        int nonConverged = 0;
        var inverse = Lut3D.FromFunction(
            size ?? lut.Size,
            target =>
            {
                var (input, error) = SolvePoint(interp, lut, target, min, max, coarse, iterations);
                maxError = MathF.Max(maxError, error);
                sumError += error;
                if (!(error <= ConvergenceTolerance))
                {
                    nonConverged++;
                }

                return input;
            },
            min,
            max,
            lut.Title is null ? null : lut.Title + " (inverse)");
        float meanError = inverse.EntryCount == 0 ? 0f : (float)(sumError / inverse.EntryCount);
        return new LutInversionResult(inverse, maxError, meanError, nonConverged);
    }

    private static (Rgb Input, float Error) SolvePoint(
        IInterpolator interp,
        Lut3D lut,
        Rgb target,
        Rgb min,
        Rgb max,
        (Rgb Input, Rgb Output)[] coarse,
        int iterations)
    {
        var best = Newton(interp, lut, target, min, max, target.Clamp(min, max), iterations);
        if (best.Error <= ConvergenceTolerance)
        {
            return best;
        }

        var nearest = NearestCoarse(coarse, target);
        float nearestError = MaxAbs(nearest.Output - target);
        if (nearestError < best.Error)
        {
            best = (nearest.Input, nearestError);
        }

        var fromNearest = Newton(interp, lut, target, min, max, nearest.Input, iterations);
        return fromNearest.Error < best.Error ? fromNearest : best;
    }

    private static (Rgb Input, float Error) Newton(
        IInterpolator interp,
        Lut3D lut,
        Rgb target,
        Rgb min,
        Rgb max,
        Rgb start,
        int iterations)
    {
        var x = start;
        var residual = interp.Sample(lut, x) - target;
        for (int i = 0; i < iterations && MaxAbs(residual) > ConvergenceTolerance; i++)
        {
            // Jacobian columns: LUT response to each input axis. Solve J * d = residual by Cramer's rule.
            var c0 = Column(interp, lut, x, 0, min, max);
            var c1 = Column(interp, lut, x, 1, min, max);
            var c2 = Column(interp, lut, x, 2, min, max);
            var cross12 = Cross(c1, c2);
            float det = Dot(c0, cross12);
            float scale = Norm(c0) * Norm(c1) * Norm(c2);
            if (!(MathF.Abs(det) > SingularDeterminant * scale))
            {
                break;
            }

            var newtonStep = new Rgb(
                Dot(residual, cross12),
                Dot(c0, Cross(residual, c2)),
                Dot(c0, Cross(c1, residual))) * (1f / det);

            float current = Dot(residual, residual);
            float damping = 1f;
            bool accepted = false;
            for (int b = 0; b <= MaxBacktracks; b++)
            {
                var candidate = (x - (newtonStep * damping)).Clamp(min, max);
                var candidateResidual = interp.Sample(lut, candidate) - target;
                if (Dot(candidateResidual, candidateResidual) <= (1f - (ArmijoFactor * damping)) * current)
                {
                    x = candidate;
                    residual = candidateResidual;
                    accepted = true;
                    break;
                }

                damping *= 0.5f;
            }

            if (!accepted)
            {
                break;
            }
        }

        return (x, MaxAbs(residual));
    }

    /// <summary>Central difference along one input axis; one-sided at the domain edges so probes stay inside it.</summary>
    private static Rgb Column(IInterpolator interp, Lut3D lut, Rgb x, int axis, Rgb min, Rgb max)
    {
        float value = Get(x, axis);
        float lo = Get(min, axis);
        float hi = Get(max, axis);
        float h = FiniteDifferenceScale * (hi - lo);
        float plus = MathF.Min(value + h, hi);
        float minus = MathF.Max(value - h, lo);
        float span = plus - minus;
        if (!(span > 0f))
        {
            return default;
        }

        var up = interp.Sample(lut, With(x, axis, plus));
        var down = interp.Sample(lut, With(x, axis, minus));
        return (up - down) * (1f / span);
    }

    private static (Rgb Input, Rgb Output)[] BuildCoarseGrid(IInterpolator interp, Lut3D lut, Rgb min, Rgb max)
    {
        int n = Math.Min(lut.Size, CoarseGridSize);
        var grid = new (Rgb Input, Rgb Output)[n * n * n];
        int i = 0;
        for (int b = 0; b < n; b++)
        {
            for (int g = 0; g < n; g++)
            {
                for (int r = 0; r < n; r++)
                {
                    var input = new Rgb(
                        Spread(min.R, max.R, r, n),
                        Spread(min.G, max.G, g, n),
                        Spread(min.B, max.B, b, n));
                    grid[i++] = (input, interp.Sample(lut, input));
                }
            }
        }

        return grid;
    }

    private static (Rgb Input, Rgb Output) NearestCoarse((Rgb Input, Rgb Output)[] grid, Rgb target)
    {
        var best = grid[0];
        float bestDistance = float.PositiveInfinity;
        foreach (var candidate in grid)
        {
            var delta = candidate.Output - target;
            float distance = Dot(delta, delta);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private static float Spread(float lo, float hi, int index, int n) => lo + ((hi - lo) * index / (n - 1));

    private static float Get(Rgb v, int axis) => axis switch
    {
        0 => v.R,
        1 => v.G,
        _ => v.B,
    };

    private static Rgb With(Rgb v, int axis, float value) => axis switch
    {
        0 => v with { R = value },
        1 => v with { G = value },
        _ => v with { B = value },
    };

    private static float Dot(Rgb a, Rgb b) => (a.R * b.R) + (a.G * b.G) + (a.B * b.B);

    private static Rgb Cross(Rgb a, Rgb b) => new(
        (a.G * b.B) - (a.B * b.G),
        (a.B * b.R) - (a.R * b.B),
        (a.R * b.G) - (a.G * b.R));

    private static float Norm(Rgb v) => MathF.Sqrt(Dot(v, v));

    private static float MaxAbs(Rgb v) => v.MaxAbsDifference(default);
}
