using CubeLutProcessor;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

// Alpha characterisation for ImageApplier. Apply reads the source through an unpremultiplied RGBA8888
// info and grades only the colour bytes, so alpha must pass through unchanged. For a PNG with alpha,
// SKBitmap.Decode yields premultiplied pixels; the premultiplied -> unpremultiplied conversion is done by
// Skia and may lose colour precision at low alpha, but it must never change the alpha byte itself.
public class ImageAlphaTests
{
    private static readonly byte[] Alphas = { 0, 1, 64, 128, 254, 255 };

    private static SKBitmap NewUnpremul(int w, int h) =>
        new(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));

    private static Lut3D Identity(int size) => Lut3D.FromFunction(size, c => c);

    [Fact]
    public void Apply_Identity_PreservesAlphaExactly()
    {
        using var source = NewUnpremul(Alphas.Length, 1);
        for (int x = 0; x < Alphas.Length; x++)
        {
            source.SetPixel(x, 0, new SKColor(200, 100, 50, Alphas[x]));
        }

        using var result = ImageApplier.Apply(source, Identity(9));

        for (int x = 0; x < Alphas.Length; x++)
        {
            Assert.Equal(Alphas[x], result.GetPixel(x, 0).Alpha);
        }
    }

    [Fact]
    public void Apply_Identity_OpaquePixelsExact()
    {
        SKColor[] colours =
        {
            new(0, 0, 0, 255),
            new(255, 255, 255, 255),
            new(12, 34, 56, 255),
            new(200, 100, 50, 255),
            new(1, 254, 127, 255),
            new(128, 64, 32, 255),
        };
        using var source = NewUnpremul(colours.Length, 1);
        for (int x = 0; x < colours.Length; x++)
        {
            source.SetPixel(x, 0, colours[x]);
        }

        using var result = ImageApplier.Apply(source, Identity(9));

        for (int x = 0; x < colours.Length; x++)
        {
            Assert.Equal(colours[x], result.GetPixel(x, 0));
        }
    }

    [Fact]
    public void Apply_Identity_SemiTransparentColourWithinTolerance()
    {
        // Colour bytes are graded through the kernel, which is exact for identity, so the tolerance
        // of 2 levels only leaves room for future rounding changes; it is not a documented loss budget.
        var input = new SKColor(200, 100, 50, 128);
        using var source = NewUnpremul(1, 1);
        source.SetPixel(0, 0, input);

        using var result = ImageApplier.Apply(source, Identity(9));
        var output = result.GetPixel(0, 0);

        Assert.Equal(input.Alpha, output.Alpha);
        Assert.InRange(output.Red, input.Red - 2, input.Red + 2);
        Assert.InRange(output.Green, input.Green - 2, input.Green + 2);
        Assert.InRange(output.Blue, input.Blue - 2, input.Blue + 2);
    }

    [Fact]
    public void Apply_TransparentPixel_AlphaStaysZero()
    {
        using var source = NewUnpremul(2, 1);
        source.SetPixel(0, 0, new SKColor(200, 100, 50, 0));
        source.SetPixel(1, 0, new SKColor(10, 20, 30, 0));

        using var result = ImageApplier.Apply(source, TestLuts.Negative(9));

        Assert.Equal(0, result.GetPixel(0, 0).Alpha);
        Assert.Equal(0, result.GetPixel(1, 0).Alpha);
    }

    [Fact]
    public void Apply_Negative_GradesColourNotAlpha()
    {
        using var source = NewUnpremul(1, 1);
        source.SetPixel(0, 0, new SKColor(10, 20, 30, 200));

        using var result = ImageApplier.Apply(source, TestLuts.Negative(9));
        var output = result.GetPixel(0, 0);

        Assert.Equal(200, output.Alpha);
        Assert.InRange(output.Red, 244, 246);
        Assert.InRange(output.Green, 234, 236);
        Assert.InRange(output.Blue, 224, 226);
    }

    [Fact]
    public void ApplyFile_PngWithAlpha_RoundTripKeepsAlpha()
    {
        string input = TestLuts.TempPath(".png");
        string output = TestLuts.TempPath(".png");
        try
        {
            using (var bmp = NewUnpremul(4, 4))
            {
                for (int y = 0; y < 4; y++)
                {
                    for (int x = 0; x < 4; x++)
                    {
                        byte a = Alphas[(y * 4 + x) % Alphas.Length];
                        bmp.SetPixel(x, y, new SKColor(200, 100, 50, a));
                    }
                }

                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(input, data.ToArray());
            }

            ImageApplier.ApplyFile(input, output, Identity(9));

            using var decoded = SKBitmap.Decode(output);
            using var expected = SKBitmap.Decode(input);
            Assert.Equal(4, decoded.Width);
            Assert.Equal(4, decoded.Height);
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    Assert.Equal(expected.GetPixel(x, y).Alpha, decoded.GetPixel(x, y).Alpha);
                }
            }
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Fact]
    public void ApplyFile_JpegOutput_DoesNotThrowForAlphaInput()
    {
        string input = TestLuts.TempPath(".png");
        string output = TestLuts.TempPath(".jpg");
        try
        {
            using (var bmp = NewUnpremul(4, 4))
            {
                bmp.Erase(new SKColor(200, 100, 50, 128));
                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(input, data.ToArray());
            }

            ImageApplier.ApplyFile(input, output, Identity(9));

            using var decoded = SKBitmap.Decode(output);
            Assert.NotNull(decoded);
            Assert.Equal(4, decoded.Width);
            Assert.Equal(4, decoded.Height);
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }
}
