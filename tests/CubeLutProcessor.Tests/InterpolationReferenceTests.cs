using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

// Reference checks for trilinear and tetrahedral sampling. Expected values come from the textbook
// definitions (corner-weighted trilinear, barycentric tetrahedral per ordering of the fractions),
// not from the interpolator's own branching.
public class InterpolationReferenceTests
{
    // Corner values of a 2x2x2 LUT, indexed by b*4 + g*2 + r (red fastest).
    private static readonly Rgb[] Corners =
    {
        new(0.1f, 0.2f, 0.3f), // 000
        new(0.9f, 0.1f, 0.4f), // 100
        new(0.2f, 0.8f, 0.5f), // 010
        new(0.7f, 0.6f, 0.9f), // 110
        new(0.3f, 0.4f, 0.8f), // 001
        new(0.6f, 0.9f, 0.2f), // 101
        new(0.5f, 0.3f, 0.7f), // 011
        new(0.8f, 0.5f, 0.1f), // 111
    };

    public static TheoryData<InterpolationMode, int, bool> Cases()
    {
        var data = new TheoryData<InterpolationMode, int, bool>();
        foreach (var mode in new[] { InterpolationMode.Trilinear, InterpolationMode.Tetrahedral })
        {
            foreach (var size in new[] { 2, 3, 9 })
            {
                foreach (var wide in new[] { false, true })
                {
                    data.Add(mode, size, wide);
                }
            }
        }

        return data;
    }

    public static TheoryData<InterpolationMode> Modes => new() { InterpolationMode.Trilinear, InterpolationMode.Tetrahedral };

