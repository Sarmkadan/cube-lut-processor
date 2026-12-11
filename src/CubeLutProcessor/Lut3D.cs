namespace CubeLutProcessor;

/// <summary>
/// A 3D lookup table: an N x N x N lattice of RGB output triples over an input domain.
/// Storage order follows the .cube convention: red varies fastest, then green, then blue.
/// </summary>
public sealed class Lut3D
{
    /// <summary>Smallest lattice size accepted.</summary>
    public const int MinSize = 2;

    /// <summary>Largest lattice size accepted (256^3 entries).</summary>
    public const int MaxSize = 256;

    private readonly float[] _data;

    public Lut3D(int size, float[] data, Rgb? domainMin = null, Rgb? domainMax = null, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (size < MinSize || size > MaxSize)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, $"LUT size must be between {MinSize} and {MaxSize}.");
        }

        long expected = (long)size * size * size * 3;
        if (data.Length != expected)
        {
            throw new ArgumentException($"Expected {expected} floats for a {size}^3 LUT but got {data.Length}.", nameof(data));
        }

        Size = size;
        _data = data;
        DomainMin = domainMin ?? new Rgb(0f, 0f, 0f);
        DomainMax = domainMax ?? new Rgb(1f, 1f, 1f);
        Title = title;
    }

    public int Size { get; }

    public Rgb DomainMin { get; }

    public Rgb DomainMax { get; }

    public string? Title { get; }

    /// <summary>Number of lattice points (Size^3).</summary>
    public int EntryCount => Size * Size * Size;

    /// <summary>Raw interleaved RGB storage, red-fastest order.</summary>
    public ReadOnlySpan<float> Data => _data;

    internal float[] RawData => _data;

    public Rgb this[int r, int g, int b]
    {
        get
        {
            int i = Offset(r, g, b);
            return new Rgb(_data[i], _data[i + 1], _data[i + 2]);
        }
    }

    internal int Offset(int r, int g, int b) => (((b * Size) + g) * Size + r) * 3;

    /// <summary>Creates an identity LUT over the unit domain.</summary>
    public static Lut3D Identity(int size, string? title = null) => FromFunction(size, c => c, title: title);

    /// <summary>Builds a LUT by evaluating <paramref name="transform"/> at each lattice point of the domain.</summary>
    public static Lut3D FromFunction(int size, Func<Rgb, Rgb> transform, Rgb? domainMin = null, Rgb? domainMax = null, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (size < MinSize || size > MaxSize)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, $"LUT size must be between {MinSize} and {MaxSize}.");
        }

        var min = domainMin ?? new Rgb(0f, 0f, 0f);
        var max = domainMax ?? new Rgb(1f, 1f, 1f);
        var data = new float[size * size * size * 3];
        var xs = AxisCoordinates(size, min.R, max.R);
        var ys = AxisCoordinates(size, min.G, max.G);
        var zs = AxisCoordinates(size, min.B, max.B);
        int i = 0;
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int r = 0; r < size; r++)
                {
                    var input = new Rgb(xs[r], ys[g], zs[b]);
                    var o = transform(input);
                    data[i++] = o.R;
                    data[i++] = o.G;
                    data[i++] = o.B;
                }
            }
        }

        return new Lut3D(size, data, min, max, title);
    }

    private static float[] AxisCoordinates(int size, float lo, float hi)
    {
        var axis = new float[size];
        for (int i = 0; i < size; i++)
        {
            axis[i] = Coord(i, size, lo, hi);
        }

        return axis;
    }

    // Endpoints are returned verbatim: lo + (hi - lo) * 1 is not always exactly hi in single precision.
    private static float Coord(int i, int size, float lo, float hi)
    {
        if (i == 0)
        {
            return lo;
        }

        if (i == size - 1)
        {
            return hi;
        }

        return lo + ((hi - lo) * (i / (float)(size - 1)));
    }
}
