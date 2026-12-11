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
        ArgumentNullException.ThrowIfNull(lut);
        ArgumentException.ThrowIfNullOrEmpty(path);

        string ext = Path.GetExtension(path).ToUpperInvariant();
        if (ext is not (".CUBE" or ".3DL"))
        {
            throw new LutFormatException($"Unsupported LUT extension '{ext}'. Use .cube or .3dl.");
        }

        if (ext == ".3DL" && (lut.DomainMin != new Rgb(0f, 0f, 0f) || lut.DomainMax != new Rgb(1f, 1f, 1f)))
        {
            throw new LutFormatException(".3dl cannot store a custom input domain; resize into the 0..1 domain or save as .cube");
        }

        // Write to a sibling temp file and move it over the destination only once the write succeeded,
        // so a failed save never truncates or replaces an existing file.
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new StreamWriter(temp))
            {
                if (ext == ".CUBE")
                {
                    LutWriter.WriteCube(lut, writer);
                }
                else
                {
                    LutWriter.Write3dl(lut, writer);
                }
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }
}
