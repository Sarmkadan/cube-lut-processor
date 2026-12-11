namespace CubeLutProcessor;

/// <summary>Raw packed pixel formats as named by FFmpeg.</summary>
public enum RawPixelFormat
{
    Rgb24,
    Rgba,
    Bgr24,
    Bgra,
}

/// <summary>
/// Applies a LUT to a stream of raw video frames, e.g. between
/// <c>ffmpeg -f rawvideo -pix_fmt rgb24 -</c> processes.
/// </summary>
public sealed class RawFrameApplier
{
    private readonly Lut3D _lut;
    private readonly IInterpolator _interp;

    public RawFrameApplier(Lut3D lut, int width, int height, RawPixelFormat format, InterpolationMode mode = InterpolationMode.Tetrahedral)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        _lut = lut;
        _interp = Interpolator.For(mode);
        Width = width;
        Height = height;
        Format = format;
        Channels = format is RawPixelFormat.Rgba or RawPixelFormat.Bgra ? 4 : 3;
        FrameSize = checked(width * height * Channels);
    }

    public int Width { get; }

    public int Height { get; }

    public RawPixelFormat Format { get; }

    public int Channels { get; }

    public int FrameSize { get; }

    public static RawPixelFormat ParseFormat(string value) => value.ToUpperInvariant() switch
    {
        "RGB24" => RawPixelFormat.Rgb24,
        "RGBA" => RawPixelFormat.Rgba,
        "BGR24" => RawPixelFormat.Bgr24,
        "BGRA" => RawPixelFormat.Bgra,
        _ => throw new ArgumentException($"Unsupported pix_fmt '{value}'. Use rgb24, rgba, bgr24 or bgra.", nameof(value)),
    };

    /// <summary>Transforms one frame in place.</summary>
    public void ApplyFrame(Span<byte> frame)
    {
        if (frame.Length != FrameSize)
        {
            throw new ArgumentException($"Frame must be {FrameSize} bytes, got {frame.Length}.", nameof(frame));
        }

        bool redFirst = Format is RawPixelFormat.Rgb24 or RawPixelFormat.Rgba;
        int rowBytes = Width * Channels;
        if (Height >= 64)
        {
            var array = frame.ToArray();
            Parallel.For(0, Height, y => PixelKernel.Apply(array.AsSpan(y * rowBytes, rowBytes), Channels, _lut, _interp, redFirst));
            array.CopyTo(frame);
        }
        else
        {
            PixelKernel.Apply(frame, Channels, _lut, _interp, redFirst);
        }
    }

    /// <summary>
    /// Reads whole frames from <paramref name="input"/> until end of stream, writing transformed frames
    /// to <paramref name="output"/>. Returns the number of frames processed.
    /// </summary>
    /// <remarks>
    /// Cancellation is only observed between frames: once a frame has been read it is transformed and
    /// written in full, so <paramref name="output"/> never ends in a partial frame. When cancelled, no
    /// further frames are read, the output is flushed, and the count of frames written so far is returned
    /// without throwing; callers check <paramref name="cancellationToken"/> to tell the two apart.
    /// </remarks>
    public async Task<long> ProcessAsync(Stream input, Stream output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        var buffer = new byte[FrameSize];
        long frames = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            int read = await ReadFullAsync(input, buffer).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (read < FrameSize)
            {
                throw new EndOfStreamException($"Truncated frame {frames}: got {read} of {FrameSize} bytes.");
            }

            ApplyFrame(buffer);
            // Not cancellable on purpose: a frame that has started is written in full.
            await output.WriteAsync(buffer, CancellationToken.None).ConfigureAwait(false);
            frames++;
        }

        await output.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        return frames;
    }

    private static async Task<int> ReadFullAsync(Stream input, byte[] buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await input.ReadAsync(buffer.AsMemory(total)).ConfigureAwait(false);
            if (n == 0)
            {
                break;
            }

            total += n;
        }

        return total;
    }
}
