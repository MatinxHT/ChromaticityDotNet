# Build and development

[Project home](../README.en.md) · [中文](development.md) · [Browser tool guide (Chinese)](../apps/README.md)

## Source layout and diagram adapters

The three libraries are under `src/`: `ChromaticityDotNet`,
[`ChromaticityDotNet.OxyplotDiagram`](../src/ChromaticityDotNet.OxyplotDiagram/README.md), and
[`ChromaticityDotNet.AvaloniaDiagram`](../src/ChromaticityDotNet.AvaloniaDiagram/README.md).
Version and package metadata are shared through `src/Directory.Build.props`.
Starting with 1.0.5, use `major.minor.patch` for `<Version>`. Both `ChromaticityDotNetCore.Version` and the browser tools display the first three components of the assembly version. The revision in assembly metadata is zero.

**`ChromaticityDotNet.Diagrams` is a namespace in the main package**, not a separate
project or package. It contains full-precision projections, backgrounds,
wavelength/CCT diagram data, LCh geometry and immutable spectral samples.
The OxyPlot adapter provides `Cie1931Plot` / `Cie1976Plot` using only OxyPlot.Core;
the host supplies the platform-specific PlotView. The Avalonia adapter provides
bindable `ChromaticityDiagram`, `LchPlot` and interactive `SpectrumPlot` controls.
Spectral selection uses actual samples on uniform or irregular wavelength grids,
without interpolating selected values. Fonts and label translations come from
the host. The main package has no UI dependencies. `.github/workflows/dotnet.yml`
publishes all three packages using NuGet Trusted Publishing and attaches them to
the same GitHub Release.

The main and OxyPlot packages target `netstandard2.0` and `net10.0`. The Avalonia
package targets `net8.0` and `net10.0` because Avalonia 12.1.2 requires .NET 8 or
later. Framework-independent diagram data and geometry stay in the main package.

Tests are consolidated into two projects: `tests/ChromaticityDotNet.Tests` covers
the main library and OxyPlot; `apps/Chromaticity.Tools.Tests` covers the application
and Avalonia controls. The root solution runs both. Browser tools remain under
`apps/`, archived CIE data under `reference/`, and data/build utilities under `tools/`.

```sh
dotnet build ChromaticityDotNet.sln -c Release -p:GeneratePackageOnBuild=false
dotnet test ChromaticityDotNet.sln -c Release --no-build --logger "console;verbosity=minimal"
```

## Run the browser application

Use the .NET 10 SDK with the `wasm-tools` workload installed for that SDK. Run from the repository root:

```sh
dotnet workload install wasm-tools
dotnet run --project apps/Chromaticity.Tools.Browser/Chromaticity.Tools.Browser.csproj
```

Open `http://localhost:5235`. The home page and all seven tools have separate URLs and can run in separate tabs.

## Preview a published build

```sh
dotnet publish apps/Chromaticity.Tools.Browser/Chromaticity.Tools.Browser.csproj -c Release -p:GeneratePackageOnBuild=false
python3 apps/prepare_site.py
python3 -m http.server 8080 --directory artifacts/site
```

Open `http://localhost:8080`. The preparation script refuses to overwrite an existing directory; pass a new output directory for another preview. For a custom publish directory, pass `--publish-dir` with the files from the same publish operation.

See the [application development notes (Chinese)](app-development.md) for SDK upgrades, WASM startup troubleshooting, Cloudflare Pages, fonts and previous validation records.
