namespace CubeLutProcessor;

/// <summary>An RGB triple in floating point.</summary>
public readonly record struct Rgb(float R, float G, float B)
{
    public static Rgb operator +(Rgb a, Rgb b) => new(a.R + b.R, a.G + b.G, a.B + b.B);

    public static Rgb operator -(Rgb a, Rgb b) => new(a.R - b.R, a.G - b.G, a.B - b.B);

    public static Rgb operator *(Rgb a, float s) => new(a.R * s, a.G * s, a.B * s);

    public Rgb Clamp(Rgb min, Rgb max) => new(
        Math.Clamp(R, min.R, max.R),
        Math.Clamp(G, min.G, max.G),
        Math.Clamp(B, min.B, max.B));

    public float MaxAbsDifference(Rgb other) =>
        MathF.Max(MathF.Abs(R - other.R), MathF.Max(MathF.Abs(G - other.G), MathF.Abs(B - other.B)));
}
