using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

/// <summary>
/// Exhaustive 8-bit checks: every byte value goes through the LUT path and the output is compared exactly,
/// so float rounding in <see cref="Interpolator"/> and <see cref="PixelKernel"/> cannot shift a level unnoticed.
/// </summary>
public class EightBitExactnessTests
{
    private static readonly int[] IdentityOrder = { 0, 1, 2 };

    private static readonly int[][] Permutations =
    {
        new[] { 0, 1, 2 },
        new[] { 0, 2, 1 },
        new[] { 1, 0, 2 },
        new[] { 1, 2, 0 },
        new[] { 2, 0, 1 },
        new[] { 2, 1, 0 },
    };

    public static IEnumerable<object[]> AllSizesAndModes() => SizesAndModes(2, 3, 5, 9, 17, 33, 64, 65);

    public static IEnumerable<object[]> NegativeSizesAndModes() => SizesAndModes(2, 17, 33, 65);

    public static IEnumerable<object[]> Modes()
    {
        yield return new object[] { InterpolationMode.Trilinear };
        yield return new object[] { InterpolationMode.Tetrahedral };
    }

    private static IEnumerable<object[]> SizesAndModes(params int[] sizes)
    {
        foreach (int size in sizes)
        {
            foreach (var mode in new[] { InterpolationMode.Trilinear, InterpolationMode.Tetrahedral })
            {
                yield return new object[] { size, mode };
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllSizesAndModes))]
    public void Identity_AllByteValues_Unchanged(int size, InterpolationMode mode)
    {
        var lut = Lut3D.Identity(size);
        var interpolator = Interpolator.For(mode);

        byte[] single = BasePixels();
        PixelKernel.Apply(single, 3, lut, interpolator);
        AssertBytesEqual(BasePixels(), single, size, mode);

        byte[] permuted = PermutedPixels();
        PixelKernel.Apply(permuted, 3, lut, interpolator);
        AssertBytesEqual(PermutedPixels(), permuted, size, mode);
    }

    [Theory]
    [MemberData(nameof(AllSizesAndModes))]
    public void Identity_Rgba_AlphaUnchanged_AllValues(int size, InterpolationMode mode)
    {
        var lut = Lut3D.Identity(size);
        var interpolator = Interpolator.For(mode);

        byte[] pixels = new byte[256 * 4];
        byte[] expected = new byte[256 * 4];
        for (int i = 0; i < 256; i++)
        {
            byte r = (byte)i;
            byte g = (byte)(255 - i);
            byte b = (byte)((i * 7) % 256);
            byte a = (byte)i;
            int p = i * 4;
            pixels[p] = expected[p] = r;
            pixels[p + 1] = expected[p + 1] = g;
            pixels[p + 2] = expected[p + 2] = b;
            pixels[p + 3] = expected[p + 3] = a;
        }

        PixelKernel.Apply(pixels, 4, lut, interpolator);

        AssertBytesEqual(expected, pixels, size, mode);
    }

    [Theory]
    [MemberData(nameof(NegativeSizesAndModes))]
    public void Negative_AllByteValues_ExactComplement(int size, InterpolationMode mode)
    {
        var lut = TestLuts.Negative(size);
        var interpolator = Interpolator.For(mode);

        byte[] input = BasePixels();
        byte[] pixels = BasePixels();
        byte[] expected = input.Select(v => (byte)(255 - v)).ToArray();
        PixelKernel.Apply(pixels, 3, lut, interpolator);
        AssertBytesEqual(expected, pixels, size, mode);

        byte[] permutedInput = PermutedPixels();
        byte[] permuted = PermutedPixels();
        byte[] permutedExpected = permutedInput.Select(v => (byte)(255 - v)).ToArray();
        PixelKernel.Apply(permuted, 3, lut, interpolator);
        AssertBytesEqual(permutedExpected, permuted, size, mode);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Gamma22_Monotonic_NonDecreasing_OnGreyAxis(InterpolationMode mode)
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        byte[] pixels = GreyRamp();

        PixelKernel.Apply(pixels, 3, lut, Interpolator.For(mode));

        for (int i = 1; i < 256; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                int prev = pixels[((i - 1) * 3) + c];
                int cur = pixels[(i * 3) + c];
                Assert.True(cur >= prev, $"{mode}: channel {c} decreased at input {i}: {prev} -> {cur}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Gain_ClipsAt255(InterpolationMode mode)
    {
        var lut = TestLuts.Gain(33, 2f);
        byte[] pixels = GreyRamp();

        PixelKernel.Apply(pixels, 3, lut, Interpolator.For(mode));

        for (int i = 0; i < 256; i++)
        {
            byte expected = (byte)Math.Min(255, 2 * i);
            Assert.True(
                pixels[i * 3] == expected && pixels[(i * 3) + 1] == expected && pixels[(i * 3) + 2] == expected,
                $"{mode}: input {i} expected {expected}, got {pixels[i * 3]},{pixels[(i * 3) + 1]},{pixels[(i * 3) + 2]}");
        }
    }

    [Fact]
    public void Tetra_And_Trilinear_AgreeWithinOneLevel_OnDiagonal()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        byte[] tri = GreyRamp();
        byte[] tetra = GreyRamp();

        PixelKernel.Apply(tri, 3, lut, Interpolator.Trilinear);
        PixelKernel.Apply(tetra, 3, lut, Interpolator.Tetrahedral);

        int maxDiff = 0;
        for (int i = 0; i < tri.Length; i++)
        {
            maxDiff = Math.Max(maxDiff, Math.Abs(tri[i] - tetra[i]));
        }

        Assert.True(maxDiff <= 1, $"Trilinear and tetrahedral differ by up to {maxDiff} levels on the grey diagonal.");
    }

    private static byte[] BasePixels()
    {
        byte[] buffer = new byte[256 * 3];
        for (int i = 0; i < 256; i++)
        {
            WriteBase(buffer, i, i, IdentityOrder);
        }

        return buffer;
    }

    private static byte[] PermutedPixels()
    {
        byte[] buffer = new byte[256 * Permutations.Length * 3];
        int pixel = 0;
        foreach (var perm in Permutations)
        {
            for (int i = 0; i < 256; i++, pixel++)
            {
                WriteBase(buffer, pixel, i, perm);
            }
        }

        return buffer;
    }

    private static byte[] GreyRamp()
    {
        byte[] buffer = new byte[256 * 3];
        for (int i = 0; i < 256; i++)
        {
            buffer[i * 3] = buffer[(i * 3) + 1] = buffer[(i * 3) + 2] = (byte)i;
        }

        return buffer;
    }

    private static void WriteBase(byte[] buffer, int pixel, int i, int[] perm)
    {
        byte[] channels =
        {
            (byte)i,
            (byte)(255 - i),
            (byte)((i * 7) % 256),
        };

        int p = pixel * 3;
        buffer[p] = channels[perm[0]];
        buffer[p + 1] = channels[perm[1]];
        buffer[p + 2] = channels[perm[2]];
    }

    private static void AssertBytesEqual(byte[] expected, byte[] actual, int size, InterpolationMode mode)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            if (expected[i] != actual[i])
            {
                Assert.Fail(
                    $"size {size}, {mode}: byte {i} (pixel {i / 3}, channel {i % 3}) expected {expected[i]}, got {actual[i]}");
            }
        }
    }
}
