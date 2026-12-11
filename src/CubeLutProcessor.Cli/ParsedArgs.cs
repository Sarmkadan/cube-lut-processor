using System.Globalization;

namespace CubeLutProcessor.Cli;

/// <summary>Minimal POSIX-ish argument parser: positionals, <c>--name value</c>, <c>--name=value</c> and flags.</summary>
internal sealed class ParsedArgs
{
    private static readonly HashSet<string> Flags = new(StringComparer.Ordinal) { "--strict", "--help", "-h" };

    private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
    {
        "--lut", "-l", "--interp", "-i", "-o", "--output", "--size", "-s",
        "--range-min", "--range-max", "--iterations", "--width", "-W", "--height", "-H",
        "--pix-fmt", "--video-size",
        "--strict", "--help", "-h",
    };

    private readonly Dictionary<string, List<string>> _options = new(StringComparer.Ordinal);

    private readonly List<(int Seq, string Name, string Value)> _ordered = [];

    public List<string> Positionals { get; } = [];

    public static ParsedArgs Parse(IEnumerable<string> args)
    {
        var result = new ParsedArgs();
        using var e = args.GetEnumerator();
        while (e.MoveNext())
        {
            string a = e.Current;
            if (a == "--")
            {
                while (e.MoveNext())
                {
                    result.Positionals.Add(e.Current);
                }

                break;
            }

            if (a.StartsWith('-') && a.Length > 1)
            {
                int eq = a.IndexOf('=', StringComparison.Ordinal);
                string name = eq > 0 ? a[..eq] : a;
                if (!KnownOptions.Contains(name))
                {
                    throw new CliUsageException($"Unknown option {name}.{SuggestionFor(name)}");
                }

                if (Flags.Contains(name))
                {
                    if (eq > 0)
                    {
                        throw new CliUsageException($"Option {name} does not take a value.");
                    }

                    result.Add(name, "true");
                }
                else if (eq > 0)
                {
                    result.Add(name, a[(eq + 1)..]);
                }
                else
                {
                    if (!e.MoveNext())
                    {
                        throw new CliUsageException($"Option {a} requires a value.");
                    }

                    result.Add(a, e.Current);
                }
            }
            else
            {
                result.Positionals.Add(a);
            }
        }

        return result;
    }

    private static string SuggestionFor(string unknown)
    {
        string? candidate = null;
        foreach (string known in KnownOptions)
        {
            if (!known.StartsWith("--", StringComparison.Ordinal) || Levenshtein(unknown, known) > 2)
            {
                continue;
            }

            if (candidate is not null)
            {
                return string.Empty;
            }

            candidate = known;
        }

        return candidate is null ? string.Empty : $" Did you mean {candidate}?";
    }

    private static int Levenshtein(string a, string b)
    {
        int[] prev = new int[b.Length + 1];
        int[] curr = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            prev[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[b.Length];
    }

    public bool Has(string name) => _options.ContainsKey(name);

    public IReadOnlyList<string> All(string name) => _options.TryGetValue(name, out var v) ? v : [];

    /// <summary>Returns the values of all given option names in command-line order, across aliases; empty if none were given.</summary>
    public IReadOnlyList<string> AllOrdered(params string[] names)
    {
        var wanted = new HashSet<string>(names, StringComparer.Ordinal);
        return _ordered
            .Where(e => wanted.Contains(e.Name))
            .OrderBy(e => e.Seq)
            .Select(e => e.Value)
            .ToList();
    }

    public string? Get(params string[] names)
    {
        foreach (string n in names)
        {
            if (_options.TryGetValue(n, out var v))
            {
                return v[^1];
            }
        }

        return null;
    }

    public string Require(params string[] names) =>
        Get(names) ?? throw new CliUsageException($"Missing required option {names[0]}.");

    public int? GetInt(params string[] names)
    {
        string? s = Get(names);
        if (s is null)
        {
            return null;
        }

        if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
        {
            throw new CliUsageException($"Option {names[0]} expects an integer, got '{s}'.");
        }

        return v;
    }

    private void Add(string name, string value)
    {
        if (!_options.TryGetValue(name, out var list))
        {
            list = [];
            _options[name] = list;
        }

        list.Add(value);
        _ordered.Add((_ordered.Count, name, value));
    }
}

internal sealed class CliUsageException : Exception
{
    public CliUsageException()
    {
    }

    public CliUsageException(string message)
        : base(message)
    {
    }

    public CliUsageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
