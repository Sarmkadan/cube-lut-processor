using CubeLutProcessor;
using SkiaSharp;

namespace CubeLutProcessor.Tests;

public class ConcurrencyTests
{
    private const int SamplesPerTask = 5000;
    private const int TaskCount = 64;

    [Fact]
    public void Interpolators_SharedSingleton_ConcurrentSamplesMatchSerial()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        var modes = new[] { Interpolator.Trilinear, Interpolator.Tetrahedral };

        foreach (var interp in modes)
        {
            var expected = new Rgb[TaskCount * SamplesPerTask];
            for (int t = 0; t < TaskCount; t++)
            {
                SampleTask(lut, interp, t, expected.AsSpan(t * SamplesPerTask, SamplesPerTask));
            }

            var actual = new Rgb[expected.Length];
            Parallel.For(0, TaskCount, t =>
                SampleTask(lut, interp, t, actual.AsSpan(t * SamplesPerTask, SamplesPerTask)));

            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void ImageApplier_ConcurrentApplyOnSameBitmap_AllResultsIdentical()
    {
        using var source = CreateGradientBitmap(256, 128);
        var lut = TestLuts.Gamma(33, 2.2f);
        var results = new SKBitmap[8];
        try
        {
            Parallel.For(0, results.Length, i => results[i] = ImageApplier.Apply(source, lut));

            var first = results[0].Bytes;
            for (int i = 1; i < results.Length; i++)
            {
                Assert.True(first.SequenceEqual(results[i].Bytes), $"Result {i} differs from result 0.");
            }
        }
        finally
        {
            foreach (var r in results)
            {
                r?.Dispose();
            }
        }
    }

    [Fact]
    public void RawFrameApplier_TwoInstancesShareLut_ConcurrentFramesCorrect()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        var appliers = new[]
        {
            new RawFrameApplier(lut, 1920, 80, RawPixelFormat.Rgb24),
            new RawFrameApplier(lut, 1920, 80, RawPixelFormat.Rgb24),
        };
        AssertConcurrentFramesMatchSerial(appliers, lut, frameCount: 16);
    }

    [Fact]
    public void RawFrameApplier_SameInstance_ConcurrentApplyFrameOnSeparateBuffers()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        var applier = new RawFrameApplier(lut, 1920, 80, RawPixelFormat.Rgb24);
        AssertConcurrentFramesMatchSerial(new[] { applier }, lut, frameCount: 16);
    }

    [Fact]
    public async Task ProcessAsync_TwoStreamsConcurrently()
    {
        var lut = TestLuts.Gamma(33, 2.2f);
        var applier = new RawFrameApplier(lut, 320, 80, RawPixelFormat.Rgb24);
        const int frames = 5;

        var inputs = new byte[2][];
        var expected = new byte[2][];
        for (int s = 0; s < 2; s++)
        {
            inputs[s] = MakeFrames(applier.FrameSize, frames, seed: 100 + s);
            expected[s] = inputs[s].ToArray();
            PixelKernel.Apply(expected[s], 3, lut, Interpolator.Tetrahedral);
        }

        var outputs = new MemoryStream[2];
        var counts = new long[2];
        await Task.WhenAll(Enumerable.Range(0, 2).Select(async s =>
        {
            outputs[s] = new MemoryStream();
            counts[s] = await applier.ProcessAsync(new MemoryStream(inputs[s]), outputs[s]);
        }));

        for (int s = 0; s < 2; s++)
        {
            Assert.Equal(frames, counts[s]);
            Assert.Equal(expected[s], outputs[s].ToArray());
        }
    }

    private static void SampleTask(Lut3D lut, IInterpolator interp, int task, Span<Rgb> dest)
    {
        var rng = new Random(task);
        for (int i = 0; i < dest.Length; i++)
        {
            var input = new Rgb(NextUnit(rng), NextUnit(rng), NextUnit(rng));
            dest[i] = interp.Sample(lut, input);
        }
    }

    private static float NextUnit(Random rng) => (float)rng.NextDouble();

    private static void AssertConcurrentFramesMatchSerial(RawFrameApplier[] appliers, Lut3D lut, int frameCount)
    {
        int frameSize = appliers[0].FrameSize;
        var originals = MakeFrames(frameSize, frameCount, seed: 42);

        var expected = new byte[frameCount][];
        for (int i = 0; i < frameCount; i++)
        {
            expected[i] = originals.AsSpan(i * frameSize, frameSize).ToArray();
            PixelKernel.Apply(expected[i], 3, lut, Interpolator.Tetrahedral);
        }

        var buffers = new byte[frameCount][];
        for (int i = 0; i < frameCount; i++)
        {
            buffers[i] = originals.AsSpan(i * frameSize, frameSize).ToArray();
        }

        Parallel.For(0, frameCount, i => appliers[i % appliers.Length].ApplyFrame(buffers[i]));

        for (int i = 0; i < frameCount; i++)
        {
            Assert.Equal(expected[i], buffers[i]);
        }
    }

    private static byte[] MakeFrames(int frameSize, int frameCount, int seed)
    {
        var data = new byte[frameSize * frameCount];
        new Random(seed).NextBytes(data);
        return data;
    }

    private static SKBitmap CreateGradientBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        var pixels = new SKColor[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte r = (byte)(x * 255 / (width - 1));
                byte g = (byte)(y * 255 / (height - 1));
                byte b = (byte)((x + y) & 0xFF);
                pixels[y * width + x] = new SKColor(r, g, b, 255);
            }
        }

        bitmap.Pixels = pixels;
        return bitmap;
    }
}
