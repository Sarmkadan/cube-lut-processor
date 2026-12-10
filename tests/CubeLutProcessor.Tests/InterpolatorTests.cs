using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class InterpolatorTests
{
    public static TheoryData<InterpolationMode> Modes => new() { InterpolationMode.Trilinear, InterpolationMode.Tetrahedral };

    [Theory]
    [MemberData(nameof(Modes))]
    public void Sample_IdentityLut_ReturnsInput(InterpolationMode mode)
    {
        var lut = Lut3D.Identity(17);
        var interp = Interpolator.For(mode);
        var rnd = new Random(42);
        for (int i = 0; i < 500; i++)
        {
            var c = new Rgb(rnd.NextSingle(), rnd.NextSingle(), rnd.NextSingle());
            TestLuts.AssertClose(c, interp.Sample(lut, c));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Sample_LinearTransform_IsExactBetweenLatticePoints(InterpolationMode mode)
    {
        var lut = TestLuts.SwapRb(5);
        var interp = Interpolator.For(mode);
        var c = new Rgb(0.13f, 0.77f, 0.41f);
        TestLuts.AssertClose(new Rgb(0.41f, 0.77f, 0.13f), interp.Sample(lut, c));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Sample_OutOfDomainInput_IsClamped(InterpolationMode mode)
    {
        var lut = TestLuts.Gain(9, 0.5f);
        var interp = Interpolator.For(mode);
        TestLuts.AssertClose(new Rgb(0.5f, 0f, 0.5f), interp.Sample(lut, new Rgb(2f, -1f, 1f)));
    }

    [Fact]
    public void Sample_NaNInput_TreatedAsDomainMin()
    {
        var lut = TestLuts.Negative(5);
        var o = Interpolator.Tetrahedral.Sample(lut, new Rgb(float.NaN, 0f, 0f));
        TestLuts.AssertClose(new Rgb(1f, 1f, 1f), o);
    }

    [Fact]
    public void Sample_NonLinearLut_BothModesApproximateCurve()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        var c = new Rgb(0.5f, 0.25f, 0.8f);
        var expected = new Rgb(MathF.Pow(0.5f, 2.2f), MathF.Pow(0.25f, 2.2f), MathF.Pow(0.8f, 2.2f));
        TestLuts.AssertClose(expected, Interpolator.Trilinear.Sample(lut, c), 2e-3f);
        TestLuts.AssertClose(expected, Interpolator.Tetrahedral.Sample(lut, c), 2e-3f);
    }

    [Fact]
    public void Sample_CustomDomain_MapsInputIntoLattice()
    {
        var lut = Lut3D.FromFunction(5, c => c * 0.5f, new Rgb(0f, 0f, 0f), new Rgb(4f, 4f, 4f));
        TestLuts.AssertClose(new Rgb(1f, 1.5f, 2f), Interpolator.Trilinear.Sample(lut, new Rgb(2f, 3f, 4f)));
    }

    [Theory]
    [InlineData("tetra", InterpolationMode.Tetrahedral)]
    [InlineData("Tetrahedral", InterpolationMode.Tetrahedral)]
    [InlineData("tri", InterpolationMode.Trilinear)]
    [InlineData("TRILINEAR", InterpolationMode.Trilinear)]
    public void ParseMode_KnownNames_Parse(string text, InterpolationMode expected) =>
        Assert.Equal(expected, Interpolator.ParseMode(text));

    [Fact]
    public void ParseMode_Unknown_Throws() => Assert.Throws<ArgumentException>(() => Interpolator.ParseMode("cubic"));
}
