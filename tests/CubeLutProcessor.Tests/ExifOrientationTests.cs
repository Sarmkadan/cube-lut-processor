using CubeLutProcessor;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public class ExifOrientationTests
{
    private static readonly byte[] Orientation6App1 =
    [
        0xFF, 0xE1, 0x00, 0x22, 0x45, 0x78, 0x69, 0x66, 0x00, 0x00, 0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00,
        0x00, 0x08, 0x00, 0x01, 0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, 0x06, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00,
    ];

    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft, 4, 2)]
    [InlineData(SKEncodedOrigin.TopRight, 4, 2)]
    [InlineData(SKEncodedOrigin.BottomRight, 4, 2)]
    [InlineData(SKEncodedOrigin.BottomLeft, 4, 2)]
    [InlineData(SKEncodedOrigin.LeftTop, 2, 4)]
    [InlineData(SKEncodedOrigin.RightTop, 2, 4)]
    [InlineData(SKEncodedOrigin.RightBottom, 2, 4)]
    [InlineData(SKEncodedOrigin.LeftBottom, 2, 4)]
    public void Normalize_AllEightOrigins_GiveExpectedSize(SKEncodedOrigin origin, int width, int height)
    {
        using var bmp = new SKBitmap(new SKImageInfo(4, 2, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(new SKColor(10, 20, 30, 255));
        using var result = ImageApplier.Normalize(bmp, origin);
        Assert.Equal(width, result.Width);
        Assert.Equal(height, result.Height);
    }

    [Fact]
    public void ApplyFile_Orientation6_RotatesClockwise()
    {
        string input = TestLuts.TempPath(".jpg");
        string output = TestLuts.TempPath(".png");
        try
        {
            File.WriteAllBytes(input, WithApp1(RedBlueJpeg(), Orientation6App1));

            ImageApplier.ApplyFile(input, output, Lut3D.Identity(5));

            using var decoded = SKBitmap.Decode(output);
            Assert.Equal(8, decoded.Width);
            Assert.Equal(16, decoded.Height);
            var top = decoded.GetPixel(4, 2);
            Assert.True(top.Red > 200 && top.Blue < 60, $"Expected red at (4,2), got {top}");
            var bottom = decoded.GetPixel(4, 13);
            Assert.True(bottom.Blue > 200 && bottom.Red < 60, $"Expected blue at (4,13), got {bottom}");
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Fact]
    public void ApplyFile_NoExif_KeepsDimensions()
    {
        string input = TestLuts.TempPath(".jpg");
        string output = TestLuts.TempPath(".png");
        try
        {
            File.WriteAllBytes(input, RedBlueJpeg());

            ImageApplier.ApplyFile(input, output, Lut3D.Identity(5));

            using var decoded = SKBitmap.Decode(output);
            Assert.Equal(16, decoded.Width);
            Assert.Equal(8, decoded.Height);
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    [Fact]
    public void ApplyFile_UnsupportedOutputExtension_ThrowsBeforeDecoding()
    {
        string input = TestLuts.TempPath(".jpg");
        string output = TestLuts.TempPath(".bmp");
        Assert.False(File.Exists(input));

        Assert.Throws<NotSupportedException>(() => ImageApplier.ApplyFile(input, output, Lut3D.Identity(5)));
    }

    /// <summary>16x8 JPEG (quality 100): left half pure red, right half pure blue.</summary>
    private static byte[] RedBlueJpeg()
    {
        using var bmp = new SKBitmap(new SKImageInfo(16, 8, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                bmp.SetPixel(x, y, x < 8 ? SKColors.Red : SKColors.Blue);
            }
        }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Jpeg, 100);
        return data.ToArray();
    }

    /// <summary>Inserts an APP1 segment directly after the JFIF APP0 segment.</summary>
    private static byte[] WithApp1(byte[] jpeg, byte[] app1)
    {
        Assert.True(jpeg[2] == 0xFF && jpeg[3] == 0xE0, "Expected a JFIF APP0 segment after SOI.");
        int app0Length = (jpeg[4] << 8) | jpeg[5];
        int insertAt = 4 + app0Length;
        return [.. jpeg[..insertAt], .. app1, .. jpeg[insertAt..]];
    }
}
