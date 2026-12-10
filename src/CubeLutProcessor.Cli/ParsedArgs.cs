using System.Globalization;

namespace CubeLutProcessor.Cli;

/// <summary>Minimal POSIX-ish argument parser: positionals, <c>--name value</c>, <c>--name=value</c> and flags.</summary>
internal sealed class ParsedArgs
{
    private static readonly HashSet<string> Flags = new(StringComparer.Ordinal) { "--strict", "--help", "-h" };

    private readonly Dictionary<string, List<string>> _options = new(StringComparer.Ordinal);

    public List<string> Positionals { get; } = [];

    public static ParsedArgs Parse(IEnumerable<string> args)
    {
        var result = new ParsedArgs();
        using var e = args.GetEnumerator();
        while (e.MoveNext())
        {
            string a = e.Current;
            if (a.StartsWith('-') && a.Length > 1)
            {
                int eq = a.IndexOf('=', StringComparison.Ordinal);
                if (eq > 0)
                {
                    result.Add(a[..eq], a[(eq + 1)..]);
                }
                else if (Flags.Contains(a))
                {
                    result.Add(a, "true");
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

    public bool Has(string name) => _options.ContainsKey(name);

    public IReadOnlyList<string> All(string name) => _options.TryGetValue(name, out var v) ? v : [];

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
