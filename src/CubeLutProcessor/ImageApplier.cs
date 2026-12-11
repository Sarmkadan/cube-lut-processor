using System.Runtime.InteropServices;
using SkiaSharp;

namespace CubeLutProcessor;

/// <summary>Applies LUTs to SkiaSharp bitmaps and image files.</summary>
public static class ImageApplier
{
    /// <summary>Returns a new unpremultiplied RGBA8888 bitmap with the LUT applied.</summary>
    public static SKBitmap Apply(SKBitmap source, Lut3D lut, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(lut);
        var info = new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(info);
        using (var pixmap = source.PeekPixels())
        {
            if (pixmap is null || !pixmap.ReadPixels(info, result.GetPixels(), result.RowBytes))
            {
                result.Dispose();
                throw new InvalidOperationException("Could not read source pixels.");
            }
        }

        int rowBytes = result.RowBytes;
        int width = result.Width;
        var buffer = new byte[rowBytes * result.Height];
        IntPtr ptr = result.GetPixels();
        Marshal.Copy(ptr, buffer, 0, buffer.Length);
        var interp = Interpolator.For(mode);
        Parallel.For(0, result.Height, y =>
        {
            PixelKernel.Apply(buffer.AsSpan(y * rowBytes, width * 4), 4, lut, interp);
        });
        Marshal.Copy(buffer, 0, ptr, buffer.Length);
        result.NotifyPixelsChanged();
        return result;
    }

    /// <summary>Decodes <paramref name="inputPath"/>, applies the LUT and encodes by output extension (png, jpg, webp).</summary>
    /// <remarks>The EXIF orientation of the input is applied, so the output is upright; the output carries no EXIF metadata.</remarks>
    public static void ApplyFile(string inputPath, string outputPath, Lut3D lut, InterpolationMode mode = InterpolationMode.Tetrahedral, int quality = 95)
    {
        var format = FormatFor(outputPath);
        using var codec = SKCodec.Create(inputPath) ?? throw new InvalidDataException($"Could not decode image '{inputPath}'.");
        using var source = SKBitmap.Decode(codec) ?? throw new InvalidDataException($"Could not decode image '{inputPath}'.");
        using var graded = Apply(source, lut, mode);
        using var result = Normalize(graded, codec.EncodedOrigin);
        using var image = SKImage.FromBitmap(result);
        using var data = image.Encode(format, quality) ?? throw new InvalidOperationException($"Could not encode '{outputPath}'.");
        using var fs = File.Create(outputPath);
        data.SaveTo(fs);
    }

    /// <summary>Returns a new upright unpremultiplied RGBA8888 copy of <paramref name="bitmap"/> with the EXIF <paramref name="origin"/> transform applied.</summary>
    /// <remarks>Width and height swap for the four transposed origins (LeftTop, RightTop, RightBottom, LeftBottom).</remarks>
    internal static SKBitmap Normalize(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        int w = bitmap.Width;
        int h = bitmap.Height;
        bool transposed = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(new SKImageInfo(transposed ? h : w, transposed ? w : h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        try
        {
            using var canvas = new SKCanvas(result);
            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            canvas.SetMatrix(OriginMatrix(origin, w, h));
            canvas.DrawBitmap(bitmap, 0, 0, paint);
        }
        catch
        {
            result.Dispose();
            throw;
        }

        return result;
    }

    /// <summary>Maps source pixel coordinates (x, y) of a w×h image to upright coordinates.</summary>
    private static SKMatrix OriginMatrix(SKEncodedOrigin origin, int w, int h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.CreateIdentity(),
    };

    internal static SKEncodedImageFormat FormatFor(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".PNG" => SKEncodedImageFormat.Png,
        ".JPG" or ".JPEG" => SKEncodedImageFormat.Jpeg,
        ".WEBP" => SKEncodedImageFormat.Webp,
        var e => throw new NotSupportedException($"Unsupported output image format '{e}'. Use .png, .jpg or .webp."),
    };
}