    [Theory]
    [InlineData(0f, 0f, 1f, 5, 0, 0f)]
    [InlineData(0.375f, 0f, 1f, 5, 1, 0.5f)]
    [InlineData(0.5f, 0f, 1f, 5, 2, 0f)]
    [InlineData(1f, 0f, 1f, 5, 3, 1f)]
    [InlineData(1f, 0f, 1f, 2, 0, 1f)]
    [InlineData(2f, 0f, 1f, 5, 3, 1f)]
    [InlineData(-1f, 0f, 1f, 5, 0, 0f)]
    [InlineData(-0.25f, -0.25f, 1.75f, 3, 0, 0f)]
    [InlineData(1.5f, -0.25f, 1.75f, 3, 1, 0.75f)]
    [InlineData(1.75f, -0.25f, 1.75f, 3, 1, 1f)]
    public void Locate_MapsValueToLowerIndexAndFraction(float value, float min, float max, int size, int index, float frac)
    {
        Interpolator.Locate(value, min, max, size, out int actualIndex, out float actualFrac);
        Assert.Equal(index, actualIndex);
        Assert.True(MathF.Abs(frac - actualFrac) <= 1e-6f, $"Expected fraction {frac}, got {actualFrac}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Sample_LatticePoints_ReproduceStoredValues(InterpolationMode mode, int size, bool wide)
    {
        var (min, max) = DomainOf(wide);
        var lut = RandomLut(size, 1000 + size, wide);
        var interp = Interpolator.For(mode);
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int r = 0; r < size; r++)
                {
                    var input = new Rgb(Lattice(r, size, min.R, max.R), Lattice(g, size, min.G, max.G), Lattice(b, size, min.B, max.B));
                    TestLuts.AssertClose(lut[r, g, b], interp.Sample(lut, input), 1e-5f);
                }
            }
        }
    }

    // Tetrahedral only: trilinear also weights off-diagonal corners at grey inputs, so it is not exact here.
    [Fact]
    public void Tetrahedral_GreyDiagonalOfLinearLut_IsExact()
    {
        foreach (bool wide in new[] { false, true })
        {
            var (min, max) = DomainOf(wide);
            var lut = LinearDiagonalLut(9, 77, wide);
            var interp = Interpolator.Tetrahedral;
            var rnd = new Random(5);
            for (int i = 0; i < 300; i++)
            {
                float x = min.R + ((max.R - min.R) * rnd.NextSingle());
                float expected = DiagonalValue(x, min.R, max.R);
                TestLuts.AssertClose(new Rgb(expected, expected, expected), interp.Sample(lut, new Rgb(x, x, x)), 1e-5f);
            }
        }
    }

    [Theory]
    [InlineData(0.7f, 0.4f, 0.1f, 1)]
    [InlineData(0.8f, 0.2f, 0.5f, 2)]
    [InlineData(0.5f, 0.1f, 0.9f, 3)]
    [InlineData(0.4f, 0.9f, 0.2f, 4)]
    [InlineData(0.2f, 0.8f, 0.6f, 5)]
    [InlineData(0.1f, 0.4f, 0.7f, 6)]
    [InlineData(0.6f, 0.6f, 0.2f, 1)] // fr == fg: shared by tetrahedra 1 and 4
    [InlineData(0.6f, 0.6f, 0.2f, 4)]
    [InlineData(0.3f, 0.7f, 0.7f, 5)] // fg == fb: shared by tetrahedra 5 and 6
    [InlineData(0.3f, 0.7f, 0.7f, 6)]
    [InlineData(0.4f, 0.1f, 0.4f, 2)] // fr == fb: shared by tetrahedra 2 and 3
    [InlineData(0.4f, 0.1f, 0.4f, 3)]
    [InlineData(0.5f, 0.5f, 0.5f, 1)] // grey diagonal: shared by all six
    [InlineData(0.5f, 0.5f, 0.5f, 6)]
    public void Tetrahedral_2x2x2_MatchesBarycentricReference(float fr, float fg, float fb, int tetrahedron)
    {
        var lut = CornerLut();
        var expected = TetrahedralReference(Corners, tetrahedron, fr, fg, fb);
        TestLuts.AssertClose(expected, Interpolator.Tetrahedral.Sample(lut, new Rgb(fr, fg, fb)), 1e-5f);
    }

    [Theory]
    [InlineData(0.7f, 0.4f, 0.1f)]
    [InlineData(0.8f, 0.2f, 0.5f)]
    [InlineData(0.5f, 0.1f, 0.9f)]
    [InlineData(0.4f, 0.9f, 0.2f)]
    [InlineData(0.2f, 0.8f, 0.6f)]
    [InlineData(0.1f, 0.4f, 0.7f)]
    [InlineData(0.6f, 0.6f, 0.2f)]
    [InlineData(0.3f, 0.7f, 0.7f)]
    [InlineData(0.4f, 0.1f, 0.4f)]
    [InlineData(0.5f, 0.5f, 0.5f)]
    public void Trilinear_2x2x2_MatchesCornerWeightedReference(float fr, float fg, float fb)
    {
        var lut = CornerLut();
        var expected = TrilinearReference(Corners, fr, fg, fb);
        TestLuts.AssertClose(expected, Interpolator.Trilinear.Sample(lut, new Rgb(fr, fg, fb)), 1e-5f);
    }

    [Fact]
    public void Modes_DivergeOnNonAffineCorners()
    {
        var lut = CornerLut();
        var input = new Rgb(0.7f, 0.4f, 0.1f);
        float diff = Interpolator.Trilinear.Sample(lut, input).MaxAbsDifference(Interpolator.Tetrahedral.Sample(lut, input));
        Assert.True(diff > 1e-3f, $"Expected the two modes to differ, max difference was {diff}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Sample_IsContinuousAcrossCellBoundaries(InterpolationMode mode, int size, bool wide)
    {
        var (min, max) = DomainOf(wide);
        var lut = RandomLut(size, 2000 + size, wide);
        var interp = Interpolator.For(mode);
        var rnd = new Random(3);
        for (int axis = 0; axis < 3; axis++)
        {
            float lo = Channel(min, axis);
            float hi = Channel(max, axis);
            for (int k = 1; k < size - 1; k++)
            {
                float boundary = Lattice(k, size, lo, hi);
                for (int s = 0; s < 25; s++)
                {
                    var p = RandomPoint(rnd, min, max);
                    float x = boundary - 1e-6f;
                    var a = interp.Sample(lut, With(p, axis, x));
                    var b = interp.Sample(lut, With(p, axis, x + 1e-6f));
                    Assert.True(a.MaxAbsDifference(b) < 1e-4f, $"Discontinuity at axis {axis}, boundary {boundary}: {a} vs {b}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Sample_NonUniformDomain_ReproducesIdentityAndClampsToDomain(InterpolationMode mode)
    {
        var min = new Rgb(-0.25f, -0.25f, -0.25f);
        var max = new Rgb(1.75f, 1.75f, 1.75f);
        var lut = Lut3D.FromFunction(17, c => c, min, max);
        var interp = Interpolator.For(mode);
        var rnd = new Random(9);
        for (int i = 0; i < 300; i++)
        {
            var p = RandomPoint(rnd, min, max);
            TestLuts.AssertClose(p, interp.Sample(lut, p), 1e-5f);
        }

        TestLuts.AssertClose(min, interp.Sample(lut, new Rgb(-3f, -0.25f, -9f)), 1e-5f);
        TestLuts.AssertClose(max, interp.Sample(lut, new Rgb(1.75f, 4f, 2f)), 1e-5f);
    }

    private static (Rgb Min, Rgb Max) DomainOf(bool wide) => wide
        ? (new Rgb(-0.25f, -0.25f, -0.25f), new Rgb(1.75f, 1.75f, 1.75f))
        : (new Rgb(0f, 0f, 0f), new Rgb(1f, 1f, 1f));

    private static Lut3D CornerLut()
    {
        var data = new float[2 * 2 * 2 * 3];
        for (int i = 0; i < Corners.Length; i++)
        {
            data[(i * 3) + 0] = Corners[i].R;
            data[(i * 3) + 1] = Corners[i].G;
            data[(i * 3) + 2] = Corners[i].B;
        }

        return new Lut3D(2, data);
    }

    private static Lut3D RandomLut(int size, int seed, bool wide)
    {
        var (min, max) = DomainOf(wide);
        var rnd = new Random(seed);
        var data = new float[size * size * size * 3];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = rnd.NextSingle();
        }

        return new Lut3D(size, data, min, max);
    }

    // Random off-diagonal entries; diagonal entries are a linear function of the input value.
    private static Lut3D LinearDiagonalLut(int size, int seed, bool wide)
    {
        var (min, max) = DomainOf(wide);
        var rnd = new Random(seed);
        return Lut3D.FromFunction(size, c =>
        {
            if (c.R == c.G && c.G == c.B)
            {
                float v = DiagonalValue(c.R, min.R, max.R);
                return new Rgb(v, v, v);
            }

            return new Rgb(rnd.NextSingle(), rnd.NextSingle(), rnd.NextSingle());
        }, min, max);
    }

    // Linear in the input value: 0.1 at the domain minimum, 0.8 at the maximum.
    private static float DiagonalValue(float x, float lo, float hi) => 0.1f + (0.7f * ((x - lo) / (hi - lo)));

    // Lattice coordinate i of a size-point axis spanning [lo, hi].
    private static float Lattice(int i, int size, float lo, float hi) => lo + ((hi - lo) * i / (size - 1f));

    private static float Channel(Rgb c, int axis) => axis switch
    {
        0 => c.R,
        1 => c.G,
        _ => c.B,
    };

    private static Rgb With(Rgb c, int axis, float v) => axis switch
    {
        0 => c with { R = v },
        1 => c with { G = v },
        _ => c with { B = v },
    };

    private static Rgb RandomPoint(Random rnd, Rgb min, Rgb max) => new(
        min.R + ((max.R - min.R) * rnd.NextSingle()),
        min.G + ((max.G - min.G) * rnd.NextSingle()),
        min.B + ((max.B - min.B) * rnd.NextSingle()));

    // Trilinear: each corner weighted by the product of its per-axis weights.
    private static Rgb TrilinearReference(Rgb[] k, float fr, float fg, float fb)
    {
        var sum = default(Rgb);
        for (int b = 0; b < 2; b++)
        {
            for (int g = 0; g < 2; g++)
            {
                for (int r = 0; r < 2; r++)
                {
                    float w = (r == 1 ? fr : 1f - fr) * (g == 1 ? fg : 1f - fg) * (b == 1 ? fb : 1f - fb);
                    sum += k[(b * 4) + (g * 2) + r] * w;
                }
            }
        }

        return sum;
    }

    // Tetrahedral: barycentric weights of the tetrahedron that contains the point, where the
    // tetrahedron is numbered by the ordering of the fractions (1: fr>=fg>=fb, 2: fr>=fb>=fg,
    // 3: fb>=fr>=fg, 4: fg>=fr>=fb, 5: fg>=fb>=fr, 6: fb>=fg>=fr). Points on a shared face
    // are valid for any tetrahedron that contains them.
    private static Rgb TetrahedralReference(Rgb[] k, int tetrahedron, float fr, float fg, float fb)
    {
        Rgb V(int r, int g, int b) => k[(b * 4) + (g * 2) + r];
        return tetrahedron switch
        {
            1 => (V(0, 0, 0) * (1f - fr)) + (V(1, 0, 0) * (fr - fg)) + (V(1, 1, 0) * (fg - fb)) + (V(1, 1, 1) * fb),
            2 => (V(0, 0, 0) * (1f - fr)) + (V(1, 0, 0) * (fr - fb)) + (V(1, 0, 1) * (fb - fg)) + (V(1, 1, 1) * fg),
            3 => (V(0, 0, 0) * (1f - fb)) + (V(0, 0, 1) * (fb - fr)) + (V(1, 0, 1) * (fr - fg)) + (V(1, 1, 1) * fg),
            4 => (V(0, 0, 0) * (1f - fg)) + (V(0, 1, 0) * (fg - fr)) + (V(1, 1, 0) * (fr - fb)) + (V(1, 1, 1) * fb),
            5 => (V(0, 0, 0) * (1f - fg)) + (V(0, 1, 0) * (fg - fb)) + (V(0, 1, 1) * (fb - fr)) + (V(1, 1, 1) * fr),
            6 => (V(0, 0, 0) * (1f - fb)) + (V(0, 0, 1) * (fb - fg)) + (V(0, 1, 1) * (fg - fr)) + (V(1, 1, 1) * fr),
            _ => throw new ArgumentOutOfRangeException(nameof(tetrahedron)),
        };
    }
}
