using System.Text;

namespace CubeLutProcessor.Cli;

/// <summary>
/// Usage text for each <c>cube-lut</c> command. The global usage is assembled from the same synopsis
/// lines, so the overview and the per-command help cannot drift apart.
/// </summary>
internal static class CommandHelp
{
    private sealed record Spec(string Name, string Summary, string Synopsis, string Options);

    private const string Header = "cube-lut - apply, compose and validate .cube/.3dl 3D LUTs";

    private const string Example = """
        Example (FFmpeg):
          ffmpeg -i in.mp4 -f rawvideo -pix_fmt rgb24 - \
            | cube-lut pipe --lut film.cube --width 1920 --height 1080 \
            | ffmpeg -f rawvideo -pix_fmt rgb24 -s 1920x1080 -r 25 -i - out.mp4
        """;

    private static readonly Spec[] Specs =
    [
        new(
            "apply",
            "apply one or more LUTs to an image",
            "cube-lut apply <in-image> <out-image> --lut <file> [--lut <file>...] [--interp tri|tetra]",
            """
              -l, --lut <file>        LUT file (.cube or .3dl). Required; repeat to chain several, applied in command-line order.
              -i, --interp tri|tetra  Interpolation: tri (trilinear) or tetra (tetrahedral). Default: tetra.
            """),
        new(
            "compose",
            "combine two or more LUTs into one",
            "cube-lut compose <a> <b> [<c>...] -o <out> [--size N] [--interp tri|tetra]",
            """
              <a> <b> [<c>...]        Input LUT files, applied left to right. At least two.
              -o, --output <file>     Output LUT path. Required.
              -s, --size N            Lattice size of the result. Default: largest input size.
              -i, --interp tri|tetra  Interpolation: tri (trilinear) or tetra (tetrahedral). Default: tetra.
            """),
        new(
            "validate",
            "check LUT files for errors and warnings",
            "cube-lut validate <lut>... [--strict] [--range-min F] [--range-max F]",
            """
              <lut>...          LUT files to check. At least one.
              --strict          Also exit 1 when there are warnings, not only errors.
              --range-min F     Lowest valid LUT value. Default: 0.
              --range-max F     Highest valid LUT value. Default: 1.
            """),
        new(
            "resize",
            "resample a LUT to a different lattice size",
            "cube-lut resize <lut> --size N -o <out> [--interp tri|tetra]",
            """
              -s, --size N            New lattice size per axis (33 gives 33^3). Required.
              -o, --output <file>     Output LUT path. Required.
              -i, --interp tri|tetra  Interpolation: tri (trilinear) or tetra (tetrahedral). Default: tetra.
            """),
        new(
            "invert",
            "compute the inverse of a LUT",
            "cube-lut invert <lut> -o <out> [--size N] [--iterations N]",
            """
              -o, --output <file>     Output LUT path. Required.
              -s, --size N            Lattice size of the inverse. Default: size of the input LUT.
              --iterations N          Newton steps allowed per point; at least 1. Default: 40.
              -i, --interp tri|tetra  Interpolation: tri (trilinear) or tetra (tetrahedral). Default: tetra.
            """),
        new(
            "pipe",
            "apply a LUT to raw video frames on stdin/stdout",
            "cube-lut pipe --lut <file> (--width W --height H | --video-size WxH) [--pix-fmt rgb24|rgba|bgr24|bgra] [--interp tri|tetra]",
            """
              -l, --lut <file>        LUT file applied to every frame. Required.
              -W, --width W           Frame width in pixels. Use together with --height.
              -H, --height H          Frame height in pixels. Use together with --width.
              --video-size WxH        Frame size as WxH, e.g. 1920x1080. Cannot be combined with --width/--height.
              --pix-fmt FMT           Raw frame layout: rgb24, rgba, bgr24 or bgra. Default: rgb24.
              -i, --interp tri|tetra  Interpolation: tri (trilinear) or tetra (tetrahedral). Default: tetra.
            """),
    ];

    /// <summary>The overview printed by <c>--help</c>, <c>-h</c> and <c>help</c>, listing every command's synopsis.</summary>
    internal static string Overview { get; } = BuildOverview();

    /// <summary>
    /// Gets the full help for <paramref name="command"/>. Returns <c>false</c> and leaves <paramref name="text"/>
    /// empty when the command is not one of the known commands.
    /// </summary>
    internal static bool TryGet(string command, out string text)
    {
        foreach (Spec spec in Specs)
        {
            if (spec.Name == command)
            {
                text = $"cube-lut {spec.Name} - {spec.Summary}\n\nUsage:\n  {spec.Synopsis}\n\nOptions:\n{spec.Options}";
                return true;
            }
        }

        text = string.Empty;
        return false;
    }

    private static string BuildOverview()
    {
        var sb = new StringBuilder();
        sb.Append(Header).Append("\n\nUsage:\n");
        foreach (Spec spec in Specs)
        {
            sb.Append("  ").Append(spec.Synopsis).Append('\n');
        }

        sb.Append("\nRun 'cube-lut <command> --help' for the options of one command.\n\n");
        sb.Append(Example);
        return sb.ToString();
    }
}
