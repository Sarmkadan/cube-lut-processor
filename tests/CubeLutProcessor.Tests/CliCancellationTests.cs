using System.Globalization;
using CubeLutProcessor;
using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

public sealed class CliCancellationTests : IDisposable
{
    private const int Width = 2;
    private const int Height = 2;
    private const int FrameSize = Width * Height * 3; // rgb24

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cube-lut-cancel-{Guid.NewGuid():N}");

    public CliCancellationTests()
    {
        Directory.CreateDirectory(_dir);
        LutFile.Save(TestLuts.Negative(5), Path.Combine(_dir, "negative.cube"));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static async Task<(int Code, string Err, byte[] Stdout)> Run(Stream stdin, string lutPath, CancellationToken token)
    {
        using var o = new StringWriter();
        using var e = new StringWriter();
        using var so = new MemoryStream();
        int code = await new CliApp(o, e, stdin, so).RunAsync(
            ["pipe", "--lut", lutPath, "--width", Width.ToString(CultureInfo.InvariantCulture), "--height", Height.ToString(CultureInfo.InvariantCulture)], token);
        return (code, e.ToString(), so.ToArray());
    }

    private string LutPath => Path.Combine(_dir, "negative.cube");

    /// <summary>Serves a stream and cancels the token once <see cref="_cancelAfter"/> bytes have been read.</summary>
    private sealed class CancelAfterStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _cancelAfter;
        private readonly CancellationTokenSource _cts;
        private long _served;

        public CancelAfterStream(Stream inner, long cancelAfter, CancellationTokenSource cts)
        {
            _inner = inner;
            _cancelAfter = cancelAfter;
            _cts = cts;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => Account(_inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Account(await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int Account(int read)
        {
            _served += read;
            if (_served >= _cancelAfter)
            {
                _cts.Cancel();
            }

            return read;
        }
    }

    [Fact]
    public async Task Pipe_PreCancelledToken_ExitsWith130AndWritesNoPartialFrame()
    {
        var stdin = new MemoryStream(new byte[FrameSize * 3]);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var r = await Run(stdin, LutPath, cts.Token);

        Assert.Equal(130, r.Code);
        Assert.Equal(0, r.Stdout.Length % FrameSize);
        Assert.Contains("processed 0 frames (cancelled)", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pipe_CancelAfterFirstFrame_OutputIsWholeFrames()
    {
        using var cts = new CancellationTokenSource();
        var stdin = new CancelAfterStream(new MemoryStream(new byte[FrameSize * 3]), FrameSize, cts);

        var r = await Run(stdin, LutPath, cts.Token);

        Assert.Equal(130, r.Code);
        Assert.True(r.Stdout.Length >= FrameSize, "expected at least one whole frame");
        Assert.Equal(0, r.Stdout.Length % FrameSize);
        Assert.Contains("(cancelled)", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProcessAsync_Cancel_DoesNotCorruptOutput()
    {
        var applier = new RawFrameApplier(TestLuts.Negative(5), Width, Height, RawPixelFormat.Rgb24);
        var input = new byte[FrameSize * 5];
        input.AsSpan().Fill(100);
        using var cts = new CancellationTokenSource();
        var source = new CancelAfterStream(new MemoryStream(input), FrameSize * 2, cts);
        using var output = new MemoryStream();

        long frames = await applier.ProcessAsync(source, output, cts.Token);

        Assert.InRange(frames, 2, 4);
        Assert.Equal(frames * FrameSize, output.Length);
        Assert.All(output.ToArray(), b => Assert.Equal(155, b));
    }
}
