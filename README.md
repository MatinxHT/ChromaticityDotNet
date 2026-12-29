# ChromaticityDotNet

中文（主文档） | [English](README.en.md)

[![NuGet](https://img.shields.io/nuget/v/ChromaticityDotNet)](https://www.nuget.org/packages/ChromaticityDotNet)
[![Code: MIT](https://img.shields.io/badge/Code-MIT-yellow.svg)](LICENSE)

**从反射光谱到颜色、色差与色卡。**

ChromaticityDotNet 提供 .NET 色彩计算库和浏览器色彩工具箱，用于光谱分析、颜色比较与纺织品配色评价。

**[打开在线工具箱 →](https://chromaticitydotnet.martinphysics.club/?utm_source=GithubREADME)** · [NuGet](https://www.nuget.org/packages/ChromaticityDotNet) · [使用指南](apps/README.md)

[![主波长与补色波长工具：在 xy 与 u′v′ 色度图上查看白点、样品、波长射线与普朗克轨迹](assets/screenshots/wavelength.jpg)](https://chromaticitydotnet.martinphysics.club/tools/wavelength.html)

在 CIE xy 与 u′v′ 色度图中，同时查看样品位置、主波长、补色波长与普朗克轨迹。

## 在线工具

无需安装，所有用户输入均在浏览器本地计算，支持简体中文与 English。

| 工具 | 可以做什么 |
| --- | --- |
| [01 光谱颜色与不恒常性](https://chromaticitydotnet.martinphysics.club/tools/spectrum.html) | 从反射率计算颜色值，比较同一材料在最多 50 种目录光源下的颜色变化。 |
| [02 批量色差](https://chromaticitydotnet.martinphysics.club/tools/difference.html) | 比较标样与多个样品，计算 CIE76、CMC、CIEDE2000，查看明度、彩度和色相评价。 |
| [03 颜色转换](https://chromaticitydotnet.martinphysics.club/tools/conversion.html) | 转换 XYZ、Lab、Luv、xyY、sRGB 与 HEX，查看 LCh、HSL、HSV 等结果。 |
| [04 标准光源](https://chromaticitydotnet.martinphysics.club/tools/illuminant.html) | 查询 50 条 CIE 光源光谱、积分白点、CCT、Duv 与显色指数。 |
| [05 色差评级色卡](https://chromaticitydotnet.martinphysics.club/tools/grades.html) | 生成 L\*/C\*/h° 分级色带与复合色卡，切换明度层，推算目标色并分析样本等级。 |
| [06 主波长与补色波长](https://chromaticitydotnet.martinphysics.club/tools/wavelength.html) | 输入 xy 或 u′v′，以标准光源或自定义白点计算波长并查看色度图。 |
| [07 纺织品同色异谱](https://chromaticitydotnet.martinphysics.club/tools/metamerism.html) | 对比两条反射光谱，自选目录光源或加入实测 SPD，查看色差和合格率。 |

## 实际效果

以下为应用实景，点击图片查看大图。

| 从光谱读出颜色 | 逐点查询标准光源 |
| --- | --- |
| [![反射率曲线、sRGB 预览与多种颜色值](assets/screenshots/spectrum.jpg)](assets/screenshots/spectrum.jpg) | [![D65 标准光源的 1 nm 光谱与 560 nm 读数](assets/screenshots/illuminant.jpg)](assets/screenshots/illuminant.jpg) |
| 查看反射率曲线、屏幕色块与多种颜色值。 | 查询光谱采样值，选择光源、观察者和波段。 |
| **按色差等级生成色卡** | **比较换光源后的配色效果** |
| [![复合色差色卡，选中 L+1、C+2、h+1 色块并与标样比较](assets/screenshots/color-grades.jpg)](assets/screenshots/color-grades.jpg) | [![同色异谱合成示例在五种光源下的 Lab、色块、色差与偏色评价](assets/screenshots/metamerism.jpg)](assets/screenshots/metamerism.jpg) |
| 在 C\*/h° 网格中选色、切换 L\* 层，查看坐标、色差与偏色。 | 合成示例在 D65 下 ΔE₀₀ 为 0.0882，换到 U3000 后为 4.3534。 |

屏幕色块为 sRGB 近似预览，超出色域的颜色会裁剪。实际评价应结合计算条件与实测光谱。

## 集成到 .NET 项目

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

可用 `ChromaticityConversion.REFToColor` 一次计算同波段白点和多种颜色坐标，用 `ChromaticityMatch.CompareSpectra` 比较两条反射光谱在不同光源下的色差。计算库还提供反射光谱转 XYZ、颜色空间转换、CIE94 色差、标准光源数据、波长、CCT/Duv 与 CRI 计算。Lab 比较应使用相同参考白点与观察者，详见 [API 与数值约定](docs/api.md)。

| 包 | 用途 | 目标框架 |
| --- | --- | --- |
| `ChromaticityDotNet` | 色彩计算、CIE 数据与通用绘图数据；无 UI 依赖。 | .NET Standard 2.0 / .NET 10 |
| [`ChromaticityDotNet.OxyplotDiagram`](src/ChromaticityDotNet.OxyplotDiagram/README.md) | OxyPlot 的 xy / u′v′ 图表模型。 | .NET Standard 2.0 / .NET 10 |
| [`ChromaticityDotNet.AvaloniaDiagram`](src/ChromaticityDotNet.AvaloniaDiagram/README.md) | Avalonia 色度图、LCh 图与交互光谱控件。 | .NET 8 / .NET 10 |

## 文档与许可

- [浏览器工具指南与示例](apps/README.md)
- [API、精度与计算条件](docs/api.md)
- [构建与开发](docs/development.md)
- [CIE 数据来源](reference/README.md) · [数据许可与署名](CIE-DATA-NOTICE.md)

代码采用 [MIT](LICENSE) 许可，随库分发的 CIE 数据采用 [CC BY-SA 4.0](CIE-DATA-NOTICE.md) 许可。
