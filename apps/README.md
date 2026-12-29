# 浏览器色彩工具箱

**[打开在线工具箱 →](https://chromaticitydotnet.martinphysics.club/?utm_source=GithubREADME)** · [项目首页](../README.md) · [本地运行](../docs/development.md#本地运行浏览器应用)

七个工具共用 ChromaticityDotNet 计算库，所有用户输入都在浏览器本地处理。支持简体中文与 English，切换语言保留当前输入和计算结果。

首次打开工具时会启动 WebAssembly 和 Avalonia。使用顶部导航或浏览器的后退、前进按钮在工具之间切换，可复用同一实例并保留各工具的输入和结果。需要并排比较时，可用 Ctrl 或 ⌘ + 单击在新标签页打开。刷新页面会重新初始化，清除当前标签页内的计算状态。

![波长工具中的 xy 与 u′v′ 色度图](../assets/screenshots/wavelength.jpg)

## 选择工具

| 工具 | 输入 | 结果与用途 |
| --- | --- | --- |
| [01 光谱颜色与不恒常性](https://chromaticitydotnet.martinphysics.club/tools/spectrum.html) | 一条反射率光谱、照明体、观察者 | 颜色预览与 XYZ、Lab 等颜色值；比较最多 50 种光源下的颜色变化。 |
| [02 色差计算](https://chromaticitydotnet.martinphysics.club/tools/difference.html) | 标样与样品 Lab，支持批量 | CIE76 / CMC / CIEDE2000，以及明度、彩度、色相评价；单标样对多样品或逐行配对。 |
| [03 颜色转换](https://chromaticitydotnet.martinphysics.club/tools/conversion.html) | XYZ / Lab / Luv / xyY / sRGB / HEX | 转换颜色值，查看 LCh、HSL、HSV 与颜色预览。 |
| [04 标准光源查询](https://chromaticitydotnet.martinphysics.club/tools/illuminant.html) | 光源、观察者、波段、采样间隔 | 50 条 CIE 光谱、逐点读数、白点、色度图、CCT / Duv 与 CRI。 |
| [05 色差评级色卡](https://chromaticitydotnet.martinphysics.club/tools/grades.html) | 标样 Lab、色差公式、一级阈值 | L\*/C\*/h° 色带、复合色卡、目标色推算与样本等级分析。 |
| [06 波长计算](https://chromaticitydotnet.martinphysics.club/tools/wavelength.html) | xy 或 u′v′、标准光源或自定义白点 | 主波长、补色波长、CCT，以及两张同步色度图。 |
| [07 纺织品同色异谱](https://chromaticitydotnet.martinphysics.club/tools/metamerism.html) | 标准品与样品的两条相对反射光谱 | 多光源 Lab、色块、色差与偏色评价，可加入实测 SPD 并统计合格率。 |

## 从内置示例开始

- **看光谱对应的颜色**：打开 01，点击「计算颜色值」，查看默认反射光谱的颜色与不恒常性分析。
- **看色差怎样变成色卡**：打开 05，点击「生成色卡」，在复合网格中选色，并用 L −1 / +1 切换明度层。
- **看换光源后的配色差异**：打开 07，点击「评价同色异谱」。默认合成示例在 D65 / 10° 下近似同色，其他光源下色差增大。

![同色异谱示例在五种光源下的实际结果](../assets/screenshots/metamerism.jpg)

07 还提供「相同光谱」「明显色差」示例。[下载用的 CSV 与操作说明](Chromaticity.Tools.Browser/wwwroot/examples/metamerism/README.md)包含百分数和比例两种版本。示例为合成光谱，用于演示计算。

01 和 07 的分析区可切换「常用 5 种」「全部 50 种」「自选光源」。01 比较同一材料在不同光源下的 Lab 与原始参考 Lab。07 在每种光源下重新计算标样和样品，按所选公式汇总最大、最小和平均色差。未选入的参考光源单独显示。容差留空时不判定，填写后按 ΔE ≤ 容差统计合格率。无法覆盖原波段的光源会标明原因，统计时排除。

07 勾选「加入实测灯箱 SPD」后，可粘贴或导入两列 CSV，第一列是等间隔递增的整数波长（nm），第二列是非负相对功率。灯箱 SPD 可采用与反射率不同的采样间隔，须覆盖整个反射率波段。它会加入统计，也可选为参考光源。反射率的百分数或比例开关不改变灯箱功率。

## 使用自己的数据

光谱可粘贴一列反射率，或两列「波长、反射率」；每行一个采样点。选择百分数（18 表示 18%）或比例（0.18 表示 18%），并填写与数据一致的起止波长和间隔。07 的两条光谱须使用相同单位、波段与间隔。

01、02、03、07 支持 CSV 导入和数据模板；01、02、03、04、06、07 支持复制结果与 CSV 导出。05 的色卡与分析在页面内交互查看。导出保留计算条件；切换语言后使用当前语言的表头。

比较颜色时保持白点与观察者一致。屏幕色块采用 sRGB 近似并裁剪超色域颜色；光源名称是参考，材料评价应结合实测光谱。公式与采样范围的详细约定见 [API 文档](../docs/api.md)。

开发与部署见[构建指南](../docs/development.md)，实现细节与既有验证记录见[应用开发说明](../docs/app-development.md)。代码与数据的许可分别见 [MIT](../LICENSE) 和 [CIE 数据说明](../CIE-DATA-NOTICE.md)。
