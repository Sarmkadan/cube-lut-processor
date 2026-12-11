using CubeLutProcessor;

namespace CubeLutProcessor.Tests;

public class CubeWriterPrecisionTests
{
    [Fact]
    public void WriteCube_RandomFloats_RoundTripBitExact()
    {
        var random = new Random(11);
        var data = new float[3 * 9 * 9 * 9];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = (float)(-2.0 + random.NextDouble() * 6.0);
        }

        var lut = new Lut3D(9, data);
        var back = CubeParser.Parse(LutWriter.ToCubeString(lut));
        Assert.Equal(lut.Data.Length, back.Data.Length);
        for (int i = 0; i < lut.Data.Length; i++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(lut.Data[i]), BitConverter.SingleToInt32Bits(back.Data[i]));
        }
    }

    [Fact]
    public void WriteCube_TinyValues_Survive()
    {
        var lut = TinyLut();
        var back = CubeParser.Parse(LutWriter.ToCubeString(lut));
        Assert.Equal(lut.Data.Length, back.Data.Length);
        for (int i = 0; i < lut.Data.Length; i++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(lut.Data[i]), BitConverter.SingleToInt32Bits(back.Data[i]));
        }
    }

    [Fact]
    public void WriteCube_NeverUsesExponent()
    {
        string text = LutWriter.ToCubeString(TinyLut());
        var rows = text.Split('\n').Where(line => line.Length > 0 && (char.IsDigit(line[0]) || line[0] == '-'));
        Assert.NotEmpty(rows);
        foreach (string row in rows)
        {
            Assert.DoesNotContain('E', row);
            Assert.DoesNotContain('e', row);
        }
    }

    [Fact]
    public void WriteCube_IntegralValues_KeepDecimalPoint()
    {
        string text = LutWriter.ToCubeString(Lut3D.Identity(2));
        Assert.Contains("\n1.0 1.0 1.0\n", text);
    }

    private static Lut3D TinyLut()
    {
        float[] values = [1e-8f, 1.2345678e-10f, 0.001234567f];
        var data = new float[3 * 2 * 2 * 2];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = values[i % values.Length];
        }

        return new Lut3D(2, data);
    }
}
