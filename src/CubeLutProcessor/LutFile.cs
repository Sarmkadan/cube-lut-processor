namespace CubeLutProcessor;

/// <summary>Loads and saves LUTs choosing the format from the file extension.</summary>
public static class LutFile
{
    public static Lut3D Load(string path)
    {
        string ext = Path.GetExtension(path).ToUpperInvariant();
        return ext switch
        {
            ".CUBE" => CubeParser.ParseFile(path),
            ".3DL" => ThreeDlParser.ParseFile(path),
            _ => throw new LutFormatException($"Unsupported LUT extension '{ext}'. Use .cube or .3dl."),
        };
    }

    public static void Save(Lut3D lut, string path)
    {
        string ext = Path.GetExtension(path).ToUpperInvariant();
        using var writer = new StreamWriter(path);
        switch (ext)
        {
            case ".CUBE":
                LutWriter.WriteCube(lut, writer);
                break;
            case ".3DL":
                LutWriter.Write3dl(lut, writer);
                break;
            default:
                throw new LutFormatException($"Unsupported LUT extension '{ext}'. Use .cube or .3dl.");
        }
    }
}
