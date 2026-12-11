# cube-lut-processor

A .NET 10 library and `cube-lut` command-line tool that parses, validates, composes and applies
`.cube` / `.3dl` 3D LUTs to images and raw FFmpeg frame pipes.

## What

- **Parsers**: `.cube` (TITLE, LUT_3D_SIZE, DOMAIN_MIN/MAX, LUT_3D_INPUT_RANGE) and `.3dl`
  (optional input mesh line, 10/12/16-bit integer output with auto-detected depth).
- **Writer**: `.cube` and `.3dl` output.
- **Interpolation**: trilinear and tetrahedral.
- **Transforms**: compose a chain of LUTs into one, resize to a new lattice size, approximate inversion.
- **Validation**: domain errors, NaN/Infinity entries and out-of-range values, with lattice coordinates.
- **Apply**: to SkiaSharp bitmaps / PNG / JPEG / WebP files, and to `rgb24`, `rgba`, `bgr24`, `bgra`
  raw video frames on stdin/stdout.

## Why

Video and photo engineers often need to bake a grade into hundreds of stills or a render pipeline
without opening an NLE. FFmpeg's `lut3d` filter covers playback, but checking a vendor LUT for NaNs,
merging a technical LUT with a creative one, or resampling a 65-point LUT down to 33 points usually
means a one-off script. This tool does those jobs reproducibly from a shell or from C#.

## Install

Requires the .NET 10 SDK.

```bash
git clone <this repository>
cd cube-lut-processor
dotnet build -c Release
dotnet run --project src/CubeLutProcessor.Cli -- --help
```

To install the CLI as a local tool from source:

```bash
dotnet pack src/CubeLutProcessor.Cli -c Release -o ./artifacts
dotnet tool install --tool-path ./tools --add-source ./artifacts CubeLutProcessor.Cli
./tools/cube-lut --help
```

## Quick start

```bash
# Grade a photo with tetrahedral interpolation
cube-lut apply in.png out.png --lut film.cube --interp tetra

# Stack a technical LUT and a creative LUT on the fly
cube-lut apply in.jpg out.jpg --lut logc-to-rec709.cube --lut teal-orange.cube

# Bake two LUTs into one
cube-lut compose a.cube b.cube -o ab.cube

# Check a LUT (exit code 1 on errors; --strict also fails on warnings)
cube-lut validate vendor.cube --strict

# Resample to 33 points, convert format by extension
cube-lut resize big.cube --size 33 -o small.3dl

# Approximate inverse of a monotonic grade
cube-lut invert grade.cube -o grade-inverse.cube

# Between two FFmpeg processes
ffmpeg -i in.mp4 -f rawvideo -pix_fmt rgb24 - \
  | cube-lut pipe --lut film.cube --width 1920 --height 1080 --pix-fmt rgb24 \
  | ffmpeg -f rawvideo -pix_fmt rgb24 -s 1920x1080 -r 25 -i - -c:v libx264 out.mp4
```

Library usage:

```csharp
using CubeLutProcessor;

var lut = LutFile.Load("film.cube");
var report = LutValidator.Validate(lut);
if (!report.IsValid)
{
    foreach (var issue in report.Issues) Console.WriteLine(issue.Message);
}

ImageApplier.ApplyFile("in.png", "out.png", lut, InterpolationMode.Tetrahedral);
```

The library depends only on the managed `SkiaSharp` package. On Linux, add a native asset package to your
application, for example `SkiaSharp.NativeAssets.Linux` (fontconfig-enabled) or
`SkiaSharp.NativeAssets.Linux.NoDependencies` (for Alpine/musl or minimal images), so that `libSkiaSharp.so` is available at runtime.

## Project layout

```
src/CubeLutProcessor        library (Lut3D, parsers, writer, interpolators, transforms, appliers)
src/CubeLutProcessor.Cli    cube-lut command
tests/CubeLutProcessor.Tests xUnit tests using synthetic identity and known-transform LUTs
```

## Roadmap

- v0.1 (current): parsers, writer, trilinear/tetrahedral, compose, resize, invert, validate, image and raw-frame apply.
- v0.2: 1D shaper LUTs in `.cube`, 16-bit raw formats (`rgb48le`, `gbrpf32le`), batch directory apply,
  SIMD sampling path, validation of monotonicity and large discontinuities.
- Later: GPU apply, `.csp` / `.spi3d` formats, ICC/ACES transforms (out of scope for v0.1).

## License

MIT - see [LICENSE](LICENSE).
