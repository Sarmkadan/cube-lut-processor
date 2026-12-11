using CubeLutProcessor;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public class ApplierTests
{
    [Fact]
    public void PixelKernel_Identity_LeavesBytesUnchanged()
    {
        var pixels = Enumerable.Range(0, 256 * 3).Select(i => (byte)(i % 256)).ToArray();
        var copy = pixels.ToArray();
        PixelKernel.Apply(pixels, 3, Lut3D.Identity(33), Interpolator.Tetrahedral);
        Assert.Equal(copy, pixels);
    }

    [Fact]
    public void PixelKernel_IdentityOverWideDomain_LeavesBytesUnchanged()
    {
        var lut = Lut3D.FromFunction(5, c => c, new Rgb(0, 0, 0), new Rgb(2, 2, 2));
        byte[] px = [128, 64, 32];
        PixelKernel.Apply(px, 3, lut, Interpolator.Tetrahedral);
        Assert.Equal(new byte[] { 128, 64, 32 }, px);
    }

    [Fact]
    public void PixelKernel_IdentityOverNegativeDomain_LeavesBytesUnchanged()
    {
        var lut = Lut3D.FromFunction(9, c => c, new Rgb(-1, -1, -1), new Rgb(1, 1, 1));
        byte[] px = [0, 128, 255];
        PixelKernel.Apply(px, 3, lut, Interpolator.Tetrahedral);
        Assert.Equal(new byte[] { 0, 128, 255 }, px);
    }

    [Fact]
    public void PixelKernel_DomainNarrowerThanInput_Clamps()
    {
        var lut = Lut3D.FromFunction(5, c => c, new Rgb(0, 0, 0), new Rgb(0.5f, 0.5f, 0.5f));
        byte[] px = [255, 255, 255];
        PixelKernel.Apply(px, 3, lut, Interpolator.Tetrahedral);
        Assert.Equal(new byte[] { 128, 128, 128 }, px);
    }

    [Fact]
    public void PixelKernel_Rgba_PreservesAlpha()
    {
        byte[] px = [10, 20, 30, 77];
        PixelKernel.Apply(px, 4, TestLuts.Negative(5), Interpolator.Trilinear);
        Assert.Equal(new byte[] { 245, 235, 225, 77 }, px);
    }

    [Fact]
    public void PixelKernel_BgrOrder_SwapsCorrectChannels()
    {
        byte[] px = [0, 0, 255]; // BGR: pure red
        PixelKernel.Apply(px, 3, TestLuts.SwapRb(3), Interpolator.Tetrahedral, redFirst: false);
        Assert.Equal(new byte[] { 255, 0, 0 }, px); // now pure blue
    }

    [Fact]
    public void ImageApplier_Negative_InvertsBitmapPixels()
    {
        using var bmp = new SKBitmap(new SKImageInfo(4, 3, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(new SKColor(200, 100, 50, 255));
        using var result = ImageApplier.Apply(bmp, TestLuts.Negative(9));
        var c = result.GetPixel(2, 1);
        Assert.Equal(new SKColor(55, 155, 205, 255), c);
    }

    [Fact]
    public void ImageApplier_File_RoundTripsThroughPng()
    {
        string input = TestLuts.TempPath(".png");
        string output = TestLuts.TempPath(".png");
        try
        {
            using (var bmp = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Rgba8888, SKAlphaType.Unpremul)))
            {
                bmp.Erase(new SKColor(10, 128, 240));
                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(input, data.ToArray());
            }

            ImageApplier.ApplyFile(input, output, TestLuts.SwapRb(5));
            using var decoded = SKBitmap.Decode(output);
            Assert.Equal(new SKColor(240, 128, 10), decoded.GetPixel(3, 3));
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Fact]
    public async Task RawFrameApplier_ProcessesMultipleFrames()
    {
        var applier = new RawFrameApplier(TestLuts.Negative(5), 2, 2, RawPixelFormat.Rgb24);
        var input = new byte[applier.FrameSize * 3];
        input.AsSpan().Fill(100);
        using var output = new MemoryStream();
        long frames = await applier.ProcessAsync(new MemoryStream(input), output);
        Assert.Equal(3, frames);
        Assert.All(output.ToArray(), b => Assert.Equal(155, b));
    }

    [Fact]
    public async Task RawFrameApplier_TruncatedFrame_Throws()
    {
        var applier = new RawFrameApplier(Lut3D.Identity(3), 4, 4, RawPixelFormat.Rgba);
        var input = new MemoryStream(new byte[applier.FrameSize + 5]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => applier.ProcessAsync(input, new MemoryStream()));
    }

    [Fact]
    public void RawFrameApplier_LargeFrame_ParallelPathMatchesSerial()
    {
        var lut = TestLuts.Gamma(17, 2.2f);
        var applier = new RawFrameApplier(lut, 32, 80, RawPixelFormat.Rgb24);
        var frame = new byte[applier.FrameSize];
        new Random(7).NextBytes(frame);
        var expected = frame.ToArray();
        PixelKernel.Apply(expected, 3, lut, Interpolator.Tetrahedral);
        applier.ApplyFrame(frame);
        Assert.Equal(expected, frame);
    }

    [Theory]
    [InlineData("rgb24", RawPixelFormat.Rgb24, 3)]
    [InlineData("bgra", RawPixelFormat.Bgra, 4)]
    public void RawFrameApplier_ParseFormat_SetsChannels(string text, RawPixelFormat format, int channels)
    {
        Assert.Equal(format, RawFrameApplier.ParseFormat(text));
        Assert.Equal(channels, new RawFrameApplier(Lut3D.Identity(2), 1, 1, format).Channels);
    }
}
