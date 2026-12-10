namespace CubeLutProcessor;

/// <summary>Raised when a LUT file cannot be parsed.</summary>
public sealed class LutFormatException : Exception
{
    public LutFormatException()
    {
    }

    public LutFormatException(string message)
        : base(message)
    {
    }

    public LutFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public LutFormatException(string message, int lineNumber)
        : base($"Line {lineNumber}: {message}")
    {
        LineNumber = lineNumber;
    }

    /// <summary>1-based line number where the problem was found, or 0 if not line-specific.</summary>
    public int LineNumber { get; }
}
