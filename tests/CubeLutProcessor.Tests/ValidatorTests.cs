using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class ValidatorTests
{
    [Fact]
    public void Validate_Identity_IsCleanAndValid()
    {
        var report = LutValidator.Validate(Lut3D.Identity(17));
        Assert.True(report.IsValid);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void Validate_NaNEntry_IsErrorWithLatticeLocation()
    {
        var data = Lut3D.Identity(3).Data.ToArray();
        data[(1 + (3 * 2)) * 3] = float.NaN; // r=1, g=2, b=0
        var report = LutValidator.Validate(new Lut3D(3, data));
        Assert.False(report.IsValid);
        var issue = Assert.Single(report.Issues, i => i.Code == "non-finite");
        Assert.Equal(7, issue.EntryIndex);
        Assert.Contains("r=1, g=2, b=0", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_OutOfRange_IsWarningOnly()
    {
        var report = LutValidator.Validate(TestLuts.Gain(5, 1.2f));
        Assert.True(report.IsValid);
        Assert.True(report.WarningCount > 0);
        Assert.Contains(report.Issues, i => i.Code == "out-of-range-total");
    }

    [Fact]
    public void Validate_CustomRange_AcceptsHdrValues()
    {
        var report = LutValidator.Validate(TestLuts.Gain(5, 1.2f), 0f, 2f);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void Validate_InvertedDomain_IsError()
    {
        var lut = new Lut3D(2, Lut3D.Identity(2).Data.ToArray(), new Rgb(0f, 1f, 0f), new Rgb(1f, 0.5f, 1f));
        var report = LutValidator.Validate(lut);
        Assert.Contains(report.Issues, i => i.Code == "domain-inverted" && i.Message.Contains('G', StringComparison.Ordinal));
        Assert.False(report.IsValid);
    }

    [Fact]
    public void Validate_ManyIssues_AreCappedAndCounted()
    {
        var data = Enumerable.Repeat(float.PositiveInfinity, 9 * 9 * 9 * 3).ToArray();
        var report = LutValidator.Validate(new Lut3D(9, data), maxEntryIssues: 10);
        Assert.Equal(10, report.Issues.Count(i => i.EntryIndex >= 0));
        Assert.Equal((9 * 9 * 9) - 10, report.SuppressedCount);
    }
}
