using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

public sealed class ParsedArgsStrictnessTests
{
    [Fact]
    public void Parse_UnknownOption_Throws()
    {
        var ex = Assert.Throws<CliUsageException>(() => ParsedArgs.Parse(["--strcit", "a.cube"]));
        Assert.Contains("Unknown option --strcit", ex.Message, StringComparison.Ordinal);
        Assert.Contains("--strict", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_UnknownOptionWithEquals_Throws()
    {
        var ex = Assert.Throws<CliUsageException>(() => ParsedArgs.Parse(["--foo=1"]));
        Assert.Contains("Unknown option --foo", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Did you mean", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AllOrdered_InterleavedNames_ReturnsArgumentOrder()
    {
        var parsed = ParsedArgs.Parse(["-l", "a", "--lut", "b", "-l", "c"]);
        Assert.Equal(["a", "b", "c"], parsed.AllOrdered("--lut", "-l"));
    }

    [Fact]
    public void Parse_DoubleDash_TreatsRestAsPositionals()
    {
        var parsed = ParsedArgs.Parse(["-o", "out.cube", "--", "-weird.cube", "--lut"]);
        Assert.Equal(["-weird.cube", "--lut"], parsed.Positionals);
        Assert.Equal("out.cube", parsed.Get("-o"));
    }

    [Fact]
    public void Parse_FlagWithValue_Throws()
    {
        var ex = Assert.Throws<CliUsageException>(() => ParsedArgs.Parse(["--strict=yes"]));
        Assert.Contains("--strict", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--lut")]
    [InlineData("-l")]
    [InlineData("--interp")]
    [InlineData("-i")]
    [InlineData("-o")]
    [InlineData("--output")]
    [InlineData("--size")]
    [InlineData("-s")]
    [InlineData("--range-min")]
    [InlineData("--range-max")]
    [InlineData("--iterations")]
    [InlineData("--width")]
    [InlineData("-W")]
    [InlineData("--height")]
    [InlineData("-H")]
    [InlineData("--pix-fmt")]
    [InlineData("--video-size")]
    public void Parse_AllCurrentOptions_AreAccepted(string option)
    {
        var parsed = ParsedArgs.Parse([option, "value"]);
        Assert.Equal("value", parsed.Get(option));
        Assert.Empty(parsed.Positionals);

        var withEquals = ParsedArgs.Parse([$"{option}=value"]);
        Assert.Equal("value", withEquals.Get(option));
    }

    [Theory]
    [InlineData("--strict")]
    [InlineData("--help")]
    [InlineData("-h")]
    public void Parse_AllCurrentFlags_AreAccepted(string flag)
    {
        Assert.True(ParsedArgs.Parse([flag]).Has(flag));
    }
}
