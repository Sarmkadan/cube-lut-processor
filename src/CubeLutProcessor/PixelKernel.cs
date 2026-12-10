namespace CubeLutProcessor;

/// <summary>Applies a LUT to interleaved 8-bit pixel buffers.</summary>
public static class PixelKernel
{
    /// <summary>
    /// Transforms <paramref name="pixels"/> in place. <paramref name="channels"/> is 3 (RGB) or 4 (RGBA);
    /// for 4 channels alpha is preserved. <paramref name="redFirst"/> false means BGR(A) order.
    /// </summary>
    public static void Apply(Span<byte> pixels, int channels, Lut3D lut, IInterpolator interpolator, bool redFirst = true)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentNullException.ThrowIfNull(interpolator);
        if (channels is not (3 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(channels), channels, "Only 3 or 4 channels are supported.");
        }

        if (pixels.Length % channels != 0)
        {
            throw new ArgumentException("Buffer length is not a multiple of the channel count.", nameof(pixels));
        }

        int ri = redFirst ? 0 : 2;
        int bi = redFirst ? 2 : 0;
        var min = lut.DomainMin;
        var span = lut.DomainMax - min;
        const float inv = 1f / 255f;
        for (int p = 0; p < pixels.Length; p += channels)
        {
            var input = new Rgb(
                min.R + (pixels[p + ri] * inv * span.R),
                min.G + (pixels[p + 1] * inv * span.G),
                min.B + (pixels[p + bi] * inv * span.B));
            var o = interpolator.Sample(lut, input);
            pixels[p + ri] = ToByte(o.R);
            pixels[p + 1] = ToByte(o.G);
            pixels[p + bi] = ToByte(o.B);
        }
    }

    internal static byte ToByte(float v)
    {
        if (float.IsNaN(v))
        {
            return 0;
        }

        return (byte)MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);
    }
}
