using CubeLutProcessor;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public class ApplierEdgeCaseTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void PixelKernel_InvalidChannelCount_Throws(int channels)
    {
        var lut = Lut3D.Identity(2);
        Assert.Throws<ArgumentOutOfRangeException>(() => PixelKernel.Apply(new byte[6], channels, lut, Interpolator.Tetrahedral));
    }

    [Fact]
    public void PixelKernel_LengthNotMultipleOfChannels_Throws()
    {
        var lut = Lut3D.Identity(2);
        Assert.Throws<ArgumentException>(() => PixelKernel.Apply(new byte[7], 3, lut, Interpolator.Tetrahedral));
    }

    [Fact]
    public void PixelKernel_EmptyBuffer_IsNoOp()
    {
        var lut = TestLuts.Negative(3);
        var empty = Array.Empty<byte>();
        PixelKernel.Apply(empty, 3, lut, Interpolator.Tetrahedral);
        Assert.Empty(empty);
    }

    [Fact]
    public void PixelKernel_NaNOutput_BecomesZero()
    {
        var lut = Lut3D.FromFunction(2, _ => new Rgb(float.NaN, 2f, -1f));
        byte[] px = [9, 9, 9];
        PixelKernel.Apply(px, 3, lut, Interpolator.Tetrahedral);
        Assert.Equal(new byte[] { 0, 255, 0 }, px);
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 255)]
    [InlineData(0.5f, 128)]
    [InlineData(1.5f, 255)]
    [InlineData(-0.2f, 0)]
    [InlineData(float.PositiveInfinity, 255)]
    public void PixelKernel_ToByte_RoundsAndClamps(float value, byte expected)
    {
        Assert.Equal(expected, PixelKernel.ToByte(value));
    }

    [Fact]
    public void PixelKernel_Bgra_PreservesAlphaAndSwaps()
    {
        byte[] px = [10, 20, 30, 99];
        PixelKernel.Apply(px, 4, TestLuts.SwapRb(3), Interpolator.Tetrahedral, redFirst: false);
        Assert.Equal(new byte[] { 30, 20, 10, 99 }, px);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 5)]
    public void RawFrameApplier_InvalidDimensions_Throw(int width, int height)
    {
        var lut = Lut3D.Identity(2);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RawFrameApplier(lut, width, height, RawPixelFormat.Rgb24));
    }

    [Fact]
    public void RawFrameApplier_NullLut_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RawFrameApplier(null!, 2, 2, RawPixelFormat.Rgb24));
    }

    [Fact]
    public void RawFrameApplier_ApplyFrame_WrongLength_Throws()
    {
        var applier = new RawFrameApplier(Lut3D.Identity(2), 2, 2, RawPixelFormat.Rgb24);
        var ex = Assert.Throws<ArgumentException>(() => applier.ApplyFrame(new byte[11]));
        Assert.Contains("Frame must be 12 bytes", ex.Message);
    }

    [Theory]
    [InlineData("RGB24", RawPixelFormat.Rgb24)]
    [InlineData("Rgba", RawPixelFormat.Rgba)]
    [InlineData("bgr24", RawPixelFormat.Bgr24)]
    [InlineData("BGRA", RawPixelFormat.Bgra)]
    public void RawFrameApplier_ParseFormat_AllNamesCaseInsensitive(string text, RawPixelFormat expected)
    {
        Assert.Equal(expected, RawFrameApplier.ParseFormat(text));
    }

    [Fact]
    public void RawFrameApplier_ParseFormat_Unknown_ThrowsWithHint()
    {
        var ex = Assert.Throws<ArgumentException>(() => RawFrameApplier.ParseFormat("yuv420p"));
        Assert.Contains("rgb24, rgba, bgr24 or bgra", ex.Message);
    }

    [Fact]
    public async Task RawFrameApplier_EmptyInput_ReturnsZeroFramesAndWritesNothing()
    {
        var applier = new RawFrameApplier(Lut3D.Identity(2), 2, 2, RawPixelFormat.Rgb24);
        using var output = new MemoryStream();
        long frames = await applier.ProcessAsync(new MemoryStream(), output);
        Assert.Equal(0, frames);
        Assert.Empty(output.ToArray());
    }

    [Fact]
    public async Task RawFrameApplier_TruncatedSecondFrame_ReportsFrameIndexAndKeepsFirstFrame()
    {
        var applier = new RawFrameApplier(TestLuts.Negative(3), 2, 2, RawPixelFormat.Rgb24);
        var input = new byte[applier.FrameSize + 5];
        input.AsSpan().Fill(100);
        using var output = new MemoryStream();
        var ex = await Assert.ThrowsAsync<EndOfStreamException>(() => applier.ProcessAsync(new MemoryStream(input), output));
        Assert.Contains("Truncated frame 1: got 5 of", ex.Message);
        Assert.Equal(applier.FrameSize, output.ToArray().Length);
    }

    [Fact]
    public async Task RawFrameApplier_PreCancelledToken_ReturnsZeroWithoutReading()
    {
        // Real behaviour: cancellation is checked before each frame and is not thrown, so a pre-cancelled
        // token reads nothing, writes nothing and returns 0.
        var applier = new RawFrameApplier(Lut3D.Identity(2), 2, 2, RawPixelFormat.Rgb24);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var input = new MemoryStream(new byte[applier.FrameSize * 2]);
        using var output = new MemoryStream();
        long frames = await applier.ProcessAsync(input, output, cts.Token);
        Assert.Equal(0, frames);
        Assert.Empty(output.ToArray());
        Assert.Equal(0, input.Position);
    }

    [Fact]
    public void RawFrameApplier_Bgra_TallFrame_PreservesAlpha()
    {
        // 80 rows is at least 64, so ApplyFrame takes the parallel branch.
        var applier = new RawFrameApplier(TestLuts.Negative(5), 2, 80, RawPixelFormat.Bgra);
        var frame = new byte[applier.FrameSize];
        frame.AsSpan().Fill(200);
        applier.ApplyFrame(frame);
        for (int p = 3; p < frame.Length; p += 4)
        {
            Assert.Equal(200, frame[p]);
        }

        Assert.All(frame.Where((_, i) => i % 4 != 3), b => Assert.Equal(55, b));
    }

    [Theory]
    [InlineData("a.PNG", SKEncodedImageFormat.Png)]
    [InlineData("b.jpg", SKEncodedImageFormat.Jpeg)]
    [InlineData("c.JPEG", SKEncodedImageFormat.Jpeg)]
    [InlineData("d.webp", SKEncodedImageFormat.Webp)]
    public void ImageApplier_FormatFor_MapsExtensions(string path, SKEncodedImageFormat expected)
    {
        Assert.Equal(expected, ImageApplier.FormatFor(path));
    }

    [Fact]
    public void ImageApplier_FormatFor_Unsupported_Throws()
    {
        var ex = Assert.Throws<NotSupportedException>(() => ImageApplier.FormatFor("e.tiff"));
        Assert.Contains(".png, .jpg or .webp", ex.Message);
    }

    [Fact]
    public void ImageApplier_ApplyFile_UndecodableInput_ThrowsInvalidData()
    {
        string input = TestLuts.TempPath(".png");
        string output = TestLuts.TempPath(".png");
        try
        {
            File.WriteAllText(input, "not an image");
            Assert.Throws<InvalidDataException>(() => ImageApplier.ApplyFile(input, output, Lut3D.Identity(2)));
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".webp")]
    public void ImageApplier_ApplyFile_JpegAndWebpOutputs_Decode(string ext)
    {
        string input = TestLuts.TempPath(".png");
        string output = TestLuts.TempPath(ext);
        try
        {
            using (var bmp = new SKBitmap(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Unpremul)))
            {
                bmp.Erase(new SKColor(128, 128, 128));
                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(input, data.ToArray());
            }

            ImageApplier.ApplyFile(input, output, Lut3D.Identity(3));
            using var decoded = SKBitmap.Decode(output);
            Assert.Equal(16, decoded.Width);
            Assert.Equal(16, decoded.Height);
            var c = decoded.GetPixel(8, 8);
            Assert.InRange(c.Red, 125, 131);
            Assert.InRange(c.Green, 125, 131);
            Assert.InRange(c.Blue, 125, 131);
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Fact]
    public void ImageApplier_Apply_NullArguments_Throw()
    {
        using var bmp = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        Assert.Throws<ArgumentNullException>(() => ImageApplier.Apply(null!, Lut3D.Identity(2)));
        Assert.Throws<ArgumentNullException>(() => ImageApplier.Apply(bmp, null!));
    }
}
