using System.Globalization;

namespace CubeLutProcessor.Cli;

/// <summary>Entry point for the <c>cube-lut</c> command, decoupled from the console for testing.</summary>
internal sealed class CliApp
{
    private const string Usage = """
        cube-lut - apply, compose and validate .cube/.3dl 3D LUTs

        Usage:
          cube-lut apply <in-image> <out-image> --lut <file> [--lut <file>...] [--interp tri|tetra]
          cube-lut compose <a> <b> [<c>...] -o <out> [--size N] [--interp tri|tetra]
          cube-lut validate <lut>... [--strict] [--range-min F] [--range-max F]
          cube-lut resize <lut> --size N -o <out> [--interp tri|tetra]
          cube-lut invert <lut> -o <out> [--size N] [--iterations N]
          cube-lut pipe --lut <file> (--width W --height H | --video-size WxH) [--pix-fmt rgb24|rgba|bgr24|bgra] [--interp tri|tetra]

        Example (FFmpeg):
          ffmpeg -i in.mp4 -f rawvideo -pix_fmt rgb24 - \
            | cube-lut pipe --lut film.cube --width 1920 --height 1080 \
            | ffmpeg -f rawvideo -pix_fmt rgb24 -s 1920x1080 -r 25 -i - out.mp4
        """;

    private readonly TextWriter _out;
    private readonly TextWriter _err;
    private readonly Stream _stdin;
    private readonly Stream _stdout;

    public CliApp(TextWriter output, TextWriter error, Stream stdin, Stream stdout)
    {
        _out = output;
        _err = error;
        _stdin = stdin;
        _stdout = stdout;
    }

