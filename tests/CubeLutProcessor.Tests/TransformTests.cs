using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class TransformTests
{
    [Fact]
    public void Compose_NegativeTwice_IsIdentity()
    {
        var neg = TestLuts.Negative(9);
        var composed = LutComposer.Compose(neg, neg);
        var identity = Lut3D.Identity(9);
        for (int i = 0; i < identity.Data.Length; i++)
        {
            Assert.Equal(identity.Data[i], composed.Data[i], 5);
        }
    }

    [Fact]
    public void Compose_OrderMatters()
    {
        var gain = TestLuts.Gain(9, 0.5f);
        var neg = TestLuts.Negative(9);
        var c = new Rgb(0.2f, 0.4f, 0.6f);
        var gainThenNeg = Interpolator.Tetrahedral.Sample(LutComposer.Compose(gain, neg), c);
        var negThenGain = Interpolator.Tetrahedral.Sample(LutComposer.Compose(neg, gain), c);
        TestLuts.AssertClose(new Rgb(0.9f, 0.8f, 0.7f), gainThenNeg);
        TestLuts.AssertClose(new Rgb(0.4f, 0.3f, 0.2f), negThenGain);
    }

    [Fact]
    public void Compose_DefaultSize_IsLargestInput()
    {
        var result = LutComposer.Compose([Lut3D.Identity(5), Lut3D.Identity(17), Lut3D.Identity(9)]);
        Assert.Equal(17, result.Size);
    }

    [Fact]
    public void Compose_Empty_Throws() => Assert.Throws<ArgumentException>(() => LutComposer.Compose([]));

    [Fact]
    public void Resize_LinearLut_StaysExact()
    {
        var resized = LutResizer.Resize(TestLuts.SwapRb(5), 33);
        Assert.Equal(33, resized.Size);
        TestLuts.AssertClose(new Rgb(0.75f, 0.5f, 0.25f), resized[8, 16, 24]);
    }

    [Fact]
    public void Resize_GammaDownAndUp_StaysClose()
    {
        var original = TestLuts.Gamma(33, 1.8f);
        var roundTrip = LutResizer.Resize(LutResizer.Resize(original, 17), 33);
        for (int i = 0; i < original.Data.Length; i++)
        {
            Assert.True(MathF.Abs(original.Data[i] - roundTrip.Data[i]) < 0.01f);
        }
    }

    [Fact]
    public void Invert_Gain_RecoversInputInRange()
    {
        var gain = TestLuts.Gain(17, 0.5f);
        var inverse = LutInverter.Invert(gain);
        var c = new Rgb(0.1f, 0.25f, 0.4f);
        TestLuts.AssertClose(new Rgb(0.2f, 0.5f, 0.8f), Interpolator.Tetrahedral.Sample(inverse, c), 1e-3f);
    }

    [Fact]
    public void Invert_GammaComposedWithInverse_IsNearIdentity()
    {
        var gamma = TestLuts.Gamma(33, 1.5f);
        var inverse = LutInverter.Invert(gamma, iterations: 80);
        var roundTrip = LutComposer.Compose(gamma, inverse, 17);
        var identity = Lut3D.Identity(17);
        float worst = 0f;
        for (int i = 0; i < identity.Data.Length; i++)
        {
            worst = MathF.Max(worst, MathF.Abs(identity.Data[i] - roundTrip.Data[i]));
        }

        Assert.True(worst < 0.02f, $"Worst error {worst}");
    }

    [Fact]
    public void Lut3D_WrongDataLength_Throws() =>
        Assert.Throws<ArgumentException>(() => new Lut3D(2, new float[10]));
}
