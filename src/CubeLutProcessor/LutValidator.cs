using System.Globalization;

namespace CubeLutProcessor;

public enum ValidationSeverity
{
    Warning,
    Error,
}

/// <summary>A single validation finding. <see cref="EntryIndex"/> is -1 for LUT-wide issues.</summary>
public sealed record ValidationIssue(ValidationSeverity Severity, string Code, string Message, int EntryIndex = -1);

public sealed class ValidationReport
{
    internal ValidationReport(IReadOnlyList<ValidationIssue> issues, int suppressed)
    {
        Issues = issues;
        SuppressedCount = suppressed;
    }

    public IReadOnlyList<ValidationIssue> Issues { get; }

    /// <summary>Number of per-entry issues beyond the reporting limit.</summary>
    public int SuppressedCount { get; }

    public bool IsValid => !Issues.Any(i => i.Severity == ValidationSeverity.Error);

    public int ErrorCount => Issues.Count(i => i.Severity == ValidationSeverity.Error);

    public int WarningCount => Issues.Count(i => i.Severity == ValidationSeverity.Warning);
}

/// <summary>Checks a LUT for domain errors, non-finite values and out-of-range outputs.</summary>
public static class LutValidator
{
    public static ValidationReport Validate(Lut3D lut, float rangeMin = 0f, float rangeMax = 1f, int maxEntryIssues = 50)
    {
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentOutOfRangeException.ThrowIfNegative(maxEntryIssues);
        if (float.IsNaN(rangeMin) || float.IsNaN(rangeMax))
        {
            throw new ArgumentException("Range bounds must not be NaN.");
        }

        if (rangeMin > rangeMax)
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"rangeMin {rangeMin} must not be greater than rangeMax {rangeMax}."));
        }

        var issues = new List<ValidationIssue>();
        int suppressed = 0;
        int entryIssues = 0;

        CheckDomain(lut.DomainMin, lut.DomainMax, issues);

        var d = lut.Data;
        int nonFinite = 0;
        int outOfRange = 0;
        for (int e = 0; e < lut.EntryCount; e++)
        {
            float r = d[e * 3];
            float g = d[(e * 3) + 1];
            float b = d[(e * 3) + 2];
            if (!float.IsFinite(r) || !float.IsFinite(g) || !float.IsFinite(b))
            {
                nonFinite++;
                Add(new ValidationIssue(ValidationSeverity.Error, "non-finite", string.Create(CultureInfo.InvariantCulture, $"Entry {Describe(lut, e)} contains NaN or Infinity ({r}, {g}, {b})."), e));
                continue;
            }

            if (r < rangeMin || g < rangeMin || b < rangeMin || r > rangeMax || g > rangeMax || b > rangeMax)
            {
                outOfRange++;
                Add(new ValidationIssue(ValidationSeverity.Warning, "out-of-range", string.Create(CultureInfo.InvariantCulture, $"Entry {Describe(lut, e)} = ({r}, {g}, {b}) is outside [{rangeMin}, {rangeMax}]."), e));
            }
        }

        if (nonFinite > 0)
        {
            issues.Add(new ValidationIssue(ValidationSeverity.Error, "non-finite-total", $"{nonFinite} entries contain NaN or Infinity."));
        }

        if (outOfRange > 0)
        {
            issues.Add(new ValidationIssue(ValidationSeverity.Warning, "out-of-range-total", $"{outOfRange} entries are outside [{rangeMin}, {rangeMax}]; output will be clipped."));
        }

        return new ValidationReport(issues, suppressed);

        void Add(ValidationIssue issue)
        {
            if (entryIssues < maxEntryIssues)
            {
                issues.Add(issue);
                entryIssues++;
            }
            else
            {
                suppressed++;
            }
        }
    }

    private static void CheckDomain(Rgb min, Rgb max, List<ValidationIssue> issues)
    {
        ReadOnlySpan<char> names = ['R', 'G', 'B'];
        ReadOnlySpan<float> mins = [min.R, min.G, min.B];
        ReadOnlySpan<float> maxs = [max.R, max.G, max.B];
        for (int c = 0; c < 3; c++)
        {
            if (!float.IsFinite(mins[c]) || !float.IsFinite(maxs[c]))
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, "domain-non-finite", $"Domain on channel {names[c]} is not finite."));
            }
            else if (mins[c] >= maxs[c])
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, "domain-inverted", string.Create(CultureInfo.InvariantCulture, $"DOMAIN_MIN {mins[c]} >= DOMAIN_MAX {maxs[c]} on channel {names[c]}.")));
            }
        }
    }

    private static string Describe(Lut3D lut, int entry)
    {
        int n = lut.Size;
        int r = entry % n;
        int g = entry / n % n;
        int b = entry / (n * n);
        return $"#{entry} [r={r}, g={g}, b={b}]";
    }
}
