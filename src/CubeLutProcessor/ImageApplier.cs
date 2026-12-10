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
    public static void ApplyFile(string inputPath, string outputPath, Lut3D lut, InterpolationMode mode = InterpolationMode.Tetrahedral, int quality = 95)
    {
        using var source = SKBitmap.Decode(inputPath) ?? throw new InvalidDataException($"Could not decode image '{inputPath}'.");
        using var result = Apply(source, lut, mode);
        var format = FormatFor(outputPath);
        using var image = SKImage.FromBitmap(result);
        using var data = image.Encode(format, quality) ?? throw new InvalidOperationException($"Could not encode '{outputPath}'.");
        using var fs = File.Create(outputPath);
        data.SaveTo(fs);
    }

    internal static SKEncodedImageFormat FormatFor(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".PNG" => SKEncodedImageFormat.Png,
        ".JPG" or ".JPEG" => SKEncodedImageFormat.Jpeg,
        ".WEBP" => SKEncodedImageFormat.Webp,
        var e => throw new NotSupportedException($"Unsupported output image format '{e}'. Use .png, .jpg or .webp."),
    };
}
