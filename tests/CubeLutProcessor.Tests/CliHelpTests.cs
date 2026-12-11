using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

public sealed class CliHelpTests
{
    private static async Task<(int Code, string Out, string Err, byte[] Stdout)> Run(byte[] stdin, params string[] args)
    {
        using var o = new StringWriter();
        using var e = new StringWriter();
        using var si = new MemoryStream(stdin);
        using var so = new MemoryStream();
        int code = await new CliApp(o, e, si, so).RunAsync(args);
        return (code, o.ToString(), e.ToString(), so.ToArray());
    }

    [Fact]
    public async Task Apply_HelpFlag_PrintsApplyUsageExitZero()
    {
        var r = await Run([], "apply", "--help");
        Assert.Equal(0, r.Code);
        Assert.Empty(r.Err);
        Assert.Contains("--interp", r.Out, StringComparison.Ordinal);
        Assert.Contains("--lut", r.Out, StringComparison.Ordinal);
        Assert.DoesNotContain("--pix-fmt", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pipe_ShortHelp_ListsPixFmt()
    {
        var r = await Run([], "pipe", "-h");
        Assert.Equal(0, r.Code);
        Assert.Contains("--pix-fmt", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpCommandWithName_MatchesFlag()
    {
        var flag = await Run([], "apply", "--help");
        var command = await Run([], "help", "apply");
        Assert.Equal(0, command.Code);
        Assert.Equal(flag.Out, command.Out);
    }

    [Fact]
    public async Task UnknownCommandWithHelp_StillUsageError()
    {
        var r = await Run([], "explode", "--help");
        Assert.Equal(2, r.Code);
        Assert.Contains("Unknown command", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_Help_DoesNotLoadFiles()
    {
        var r = await Run([], "validate", "--help", "missing-file.cube");
        Assert.Equal(0, r.Code);
        Assert.Empty(r.Err);
        Assert.Contains("--strict", r.Out, StringComparison.Ordinal);
    }
}
