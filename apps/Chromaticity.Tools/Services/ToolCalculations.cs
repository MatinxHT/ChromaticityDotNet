using System.Globalization;
using ChromaticityDotNet.Controller;
using ChromaticityDotNet.Diagrams;
using ChromaticityDotNet.Model;
using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace Chromaticity.Tools.Services;

public record CalculationTable(string[] Headers, string[][] Rows, string Conditions)
{
    public string ToTsv()
    {
        var headers = Headers.Select(header => header.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ')).ToArray();
        return string.Join('\n', new[] { headers }.Concat(Rows).Select(row => string.Join('\t', row)));
    }

    public string ToCsv()
    {
        static string Escape(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        return string.Join("\r\n", new[] { Headers }.Concat(Rows)
            .Select(row => string.Join(",", row.Select(Escape)))) + "\r\n";
    }
}

public sealed record SpectrumResult(CalculationTable Table, double[] Values, int Start, int Step, string? Hex,
    CIELAB Lab, string Illuminant, StandardObserver Observer)
{
    public int End => Start + (Values.Length - 1) * Step;
}
public sealed record IlluminantQueryResult(CalculationTable Table, double[] Values, int Start, int Step,
    CalculationTable WhitePointTable, PlanckianDiagramData? Diagram);
public enum InputSpace { XYZ, Lab, Luv, xyY, sRGB, HEX }

/// <summary>Input validation and presentation only; all color calculations call the existing library.</summary>
public static class ToolCalculations
{
    public const int MaxRows = 10000;
    public const StandardObserver DefaultObserver = StandardObserver.Degree10;
    public const int MaxTextLength = 2_000_000;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    public static readonly CieIlluminantInfo[] Illuminants = CieSpectralData.Illuminants
        .OrderBy(item => item.Id == "D65" ? 0 : 1).ThenBy(item => item.DisplayName, StringComparer.Ordinal).ToArray();
    public static readonly int[] IlluminantIntervals = [1, 5, 10, 20];

    public static string IlluminantId(Standardilluminant illuminant) =>
        CieSpectralData.GetIlluminantId(illuminant);

    public static IlluminantQueryResult QueryIlluminant(Standardilluminant illuminant, int interval,
        StandardObserver observer = DefaultObserver) =>
        QueryIlluminant(IlluminantId(illuminant), interval, observer: observer);

    public static IlluminantQueryResult QueryIlluminant(string illuminantId, int interval, int? start = null, int? end = null,
        StandardObserver observer = DefaultObserver)
    {
        if (!IlluminantIntervals.Contains(interval)) throw new ArgumentException("波长间隔请选择 1、5、10 或 20 nm。");
        if (observer is not (StandardObserver.Degree2 or StandardObserver.Degree10))
            throw new ArgumentException("请选择有效的观察者。", nameof(observer));
        var info = CieSpectralData.Illuminants.FirstOrDefault(item => string.Equals(item.Id, illuminantId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("请选择有效的标准光源。", nameof(illuminantId));
        var spectrum = CieSpectralData.GetIlluminantSpectrum(info.Id);
        var rangeStart = start ?? spectrum.StartingWavelength;
        var rangeEnd = end ?? spectrum.EndingWavelength;
        if (rangeStart < spectrum.StartingWavelength || rangeEnd > spectrum.EndingWavelength || rangeStart >= rangeEnd)
            throw new ArgumentException($"波段必须位于 {spectrum.StartingWavelength}–{spectrum.EndingWavelength} nm 内，且起始波长小于结束波长。");
        var count = (rangeEnd - rangeStart) / interval + 1;
        if (count < 2) throw new ArgumentException("所选波段和间隔至少需要包含两个采样点。");
        var nativeStep = spectrum.WavelengthInterval;
        double Sample(int wavelength)
        {
            var offset = wavelength - spectrum.StartingWavelength;
            var index = offset / nativeStep;
            var remainder = offset % nativeStep;
            var value = spectrum.Spectrums![index];
            return remainder == 0 ? value : value + (spectrum.Spectrums[index + 1] - value) * remainder / nativeStep;
        }
        var values = Enumerable.Range(0, count).Select(i => Sample(rangeStart + i * interval)).ToArray();
        var sampledEnd = rangeStart + (count - 1) * interval;
        var conditions = $"{info.DisplayName} · {rangeStart}–{sampledEnd} nm · 间隔 {interval} nm · {count} 个采样点。" +
            $"源数据覆盖 {spectrum.StartingWavelength}–{spectrum.EndingWavelength} nm / {nativeStep} nm（{info.SourceFile}）。";
        if (Enumerable.Range(0, count).Any(i => (rangeStart + i * interval - spectrum.StartingWavelength) % nativeStep != 0))
            conditions += "非原始采样点使用线性插值，不代表新增实测精度。";
        if (info.IsApproximated) conditions += "CIE 数据质量标注：approximated。";
        if (sampledEnd != rangeEnd) conditions += $"指定结束波长为 {rangeEnd} nm，不额外补齐末点。";
        var rows = values.Select((value, i) => new[]
        {
            (rangeStart + i * interval).ToString(Invariant), value.ToString("G", Invariant)
        }).ToArray();
        var whitePoint = QueryWhitePoint(info, spectrum, observer, rangeStart, sampledEnd);
        return new(new(["波长 / nm", $"{info.DisplayName} 相对光谱功率"], rows, conditions), values, rangeStart, interval, whitePoint.Table, whitePoint.Diagram);
    }

    private static (CalculationTable Table, PlanckianDiagramData? Diagram) QueryWhitePoint(CieIlluminantInfo info, Spectrum spectrum, StandardObserver observer,
        int start, int end)
    {
        int first = Math.Max(360, start), last = Math.Min(830, end);
        var observerName = observer == StandardObserver.Degree2 ? "2° · CIE 1931" : "10° · CIE 1964";
        CIEXYZ? white = null;
        string description = "原始光谱按 1 nm 积分；查询间隔仅用于表格和曲线采样。";
        if (first > last)
            description = "查询波段与观察者的 360–830 nm 范围不重叠，白点未定义。";
        else
        {
            try { white = ChromaticityMatch.GetStandardWhitePoint(spectrum, observer, first, last); }
            catch (ArgumentException ex) when (ex.ParamName == "illuminant")
            { description = "所选波段无法形成有效白点（参考亮度须为有限正数）。"; }
        }
        double sum = white is null ? 0 : white.CIEX + white.CIEY + white.CIEZ;
        var conditions = $"{info.DisplayName} / {observerName}";
        if (first <= last) conditions += $" · 光谱积分白点 {first}–{last} nm，Y = 100";
        conditions += "\n" + description;
        var xy = white is null ? null : new CIExyY { CIEx = white.CIEX / sum, CIEy = white.CIEY / sum, CIEY = 100 };
        var diagram = xy is null || xy.CIEy <= 0 ? null
            : PlanckianDiagramData.Create(new(xy.CIEx, xy.CIEy, xy.CIEY), observer);
        string[] cri;
        try { cri = LightQualityPresentation.Cri(spectrum, start <= 380 && end >= 780); }
        catch (ArgumentException) { cri = LightQualityPresentation.UnavailableCri("所选光谱无法形成有效光源，CRI 无法计算。"); }
        var table = new CalculationTable(["标准光源", "观察者", "积分起始波长 / nm", "积分结束波长 / nm", "白点 X", "白点 Y", "白点 Z", "白点 x", "白点 y", "说明", ..LightQualityPresentation.CctHeaders, ..LightQualityPresentation.CriHeaders],
            [[info.DisplayName, observerName, first <= last ? first.ToString(Invariant) : "—", first <= last ? last.ToString(Invariant) : "—",
                white is null ? "—" : F(white.CIEX), white is null ? "—" : F(white.CIEY), white is null ? "—" : F(white.CIEZ),
                white is null ? "—" : F(white.CIEX / sum), white is null ? "—" : F(white.CIEY / sum), description,
                ..LightQualityPresentation.Cct(xy, observer, diagram?.Cct), ..cri]], conditions);
        return (table, diagram);
    }

    public static string F(double value) => double.IsFinite(value)
        ? value.ToString("F4", Invariant) : throw new ArgumentException("结果超出有效数值范围，请检查输入。");

    public static double Number(string text, string name)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, Invariant, out var value) || !double.IsFinite(value))
            throw new ArgumentException($"{name} 必须是有限数字（小数点使用 .）。");
        return value;
    }

    public static double Positive(string text, string name)
    {
        var value = Number(text, name);
        return value > 0 ? value : throw new ArgumentException($"{name} 必须大于 0。");
    }

    public static string[][] ParseRows(string text)
    {
        if (text.Length > MaxTextLength) throw new ArgumentException("输入过大，请拆分为小于 2 MB 的文本。");
        var lines = text.Trim('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n')
            .Replace('\u2028', '\n').Replace('\u2029', '\n').Replace('，', ',').Split('\n');
        var rows = new List<string[]>();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim(' ');
            if (string.IsNullOrWhiteSpace(line)) continue;
            // Preserve empty CSV/TSV fields so missing coordinates cannot silently shift columns.
            var cells = line.Contains('\t') ? line.Split('\t') : line.Contains(',') ? line.Split(',')
                : line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (cells.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException($"第 {i + 1} 行有空单元格。");
            rows.Add(cells.Select(c => c.Trim()).ToArray());
            if (rows.Count > MaxRows) throw new ArgumentException($"一次最多处理 {MaxRows} 行。");
        }
        if (rows.Count == 0) throw new ArgumentException("请先输入数据，或载入示例。");
        return rows.ToArray();
    }

    private static double[] Triple(string[] cells, int row)
    {
        if (cells.Length != 3) throw new ArgumentException($"第 {row} 行需要恰好 3 列数字。");
        return cells.Select((cell, i) => Number(cell, $"第 {row} 行第 {i + 1} 列")).ToArray();
    }

    private static CIELAB Lab(double[] v)
    {
        if (v[0] < 0) throw new ArgumentException("L* 不能小于 0。");
        return new CIELAB(v[0], v[1], v[2]);
    }

    public static CalculationTable DifferenceAuto(string standards, string samples,
        double kl, double kc, double kh, double cmcL, double cmcC,
        double achromaticLightnessThreshold = 10, double achromaticChromaThreshold = 5) =>
        Difference(standards, samples, ParseRows(standards).Length > 1, kl, kc, kh, cmcL, cmcC,
            achromaticLightnessThreshold, achromaticChromaThreshold);

    public static CalculationTable Difference(string standards, string samples, bool paired,
        double kl, double kc, double kh, double cmcL, double cmcC,
        double achromaticLightnessThreshold = 10, double achromaticChromaThreshold = 5)
    {
        if (new[] { kl, kc, kh, cmcL, cmcC }.Any(v => !double.IsFinite(v) || v <= 0))
            throw new ArgumentException("色差权重必须是有限正数。");
        var options = new ColorComparisonOptions
        {
            Cmc = new(cmcL, cmcC), Ciede2000 = new(kl, kc, kh),
            AchromaticLightnessThreshold = achromaticLightnessThreshold,
            AchromaticChromaThreshold = achromaticChromaThreshold
        };
        var reference = ParseRows(standards).Select((r, i) => Lab(Triple(r, i + 1))).ToArray();
        var test = ParseRows(samples).Select((r, i) => Lab(Triple(r, i + 1))).ToArray();
        if (paired ? reference.Length != test.Length : reference.Length != 1)
            throw new ArgumentException(paired ? "逐行配对时，标准和样品的行数必须相同。" : "一对多模式只允许一行标准色。");
        var conditions = FormattableString.Invariant($"CMC l:c={cmcL}:{cmcC}; ΔE00 kL:kC:kH={kl}:{kc}:{kh}; achromatic: L* < {achromaticLightnessThreshold} OR C* < {achromaticChromaThreshold}; preview: D65 / 10°; differences: sample minus standard; hue: signed shortest Lab hue angle, skipped for achromatic colors");
        var result = test.Select((sample, i) =>
        {
            var standard = reference[paired ? i : 0];
            var comparison = ChromaticityMatch.CompareColors(standard, sample, options);
            var delta = comparison.Differences;
            string Swatch(CIELAB lab) => Hex(ChromaticityConversion.XYZToRGB(
                ChromaticityConversion.LabToXYZ(lab, "D65", DefaultObserver)));
            return new string[] { (i + 1).ToString(Invariant), Swatch(standard), Swatch(sample),
                F(standard.CIEL), F(standard.CIEA), F(standard.CIEB),
                F(sample.CIEL), F(sample.CIEA), F(sample.CIEB),
                F(delta.DeltaL), F(delta.DeltaA), F(delta.DeltaB), F(delta.DeltaChroma),
                delta.HueAngleDifferenceDegrees.HasValue ? F(delta.HueAngleDifferenceDegrees.Value) : "—",
                F(comparison.DeltaE1976), F(comparison.DeltaECmc), F(comparison.DeltaE2000) }
                .Concat(ColorEvaluationPresentation.Comments(comparison)).ToArray();
        }).ToArray();
        return new(["序号", "标样 HEX", "样品 HEX", "标样 L*", "标样 a*", "标样 b*", "样品 L*", "样品 a*", "样品 b*",
            "ΔL*", "Δa*", "Δb*", "ΔC*", "Δh°", "ΔE1976",
            FormattableString.Invariant($"CMC\nl:c = {cmcL}:{cmcC}"),
            FormattableString.Invariant($"ΔE00\nkL:kC:kH = {kl}:{kc}:{kh}"), ..ColorEvaluationPresentation.Headers], result, conditions);
    }

    public static SpectrumResult Reflectance(string text, int start, int end, int step, bool fraction,
        Standardilluminant illuminant, StandardObserver observer) =>
        Reflectance(text, start, end, step, fraction, IlluminantId(illuminant), observer);

    public static SpectrumResult Reflectance(string text, int start, int end, int step, bool fraction,
        string illuminant, StandardObserver observer)
    {
        var spectrum = ParseReflectance(text, start, end, step, fraction);
        var light = CieSpectralData.GetIlluminantSpectrum(illuminant);
        if (start < light.StartingWavelength || end > light.EndingWavelength)
            throw new ArgumentException($"所选光源 {illuminant} 可用波段：{Math.Max(360, light.StartingWavelength)}–{Math.Min(830, light.EndingWavelength)} nm。请调整输入波段。");
        var color = ChromaticityConversion.REFToColor(spectrum, light, observer);
        var xyz = color.XYZ;
        var conditions = $"Reflectance; {start}–{end} nm / {step} nm; {Condition(illuminant, observer)}; Lab/Luv: integrated spectral white {start}–{end} nm (Y=100)";
        var table = new CalculationTable(ColorHeaders, [ColorRow(1, xyz, illuminant, observer, color.WhitePoint, conditions, spectral: color)], conditions);
        return new(table, spectrum.Spectrums!, start, step, Preview(xyz, illuminant, observer),
            color.Lab, illuminant, observer);
    }

    internal static Spectrum ParseReflectance(string text, int start, int end, int step, bool fraction)
    {
        if (step <= 0 || start < 360 || end > 830 || end <= start || (end - start) % step != 0)
            throw new ArgumentException("波长需在 360–830 nm 内，结束大于起始，且范围可被正整数间隔整除。");
        var rows = ParseRows(text);
        if (rows.Length != (end - start) / step + 1) throw new ArgumentException($"当前波长设置需要 {(end - start) / step + 1} 个采样点，实际为 {rows.Length} 个。");
        var columns = rows[0].Length;
        if (columns is not (1 or 2)) throw new ArgumentException("光谱输入应为一列反射率，或两列：波长、反射率。无需表头。");
        var values = rows.Select((row, i) =>
        {
            if (row.Length != columns) throw new ArgumentException($"第 {i + 1} 行的列数不一致。");
            if (columns == 2 && Number(row[0], $"第 {i + 1} 行波长") != start + i * step)
                throw new ArgumentException($"第 {i + 1} 行波长应为 {start + i * step} nm。");
            var value = Number(row[^1], $"第 {i + 1} 行反射率") * (fraction ? 100 : 1);
            if (!double.IsFinite(value) || value < 0) throw new ArgumentException($"第 {i + 1} 行反射率必须有限且非负。");
            return value;
        }).ToArray();
        return new Spectrum { StartingWavelength = start, EndingWavelength = end,
            WavelengthInterval = step, Spectrums = values };
    }

    public static CalculationTable ConvertColors(string text, InputSpace space,
        Standardilluminant illuminant, StandardObserver observer) =>
        ConvertColors(text, space, IlluminantId(illuminant), observer);

    public static CalculationTable ConvertColors(string text, InputSpace space,
        string illuminant, StandardObserver observer)
    {
        var white = ChromaticityMatch.GetStandardWhitePoint(illuminant, observer);
        var info = Illuminants.First(item => string.Equals(item.Id, illuminant, StringComparison.OrdinalIgnoreCase));
        if (space is InputSpace.sRGB or InputSpace.HEX && !CanPreview(illuminant, observer))
            throw new ArgumentException("sRGB / HEX 输入使用 D65。库尚未执行色适应，请选择对应光源。");
        var conditions = $"{space}; {Condition(illuminant, observer)}; Lab/Luv: integrated spectral white {Math.Max(360, info.StartingWavelength)}–{Math.Min(830, info.EndingWavelength)} nm (Y=100)";
        if (!CanPreview(illuminant, observer)) conditions += "; sRGB: screen approximation, no chromatic adaptation";
        var rows = ParseRows(text).Select((row, i) =>
        {
            CIEXYZ xyz;
            if (space == InputSpace.HEX)
            {
                if (row.Length != 1 || row[0].Length != 7 || row[0][0] != '#' ||
                    !int.TryParse(row[0][1..], NumberStyles.HexNumber, Invariant, out var hex))
                    throw new ArgumentException($"第 {i + 1} 行需要 #RRGGBB 格式。");
                xyz = ChromaticityConversion.RGBToXYZ(new CIERGB { redValue = (byte)(hex >> 16), greenValue = (byte)(hex >> 8), blueValue = (byte)hex });
            }
            else
            {
                var v = Triple(row, i + 1);
                xyz = space switch
                {
                    InputSpace.XYZ => v.Any(n => n < 0) ? throw new ArgumentException("XYZ 输入不能为负数。") : new CIEXYZ { CIEX = v[0], CIEY = v[1], CIEZ = v[2] },
                    InputSpace.Lab => ChromaticityConversion.LabToXYZ(Lab(v), white),
                    InputSpace.Luv => ChromaticityConversion.LuvToXYZ(new CIELuv { CIEL = v[0], CIEu = v[1], CIEv = v[2] }, white),
                    InputSpace.xyY => v[0] < 0 || v[1] <= 0 || v[0] + v[1] > 1 || v[2] < 0
                        ? throw new ArgumentException("xyY 需要 x≥0、y>0、x+y≤1、Y≥0。")
                        : ChromaticityConversion.xyToXYZ(new CIExyY { CIEx = v[0], CIEy = v[1], CIEY = v[2] }),
                    InputSpace.sRGB => v.Any(n => n < 0 || n > 255 || n != Math.Truncate(n))
                        ? throw new ArgumentException("sRGB 每个通道必须是 0–255 的整数。")
                        : ChromaticityConversion.RGBToXYZ(new CIERGB { redValue = (byte)v[0], greenValue = (byte)v[1], blueValue = (byte)v[2] }),
                    _ => throw new ArgumentException("不支持的输入空间。")
                };
            }
            return ColorRow(i + 1, xyz, illuminant, observer, white, conditions, alwaysPreview: true,
                cctObserver: space is InputSpace.sRGB or InputSpace.HEX ? StandardObserver.Degree2 : observer);
        }).ToArray();
        return new(ColorHeaders, rows, conditions);
    }

    private static string Condition(string light, StandardObserver observer) =>
        $"{light} / {(observer == StandardObserver.Degree2 ? "2°" : "10°")}";

    public static bool CanPreview(Standardilluminant light, StandardObserver observer) =>
        CanPreview(IlluminantId(light), observer);

    public static bool CanPreview(string light, StandardObserver observer) =>
        string.Equals(light, "D65", StringComparison.OrdinalIgnoreCase) && observer is StandardObserver.Degree2 or StandardObserver.Degree10;

    public static string? Preview(CIEXYZ xyz, Standardilluminant light, StandardObserver observer) =>
        Preview(xyz, IlluminantId(light), observer);

    public static string? Preview(CIEXYZ xyz, string light, StandardObserver observer)
    {
        if (!CanPreview(light, observer)) return null;
        var rgb = ChromaticityConversion.XYZToRGB(xyz);
        return Hex(rgb);
    }

    private static string Hex(CIERGB rgb) => ChromaticityConversion.RGBToHex(rgb);

    private static readonly string[] ColorHeaders = ["行", "X", "Y", "Z", "L*", "a*", "b*", "C*", "h°", "L* (Luv)", "u*", "v*", "x", "y", "R", "G", "B", "HEX", "计算条件",
        "H (HSL) / °", "S (HSL) / %", "L (HSL) / %", "H (HSV) / °", "S (HSV) / %", "V (HSV) / %", ..LightQualityPresentation.CctHeaders];

    private static string[] ColorRow(int index, CIEXYZ xyz, string light, StandardObserver observer, CIEXYZ white, string conditions,
        bool alwaysPreview = false, StandardObserver? cctObserver = null, SpectralColor? spectral = null)
    {
        // Format first to reject overflow before passing results to the byte-based RGB API.
        var coordinates = new[] { F(xyz.CIEX), F(xyz.CIEY), F(xyz.CIEZ) };
        var lab = spectral?.Lab ?? ChromaticityConversion.XYZToLab(xyz, white);
        var luv = spectral?.Luv ?? ChromaticityConversion.XYZToLuv(xyz, white);
        var sum = xyz.CIEX + xyz.CIEY + xyz.CIEZ;
        var xy = sum == 0 ? null : spectral?.xyY ?? ChromaticityConversion.XYZToxyY(xyz);
        var rgb = alwaysPreview || CanPreview(light, observer) ? ChromaticityConversion.XYZToRGB(xyz) : null;
        var hsl = rgb is null ? null : ChromaticityConversion.RGBToHSL(rgb);
        var hsv = rgb is null ? null : ChromaticityConversion.RGBToHSV(rgb);
        return [index.ToString(Invariant), ..coordinates, F(lab.CIEL), F(lab.CIEA), F(lab.CIEB), F(lab.CIEC), F(lab.CIEH),
            F(luv.CIEL), F(luv.CIEu), F(luv.CIEv), xy is null ? "—" : F(xy.CIEx), xy is null ? "—" : F(xy.CIEy),
            rgb?.redValue.ToString(Invariant) ?? "—", rgb?.greenValue.ToString(Invariant) ?? "—", rgb?.blueValue.ToString(Invariant) ?? "—",
            rgb is null ? "—" : Hex(rgb), conditions,
            hsl is null ? "—" : F(hsl.H), hsl is null ? "—" : F(hsl.S * 100), hsl is null ? "—" : F(hsl.L * 100),
            hsv is null ? "—" : F(hsv.H), hsv is null ? "—" : F(hsv.S * 100), hsv is null ? "—" : F(hsv.V * 100),
            ..LightQualityPresentation.Cct(sum == 0 ? null : new CIExyY { CIEx = xyz.CIEX / sum, CIEy = xyz.CIEY / sum, CIEY = xyz.CIEY }, cctObserver ?? observer)];
    }
}
