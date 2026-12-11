using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class TransformPropertyTests
{
    private const int FirstSeed = 1;
    private const int LastSeed = 20;
    private static readonly int[] Sizes = [2, 3, 5, 9];

    [Fact]
    public void Compose_WithIdentityAfter_KeepsLatticeValues()
    {
        ForEachSeedAndSize((seed, size) =>
        {
            var lut = RandomLut(size, seed);
            var composed = LutComposer.Compose(lut, Lut3D.Identity(size), size);
            AssertLutsClose(lut, composed, 1e-5f, $"seed {seed}, size {size}");
        });
    }

    [Fact]
    public void Compose_WithIdentityBefore_KeepsLatticeValues()
    {
        ForEachSeedAndSize((seed, size) =>
        {
            var lut = RandomLut(size, seed);
            var composed = LutComposer.Compose(Lut3D.Identity(size), lut, size);
            AssertLutsClose(lut, composed, 1e-5f, $"seed {seed}, size {size}");
        });
    }

    [Fact]
    public void Compose_SingleLutList_EqualsResize()
    {
        ForEachSeedAndSize((seed, size) =>
        {
            var lut = RandomLut(size, seed);
            var composed = LutComposer.Compose([lut], size: 7);
            var resized = LutResizer.Resize(lut, 7);
            Assert.Equal(resized.Data.ToArray(), composed.Data.ToArray());
        });
    }

    [Fact]
    public void Resize_ToSameSize_KeepsLatticeValues()
    {
        foreach (var mode in new[] { InterpolationMode.Trilinear, InterpolationMode.Tetrahedral })
        {
            ForEachSeedAndSize((seed, size) =>
            {
                var lut = RandomLut(size, seed);
                var resized = LutResizer.Resize(lut, size, mode);
                AssertLutsClose(lut, resized, 1e-5f, $"seed {seed}, size {size}, {mode}");
            });
        }
    }

    [Fact]
    public void Resize_UpThenSampleAtOriginalLattice_Matches()
    {
        ForEachSeedAndSize((seed, size) =>
        {
            var lut = RandomLut(size, seed);
            int upSize = (2 * size) - 1;
            var up = LutResizer.Resize(lut, upSize, InterpolationMode.Trilinear);
            for (int b = 0; b < size; b++)
            {
                for (int g = 0; g < size; g++)
                {
                    for (int r = 0; r < size; r++)
                    {
                        var expected = lut[r, g, b];
                        var actual = up[2 * r, 2 * g, 2 * b];
                        Assert.True(
                            expected.MaxAbsDifference(actual) <= 1e-5f,
                            $"seed {seed}, size {size}, point ({r},{g},{b}): expected {expected}, got {actual}");
                    }
                }
            }
        });
    }

    [Fact]
    public void Compose_LinearLuts_IsAssociative()
    {
        ForEachSeedAndSize((seed, size) =>
        {
            var a = RandomAffine(size, seed, 0);
            var b = RandomAffine(size, seed, 1);
            var c = RandomAffine(size, seed, 2);
            var left = LutComposer.Compose(LutComposer.Compose(a, b, size), c, size);
            var right = LutComposer.Compose(a, LutComposer.Compose(b, c, size), size);
            AssertLutsClose(left, right, 1e-4f, $"seed {seed}, size {size}");
        });
    }

    [Fact]
    public void Compose_UsesFirstLutDomainAndTitle()
    {
        var first = Lut3D.FromFunction(3, c => c, new Rgb(0f, 0f, 0f), new Rgb(2f, 2f, 2f), "first");
        var second = Lut3D.Identity(3, "second");
        var composed = LutComposer.Compose(first, second, 3);
        Assert.Equal(new Rgb(2f, 2f, 2f), composed.DomainMax);
        Assert.Equal("first", composed.Title);
    }

    [Fact]
    public void Compose_SecondLutNarrowerDomain_ClampsIntermediateValues()
    {
        var first = Lut3D.FromFunction(5, c => c * 2f);
        var second = Lut3D.Identity(5);
        var composed = LutComposer.Compose(first, second, 5);
        TestLuts.AssertClose(new Rgb(1f, 1f, 1f), composed[4, 4, 4]);
    }

    [Fact]
    public void Resize_KeepsDomainAndTitle()
    {
        var lut = Lut3D.FromFunction(5, c => c, new Rgb(-1f, -1f, -1f), new Rgb(1f, 1f, 1f), "source");
        var resized = LutResizer.Resize(lut, 7);
        Assert.Equal(lut.DomainMin, resized.DomainMin);
        Assert.Equal(lut.DomainMax, resized.DomainMax);
        Assert.Equal("source", resized.Title);
    }

    [Fact]
    public void Invert_Identity_IsIdentity()
    {
        foreach (int size in new[] { 5, 9 })
        {
            var identity = Lut3D.Identity(size);
            var inverse = LutInverter.Invert(identity);
            AssertLutsClose(identity, inverse, 1e-5f, $"size {size}");
        }
    }

    [Fact]
    public void Invert_ZeroIterations_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LutInverter.Invert(Lut3D.Identity(5), iterations: 0));

    [Fact]
    public void Compose_NullList_Throws() =>
        Assert.Throws<ArgumentNullException>(() => LutComposer.Compose((IReadOnlyList<Lut3D>)null!));

    [Fact]
    public void Resize_NullLut_Throws() =>
        Assert.Throws<ArgumentNullException>(() => LutResizer.Resize(null!, 5));

    [Fact]
    public void Invert_NullLut_Throws() =>
        Assert.Throws<ArgumentNullException>(() => LutInverter.Invert(null!));

    [Theory]
    [InlineData(1)]
    [InlineData(257)]
    public void Ctor_SizeOutOfRange_Throws(int size)
    {
        // The size check runs before the length check, so a short array still exercises the size bound
        // without allocating a 257^3 buffer.
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new Lut3D(size, new float[3]));
        Assert.Equal("size", ex.ParamName);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(257)]
    public void FromFunction_SizeOutOfRange_Throws(int size)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => Lut3D.FromFunction(size, c => c));
        Assert.Equal("size", ex.ParamName);
    }

    [Fact]
    public void Ctor_NullData_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new Lut3D(2, null!));

    [Fact]
    public void Indexer_FollowsRedFastestOrder()
    {
        const int size = 3;
        var data = new float[size * size * size * 3];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = i;
        }

        var lut = new Lut3D(size, data);
        Assert.Equal(3f, lut[1, 0, 0].R);
        Assert.Equal(3f * size, lut[0, 1, 0].R);
        Assert.Equal(3f * size * size, lut[0, 0, 1].R);
    }

    [Fact]
    public void EntryCount_IsSizeCubed()
    {
        Assert.Equal(125, Lut3D.Identity(5).EntryCount);
        Assert.Equal(729, Lut3D.Identity(9).EntryCount);
    }

    [Fact]
    public void Ctor_NullDomain_DefaultsToUnitCube()
    {
        var lut = new Lut3D(2, new float[2 * 2 * 2 * 3]);
        Assert.Equal(new Rgb(0f, 0f, 0f), lut.DomainMin);
        Assert.Equal(new Rgb(1f, 1f, 1f), lut.DomainMax);
    }

    [Fact]
    public void FromFunction_PassesDomainCoordinates()
    {
        var seen = new List<Rgb>();
        _ = Lut3D.FromFunction(3, c =>
        {
            seen.Add(c);
            return c;
        }, new Rgb(-1f, -1f, -1f), new Rgb(1f, 1f, 1f));

        // Red varies fastest, so the first three calls have g = b = 0 and r = 0, 1, 2.
        Assert.True(MathF.Abs(seen[0].R - -1f) <= 1e-6f, $"r=0 got {seen[0].R}");
        Assert.True(MathF.Abs(seen[1].R - 0f) <= 1e-6f, $"r=1 got {seen[1].R}");
        Assert.True(MathF.Abs(seen[2].R - 1f) <= 1e-6f, $"r=2 got {seen[2].R}");
    }

    [Fact]
    public void Identity_Title_IsStored()
    {
        Assert.Equal("id", Lut3D.Identity(2, "id").Title);
        Assert.Null(Lut3D.Identity(2).Title);
    }

    private static void ForEachSeedAndSize(Action<int, int> body)
    {
        for (int seed = FirstSeed; seed <= LastSeed; seed++)
        {
            foreach (int size in Sizes)
            {
                body(seed, size);
            }
        }
    }

    private static Lut3D RandomLut(int size, int seed)
    {
        var rng = new Random(seed);
        var data = new float[size * size * size * 3];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = rng.NextSingle();
        }

        return new Lut3D(size, data);
    }

    // Per-channel x -> gain * x + offset with gain in [0.4, 1] and offset in [0, 1 - gain], so every map
    // sends [0, 1] into [0, 1] and composition never reaches the clamped part of the domain.
    private static Lut3D RandomAffine(int size, int seed, int salt)
    {
        var rng = new Random((seed * 31) + salt);
        float gR = 0.4f + (0.6f * rng.NextSingle());
        float gG = 0.4f + (0.6f * rng.NextSingle());
        float gB = 0.4f + (0.6f * rng.NextSingle());
        float oR = (1f - gR) * rng.NextSingle();
        float oG = (1f - gG) * rng.NextSingle();
        float oB = (1f - gB) * rng.NextSingle();
        return Lut3D.FromFunction(size, c => new Rgb((gR * c.R) + oR, (gG * c.G) + oG, (gB * c.B) + oB));
    }

    private static void AssertLutsClose(Lut3D expected, Lut3D actual, float tolerance, string context)
    {
        Assert.Equal(expected.Size, actual.Size);
        var e = expected.Data;
        var a = actual.Data;
        for (int i = 0; i < e.Length; i++)
        {
            Assert.True(
                MathF.Abs(e[i] - a[i]) <= tolerance,
                $"{context}: entry {i} expected {e[i]}, got {a[i]}");
        }
    }
}
