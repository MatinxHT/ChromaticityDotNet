# ChromaticityDotNet

[中文（主文档）](README.md) | English

[![NuGet](https://img.shields.io/nuget/v/ChromaticityDotNet)](https://www.nuget.org/packages/ChromaticityDotNet)
[![Code: MIT](https://img.shields.io/badge/Code-MIT-yellow.svg)](LICENSE)

**From reflectance spectra to colors, color differences and grade charts.**

ChromaticityDotNet combines a .NET color calculation library with a browser toolbox for spectral analysis, color comparison and textile color evaluation.

**[Open the online toolbox →](https://chromaticitydotnet.martinphysics.club/?utm_source=GithubREADME)** · [NuGet](https://www.nuget.org/packages/ChromaticityDotNet) · [User guide (Chinese)](apps/README.md)

[![Wavelength tool showing the white point, sample, wavelength rays and Planckian locus in xy and u′v′ diagrams](assets/screenshots/wavelength.jpg)](https://chromaticitydotnet.martinphysics.club/tools/wavelength.html)

View the sample, dominant and complementary wavelengths, and Planckian locus in CIE xy and u′v′ diagrams.

## Online tools

No installation required. All user input is processed locally in the browser. The interface supports Simplified Chinese and English.

| Tool | What you can do |
| --- | --- |
| [01 Spectral color and inconstancy](https://chromaticitydotnet.martinphysics.club/tools/spectrum.html) | Calculate color values from reflectance and compare one material under up to 50 catalog illuminants. |
| [02 Batch color differences](https://chromaticitydotnet.martinphysics.club/tools/difference.html) | Compare standards and samples with CIE76, CMC and CIEDE2000, including lightness, chroma and hue evaluations. |
| [03 Color conversion](https://chromaticitydotnet.martinphysics.club/tools/conversion.html) | Convert XYZ, Lab, Luv, xyY, sRGB and HEX; inspect LCh, HSL, HSV and other results. |
| [04 Standard illuminants](https://chromaticitydotnet.martinphysics.club/tools/illuminant.html) | Explore 50 CIE illuminant spectra, integrated white points, CCT, Duv and color rendering indices. |
| [05 Color grade charts](https://chromaticitydotnet.martinphysics.club/tools/grades.html) | Generate L\*/C\*/h° scales and composite charts, switch lightness layers, calculate target colors and analyze sample grades. |
| [06 Dominant and complementary wavelengths](https://chromaticitydotnet.martinphysics.club/tools/wavelength.html) | Enter xy or u′v′ coordinates, choose a standard or custom white point, and calculate and plot wavelengths. |
| [07 Textile metamerism](https://chromaticitydotnet.martinphysics.club/tools/metamerism.html) | Compare reflectances under selected illuminants or a measured SPD and check tolerance pass rates. |

## In the application

Actual application screenshots, shown with the Chinese interface. Click an image to enlarge it.

| Read colors from a spectrum | Inspect standard illuminant samples |
| --- | --- |
| [![Reflectance curve, sRGB preview and color-space values](assets/screenshots/spectrum.jpg)](assets/screenshots/spectrum.jpg) | [![D65 spectrum at 1 nm intervals, with the 560 nm sample selected](assets/screenshots/illuminant.jpg)](assets/screenshots/illuminant.jpg) |
| Inspect the reflectance curve, screen preview and color values. | Select an illuminant, observer and wavelength range, then inspect individual samples. |
| **Generate color grade charts** | **Compare matches under different lights** |
| [![Composite grade chart with the L+1, C+2, h+1 chip selected and compared with the standard](assets/screenshots/color-grades.jpg)](assets/screenshots/color-grades.jpg) | [![Synthetic metameric pair compared under five illuminants, with Lab values, swatches and color differences](assets/screenshots/metamerism.jpg)](assets/screenshots/metamerism.jpg) |
| Select a C\*/h° chip, switch L\* layers and inspect coordinates, color differences and hue shifts. | The synthetic example has ΔE₀₀ = 0.0882 under D65 and 4.3534 under U3000. |

Screen swatches are sRGB approximations with gamut clipping. Evaluate results using the calculation conditions and measured spectra.

## Use in a .NET project

```sh
dotnet add package ChromaticityDotNet
```

```csharp
using ChromaticityDotNet.Controller;
using static ChromaticityDotNet.Model.DataModel;

var standard = new CIELAB(50, 20, -30);
var sample = new CIELAB(52, 18, -28);
var result = ChromaticityMatch.CompareColors(standard, sample);

Console.WriteLine($"ΔE00 = {result.DeltaE2000:F4}");
Console.WriteLine(result.Evaluation.LightnessCommentsEnglish); // Lighter
```

Use `ChromaticityConversion.REFToColor` for full-precision color and a matching white, and `ChromaticityMatch.CompareSpectra` to evaluate a pair of reflectances across illuminants. The library also provides reflectance-to-XYZ calculations, color-space conversions, CIE94 differences, standard illuminant data, wavelengths, CCT/Duv and CRI. Compare Lab values using the same reference white and observer; see the [API reference and numerical conventions](docs/api.en.md).

| Package | Purpose | Target frameworks |
| --- | --- | --- |
| `ChromaticityDotNet` | Color calculations, CIE data and shared diagram data, without UI dependencies. | .NET Standard 2.0 / .NET 10 |
| [`ChromaticityDotNet.OxyplotDiagram`](src/ChromaticityDotNet.OxyplotDiagram/README.md) | OxyPlot xy / u′v′ plot models. | .NET Standard 2.0 / .NET 10 |
| [`ChromaticityDotNet.AvaloniaDiagram`](src/ChromaticityDotNet.AvaloniaDiagram/README.md) | Avalonia chromaticity, LCh and interactive spectrum controls. | .NET 8 / .NET 10 |

## Documentation and licensing

- [Browser tool guide and examples (Chinese)](apps/README.md)
- [API, precision and calculation conditions](docs/api.en.md)
- [Build and development](docs/development.en.md)
- [CIE data sources](reference/README.md) · [Data licensing and attribution](CIE-DATA-NOTICE.md)

Code is licensed under [MIT](LICENSE); bundled CIE data are licensed under [CC BY-SA 4.0](CIE-DATA-NOTICE.md). The Chinese documentation is authoritative.
