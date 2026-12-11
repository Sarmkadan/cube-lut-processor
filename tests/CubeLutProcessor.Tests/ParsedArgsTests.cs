using CubeLutProcessor.Cli;

namespace CubeLutProcessor.Tests;

public sealed class ParsedArgsTests
{
    [Fact]
    public void Parse_SeparatesPositionalsAndOptions()
    {
        var parsed = ParsedArgs.Parse(["a.cube", "-o", "out.cube", "b.cube"]);

        Assert.Equal(["a.cube", "b.cube"], parsed.Positionals);
        Assert.Equal("out.cube", parsed.Get("-o"));
    }

    [Fact]
    public void Parse_EqualsSyntax_SplitsAtFirstEquals()
    {
        var parsed = ParsedArgs.Parse(["--lut=/tmp/a=b.cube"]);

        Assert.Equal("/tmp/a=b.cube", parsed.Get("--lut"));
    }

    [Fact]
    public void Parse_RepeatedOption_AllKeepsOrder_GetReturnsLast()
    {
        var parsed = ParsedArgs.Parse(["--lut", "a", "--lut", "b"]);

        Assert.Equal(["a", "b"], parsed.All("--lut"));
        Assert.Equal("b", parsed.Get("--lut"));
    }

    [Fact]
    public void Parse_Flag_DoesNotConsumeNextToken()
    {
        var parsed = ParsedArgs.Parse(["--strict", "x.cube"]);

        Assert.True(parsed.Has("--strict"));
        Assert.Equal(["x.cube"], parsed.Positionals);
    }

    [Fact]
    public void Parse_ValueOptionAtEnd_Throws()
    {
        var ex = Assert.Throws<CliUsageException>(() => ParsedArgs.Parse(["--size"]));

        Assert.Equal("Option --size requires a value.", ex.Message);
    }

    [Fact]
    public void Parse_NegativeNumberAsValue_IsAccepted()
    {
        var parsed = ParsedArgs.Parse(["--range-min", "-0.5"]);

        Assert.Equal("-0.5", parsed.Get("--range-min"));
    }

    [Fact]
    public void Parse_SingleDash_IsPositional()
    {
        var parsed = ParsedArgs.Parse(["-"]);

        Assert.Equal(["-"], parsed.Positionals);
    }

    [Fact]
    public void Get_ChecksAliasesInGivenOrder()
    {
        var parsed = ParsedArgs.Parse(["-s", "9", "--size", "17"]);

        Assert.Equal("17", parsed.Get("--size", "-s"));
        Assert.Equal("9", parsed.Get("-s", "--size"));
    }

    [Fact]
    public void Get_Missing_ReturnsNull()
    {
        var parsed = ParsedArgs.Parse([]);

        Assert.Null(parsed.Get("--size"));
    }

    [Fact]
    public void Require_Missing_ThrowsNamingFirstAlias()
    {
        var parsed = ParsedArgs.Parse([]);

        var ex = Assert.Throws<CliUsageException>(() => parsed.Require("-o", "--output"));
        Assert.Equal("Missing required option -o.", ex.Message);
    }

    [Fact]
    public void GetInt_ParsesInvariantInteger()
    {
        var parsed = ParsedArgs.Parse(["--size", "33"]);

        Assert.Equal(33, parsed.GetInt("--size"));
    }

    [Fact]
    public void GetInt_NonInteger_Throws()
    {
        var fractional = ParsedArgs.Parse(["--size", "3.5"]);
        var word = ParsedArgs.Parse(["--size", "abc"]);

        var ex1 = Assert.Throws<CliUsageException>(() => fractional.GetInt("--size"));
        Assert.Contains("expects an integer", ex1.Message, StringComparison.Ordinal);

        var ex2 = Assert.Throws<CliUsageException>(() => word.GetInt("--size"));
        Assert.Contains("expects an integer", ex2.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetInt_Missing_ReturnsNull()
    {
        var parsed = ParsedArgs.Parse([]);

        Assert.Null(parsed.GetInt("--size"));
    }

    [Fact]
    public void All_UnknownName_ReturnsEmpty()
    {
        var parsed = ParsedArgs.Parse(["--lut", "a"]);

        Assert.Empty(parsed.All("--nope"));
    }

    [Fact]
    public void Parse_OptionNamesAreCaseSensitive()
    {
        var parsed = ParsedArgs.Parse(["--lut", "x"]);

        Assert.False(parsed.Has("--LUT"));
        Assert.True(parsed.Has("--lut"));

        // Unknown-option check is also case-sensitive: "--LUT" is not a known name at all.
        var ex = Assert.Throws<CliUsageException>(() => ParsedArgs.Parse(["--LUT", "x"]));
        Assert.Equal("Unknown option --LUT.", ex.Message);
    }
}
