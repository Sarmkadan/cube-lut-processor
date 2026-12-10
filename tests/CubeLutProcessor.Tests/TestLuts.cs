using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

internal static class TestLuts
{
    public static Lut3D Gain(int size, float k) => Lut3D.FromFunction(size, c => c * k);

    public static Lut3D Negative(int size) => Lut3D.FromFunction(size, c => new Rgb(1f - c.R, 1f - c.G, 1f - c.B));

    public static Lut3D SwapRb(int size) => Lut3D.FromFunction(size, c => new Rgb(c.B, c.G, c.R));

    public static Lut3D Gamma(int size, float gamma) =>
        Lut3D.FromFunction(size, c => new Rgb(MathF.Pow(c.R, gamma), MathF.Pow(c.G, gamma), MathF.Pow(c.B, gamma)));

    public static string TempPath(string ext) => Path.Combine(Path.GetTempPath(), $"cube-lut-test-{Guid.NewGuid():N}{ext}");

    public static void AssertClose(Rgb expected, Rgb actual, float tolerance = 1e-4f) =>
        Assert.True(expected.MaxAbsDifference(actual) <= tolerance, $"Expected {expected}, got {actual}");
}
