# 构建与开发

[项目首页](../README.md) · [English](development.en.md) · [浏览器工具指南](../apps/README.md)

## 项目目录与绘图适配

三个库项目统一放在 `src/`：

| 项目 | 职责 |
| --- | --- |
| `src/ChromaticityDotNet` | 原计算库及 `ChromaticityDotNet.Diagrams` 命名空间 |
| [`src/ChromaticityDotNet.OxyplotDiagram`](../src/ChromaticityDotNet.OxyplotDiagram/README.md) | QuantumSpect 的 xy / u′v′ 图表模型，仅依赖主库与 `OxyPlot.Core` |
| [`src/ChromaticityDotNet.AvaloniaDiagram`](../src/ChromaticityDotNet.AvaloniaDiagram/README.md) | Avalonia 的 xy / u′v′、LCh 和可选择波长的光谱控件 |

`ChromaticityDotNet.Diagrams` 是主包内的命名空间，没有单独的项目或包。
它管理未舍入的坐标投影、色度背景、波长/CCT 图形数据、LCh 几何与背景，以及光谱采样快照。
主库不依赖 Avalonia 或 OxyPlot；两套适配通过引用主库复用这些数据。
三个库共用 `src/Directory.Build.props` 中的版本、作者和打包元数据，由 `.github/workflows/dotnet.yml` 通过 NuGet Trusted Publishing 同步发布，并附加到同一个 GitHub Release。
从 1.0.5 起，`<Version>` 使用 `主版本.次版本.补丁版本` 三段格式。`ChromaticityDotNetCore.Version` 和浏览器工具箱显示程序集版本的前三段，程序集元数据中的第四段为 0。

主包与 OxyPlot 包支持 `netstandard2.0` 和 `net10.0`；Avalonia 包支持 `net8.0` 和 `net10.0`。
Avalonia 12.1.2 本身要求 .NET 8 或更高版本，无法用于 `netstandard2.0` 项目；与 UI 无关的绘图数据和几何仍在主包中。

测试合并为两个项目：`tests/ChromaticityDotNet.Tests` 包含计算库与 OxyPlot 测试；
`apps/Chromaticity.Tools.Tests` 包含应用与 Avalonia 控件测试。根 solution 统一运行两者。
`apps/` 保存浏览器工具，`reference/` 和 `tools/` 分别保存 CIE 数据与数据/构建工具。

```sh
dotnet build ChromaticityDotNet.sln -c Release -p:GeneratePackageOnBuild=false
dotnet test ChromaticityDotNet.sln -c Release --no-build --logger "console;verbosity=minimal"
```

## 本地运行浏览器应用

需要 .NET 10 SDK 和实际构建 SDK 中的 `wasm-tools` 工作负载。以下命令从仓库根目录运行：

```sh
dotnet workload install wasm-tools
dotnet run --project apps/Chromaticity.Tools.Browser/Chromaticity.Tools.Browser.csproj
```

打开 `http://localhost:5235`。首页与七个工具分别有独立入口，支持在多个标签页计算。

## 发布文件预览

```sh
dotnet publish apps/Chromaticity.Tools.Browser/Chromaticity.Tools.Browser.csproj -c Release -p:GeneratePackageOnBuild=false
python3 apps/prepare_site.py
python3 -m http.server 8080 --directory artifacts/site
```

打开 `http://localhost:8080`。`prepare_site.py` 拒绝覆盖已有目录；再次预览时传入新的输出目录。自定义发布目录时，使用 `--publish-dir` 指向同次发布的文件。

SDK 升级、WASM 启动排查、Cloudflare Pages 配置、字体与既有验证记录见[应用开发说明](app-development.md)。
