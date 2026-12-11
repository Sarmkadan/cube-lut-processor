using System.Diagnostics;
using System.Globalization;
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

    [Fact]
    public void Validate_Messages_UseInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var report = LutValidator.Validate(TestLuts.Gain(3, 1.5f));
            var issue = Assert.Single(report.Issues, i => i.Code == "out-of-range" && i.EntryIndex == 2);
            Assert.Contains("1.5", issue.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("1,5", issue.Message, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Validate_LargeCap_RunsInLinearTime()
    {
        var data = Enumerable.Repeat(float.PositiveInfinity, 65 * 65 * 65 * 3).ToArray();
        var stopwatch = Stopwatch.StartNew();
        var report = LutValidator.Validate(new Lut3D(65, data), maxEntryIssues: 5000);
        stopwatch.Stop();
        Assert.Equal(5000, report.Issues.Count(i => i.EntryIndex >= 0));
        Assert.Equal((65 * 65 * 65) - 5000, report.SuppressedCount);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Validation took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Validate_NegativeCap_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LutValidator.Validate(Lut3D.Identity(3), maxEntryIssues: -1));
    }

    [Fact]
    public void Validate_InvertedRange_Throws()
    {
        Assert.Throws<ArgumentException>(() => LutValidator.Validate(Lut3D.Identity(3), rangeMin: 1f, rangeMax: 0f));
    }

    [Fact]
    public void Validate_ZeroCap_SuppressesAllEntryIssues()
    {
        var report = LutValidator.Validate(TestLuts.Gain(5, 1.2f), maxEntryIssues: 0);
        Assert.DoesNotContain(report.Issues, i => i.EntryIndex >= 0);
        Assert.Contains(report.Issues, i => i.Code == "out-of-range-total");
        Assert.Equal((5 * 5 * 5) - (4 * 4 * 4), report.SuppressedCount);
    }
}