    public async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            _out.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        try
        {
            var parsed = ParsedArgs.Parse(args.Skip(1));
            return args[0] switch
            {
                "apply" => Apply(parsed),
                "compose" => Compose(parsed),
                "validate" => Validate(parsed),
                "resize" => Resize(parsed),
                "invert" => Invert(parsed),
                "pipe" => await PipeAsync(parsed).ConfigureAwait(false),
                _ => throw new CliUsageException($"Unknown command '{args[0]}'."),
            };
        }
        catch (CliUsageException ex)
        {
            _err.WriteLine($"error: {ex.Message}");
            _err.WriteLine("Run 'cube-lut --help' for usage.");
            return 2;
        }
        catch (Exception ex) when (ex is LutFormatException or IOException or ArgumentException or InvalidDataException or NotSupportedException or UnauthorizedAccessException)
        {
            _err.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static InterpolationMode Mode(ParsedArgs a) => Interpolator.ParseMode(a.Get("--interp", "-i") ?? "tetra");

    private int Apply(ParsedArgs a)
    {
        if (a.Positionals.Count != 2)
        {
            throw new CliUsageException("apply requires <in-image> and <out-image>.");
        }

        var paths = a.All("--lut").Concat(a.All("-l")).ToList();
        if (paths.Count == 0)
        {
            throw new CliUsageException("apply requires --lut.");
        }

        var mode = Mode(a);
        var luts = paths.Select(LutFile.Load).ToList();
        var lut = luts.Count == 1 ? luts[0] : LutComposer.Compose(luts, mode: mode);
        ImageApplier.ApplyFile(a.Positionals[0], a.Positionals[1], lut, mode);
        _out.WriteLine($"wrote {a.Positionals[1]}");
        return 0;
    }

    private int Compose(ParsedArgs a)
    {
        if (a.Positionals.Count < 2)
        {
            throw new CliUsageException("compose requires at least two LUTs.");
        }

        string output = a.Require("-o", "--output");
        var luts = a.Positionals.Select(LutFile.Load).ToList();
        var result = LutComposer.Compose(luts, a.GetInt("--size", "-s"), Mode(a));
        LutFile.Save(result, output);
        _out.WriteLine($"composed {luts.Count} LUTs into {output} ({result.Size}^3)");
        return 0;
    }

    private int Validate(ParsedArgs a)
    {
        if (a.Positionals.Count == 0)
        {
            throw new CliUsageException("validate requires at least one LUT.");
        }

        float min = ParseFloatOpt(a, "--range-min", 0f);
        float max = ParseFloatOpt(a, "--range-max", 1f);
        bool strict = a.Has("--strict");
        int exit = 0;
        foreach (string path in a.Positionals)
        {
            Lut3D lut;
            try
            {
                lut = LutFile.Load(path);
            }
            catch (LutFormatException ex)
            {
                _out.WriteLine($"{path}: FAIL parse error: {ex.Message}");
                exit = 1;
                continue;
            }

            var report = LutValidator.Validate(lut, min, max);
            bool fail = !report.IsValid || (strict && report.WarningCount > 0);
            _out.WriteLine($"{path}: {(fail ? "FAIL" : "OK")} size={lut.Size} errors={report.ErrorCount} warnings={report.WarningCount}");
            foreach (var issue in report.Issues)
            {
                _out.WriteLine($"  {issue.Severity.ToString().ToUpperInvariant()} [{issue.Code}] {issue.Message}");
            }

            if (report.SuppressedCount > 0)
            {
                _out.WriteLine($"  ... {report.SuppressedCount} more entry issues not shown");
            }

            if (fail)
            {
                exit = 1;
            }
        }

        return exit;
    }

    private int Resize(ParsedArgs a)
    {
        if (a.Positionals.Count != 1)
        {
            throw new CliUsageException("resize requires exactly one LUT.");
        }

        int size = a.GetInt("--size", "-s") ?? throw new CliUsageException("resize requires --size.");
        string output = a.Require("-o", "--output");
        var result = LutResizer.Resize(LutFile.Load(a.Positionals[0]), size, Mode(a));
        LutFile.Save(result, output);
        _out.WriteLine($"resized to {size}^3: {output}");
        return 0;
    }

    private int Invert(ParsedArgs a)
    {
        if (a.Positionals.Count != 1)
        {
            throw new CliUsageException("invert requires exactly one LUT.");
        }

        string output = a.Require("-o", "--output");
        var result = LutInverter.InvertWithStatistics(LutFile.Load(a.Positionals[0]), a.GetInt("--size", "-s"), a.GetInt("--iterations") ?? 40, Mode(a));
        LutFile.Save(result.Inverse, output);
        _out.WriteLine($"inverted: {output}");
        _out.WriteLine(FormattableString.Invariant($"residual: max {result.MaxError:G6}, mean {result.MeanError:G6}, non-converged {result.NonConvergedCount} of {result.Inverse.EntryCount} points"));
        if (result.NonConvergedCount > 0)
        {
            _err.WriteLine($"warning: {result.NonConvergedCount} points did not reach the convergence tolerance; their values are best-effort.");
        }

        return 0;
    }

    private async Task<int> PipeAsync(ParsedArgs a)
    {
        string lutPath = a.Require("--lut", "-l");
        var (width, height) = PipeGeometry(a);
        var format = PipeFormat(a);
        var lut = LutFile.Load(lutPath);
        var applier = new RawFrameApplier(lut, width, height, format, Mode(a));
        long frames = await applier.ProcessAsync(_stdin, _stdout).ConfigureAwait(false);
        _err.WriteLine($"processed {frames} frames");
        return 0;
    }

    private static (int Width, int Height) PipeGeometry(ParsedArgs a)
    {
        string? size = a.Get("--video-size");
        bool hasWidthHeight = a.Has("--width") || a.Has("-W") || a.Has("--height") || a.Has("-H");
        int width;
        int height;
        if (size is not null)
        {
            if (hasWidthHeight)
            {
                throw new CliUsageException("pipe accepts either --video-size or --width/--height, not both.");
            }

            string[] parts = size.Split('x', 'X');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height))
            {
                throw new CliUsageException($"Option --video-size expects WxH, got '{size}'.");
            }
        }
        else
        {
            width = a.GetInt("--width", "-W") ?? throw new CliUsageException("pipe requires --width or --video-size.");
            height = a.GetInt("--height", "-H") ?? throw new CliUsageException("pipe requires --height or --video-size.");
        }

        if (width < 1 || height < 1)
        {
            throw new CliUsageException($"pipe frame size must be positive, got {width}x{height}.");
        }

        // Frame bytes are at most 4 per pixel; compare without overflowing long.
        if ((long)width * height > Array.MaxLength / 4)
        {
            throw new CliUsageException($"frame of {width}x{height} is too large.");
        }

        return (width, height);
    }

    private static RawPixelFormat PipeFormat(ParsedArgs a)
    {
        try
        {
            return RawFrameApplier.ParseFormat(a.Get("--pix-fmt") ?? "rgb24");
        }
        catch (ArgumentException ex)
        {
            throw new CliUsageException(ex.Message, ex);
        }
    }

    private static float ParseFloatOpt(ParsedArgs a, string name, float fallback)
    {
        string? s = a.Get(name);
        if (s is null)
        {
            return fallback;
        }

        try
        {
            return CubeParser.ParseFloat(s, 0);
        }
        catch (LutFormatException)
        {
            throw new CliUsageException($"Option {name} expects a number, got '{s}'.");
        }
    }
}
