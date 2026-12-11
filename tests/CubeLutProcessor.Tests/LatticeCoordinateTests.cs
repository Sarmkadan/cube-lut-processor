using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class LatticeCoordinateTests
{
    [Fact]
    public void Identity_AllSizes_LastEntryIsExactlyOne()
    {
        var sizes = Enumerable.Range(2, 63).Concat([83, 98, 110, 122, 250]);
        foreach (int n in sizes)
        {
            var lut = Lut3D.Identity(n);
            Assert.True(lut[n - 1, n - 1, n - 1] == new Rgb(1f, 1f, 1f), $"size {n}: last entry {lut[n - 1, n - 1, n - 1]}");
            Assert.True(lut[0, 0, 0] == new Rgb(0f, 0f, 0f), $"size {n}: first entry {lut[0, 0, 0]}");
        }
    }

    [Theory]
    [InlineData(42)]
    [InlineData(33)]
    public void FromFunction_CustomDomain_EndpointsEqualDomain(int size)
    {
        var min = new Rgb(-0.1f, 0f, 0.25f);
        var max = new Rgb(1.5f, 1f, 4f);
        var seen = new List<Rgb>();
        Lut3D.FromFunction(size, c => { seen.Add(c); return c; }, min, max);

        Assert.Equal(size * size * size, seen.Count);
        Assert.True(seen[0] == min, $"first input {seen[0]}");
        Assert.True(seen[^1] == max, $"last input {seen[^1]}");
    }

    [Fact]
    public void Identity_Size42_MidpointsMonotonic()
    {
        const int size = 42;
        var seen = new List<Rgb>();
        Lut3D.FromFunction(size, c => { seen.Add(c); return c; });

        // Red varies fastest, so the first `size` calls sweep R with G = B = 0.
        for (int r = 1; r < size; r++)
        {
            Assert.True(seen[r].R > seen[r - 1].R, $"R not increasing at r={r}: {seen[r - 1].R} -> {seen[r].R}");
        }
    }
}
