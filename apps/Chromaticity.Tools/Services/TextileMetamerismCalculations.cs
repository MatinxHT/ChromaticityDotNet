using System.Globalization;
using ChromaticityDotNet.Controller;
using ChromaticityDotNet.Model;
using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace Chromaticity.Tools.Services;

public sealed record TextileSpectra(Spectrum Standard, Spectrum Sample, StandardObserver Observer, bool Fraction, Spectrum? MeasuredLight = null);

internal sealed record TextileComparisonTable(string[] Headers, string[][] Rows, string Conditions, SpectralComparisonResult Analysis)
    : CalculationTable(Headers, Rows, Conditions);

/// <summary>Compares two relative reflectance spectra under each textile viewing illuminant.</summary>
public static class TextileMetamerismCalculations
{
    public const string MeasuredId = "SPD";
    public const string Explanation = "每行分别计算同一光源下标准品和样品的 Lab，再以该标准品计算色差。所有差值方向为样品减标样。此处统计各光源下的色差，不计算标准同色异谱指数 MI。";
    public const string PreviewNotice = "色块左侧为该行光源下的标准品，右侧为样品；按 D65 / 10° 将 Lab 转为 sRGB，超出色域会裁剪。";

    public static TextileSpectra Parse(string standard, string sample, int start, int end, int step,
        bool fraction, StandardObserver observer, string? measuredLight = null)
    {
        if (observer is not (StandardObserver.Degree2 or StandardObserver.Degree10))
            throw new ArgumentException("请选择有效的观察者。");
        Spectrum Read(string text, string label)
        {
            try { return ToolCalculations.ParseReflectance(text, start, end, step, fraction); }
            catch (ArgumentException ex) { throw new ArgumentException($"{label}：{ex.Message}"); }
        }
        return new(Read(standard, "标准品光谱"), Read(sample, "样品光谱"), observer, fraction,
            measuredLight is null ? null : ParseIlluminant(measuredLight));
    }

    private static Spectrum ParseIlluminant(string text)
    {
        var rows = ToolCalculations.ParseRows(text);
        if (rows.Length < 2 || rows.Any(row => row.Length != 2))
            throw new ArgumentException("实测 SPD 需要至少两行波长和相对功率。");
        var powers = new double[rows.Length];
        int start = 0, step = 0, last = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            var wavelength = ToolCalculations.Number(rows[i][0], "λ");
            if (wavelength <= 0 || wavelength > int.MaxValue || wavelength != Math.Truncate(wavelength) ||
                (i > 0 && wavelength <= last) || (i > 1 && wavelength - last != step))
                throw new ArgumentException("实测 SPD 的波长须为等间隔递增的正整数（nm）。");
            if (i == 0) start = (int)wavelength;
            if (i == 1) step = (int)wavelength - start;
            last = (int)wavelength;
            powers[i] = ToolCalculations.Number(rows[i][1], "SPD");
            if (powers[i] < 0) throw new ArgumentException("实测 SPD 的相对功率不能为负数。");
        }
        return new Spectrum { StartingWavelength = start, EndingWavelength = last, WavelengthInterval = step, Spectrums = powers };
    }

    public static CalculationTable Analyze(TextileSpectra input, ColorInconstancySettings settings,
        IReadOnlyList<string>? illuminants = null, string reference = "D65", double? tolerance = null)
    {
        var options = ColorInconstancyCalculations.ComparisonOptions(settings);
        var conditionsToCompare = new SpectralComparisonOptions
        {
            Observer = input.Observer, Formula = settings.Formula, Cmc = options.Cmc, Ciede2000 = options.Ciede2000,
            Illuminants = illuminants ?? ColorInconstancyCalculations.Lights.Select(light => light.Id).ToArray(),
            ReferenceIlluminant = reference, Tolerance = tolerance
        };
        if (input.MeasuredLight is { } measured)
        {
            conditionsToCompare.CustomIlluminants = new Dictionary<string, Spectrum> { [MeasuredId] = measured };
            conditionsToCompare.Illuminants = [MeasuredId, ..conditionsToCompare.Illuminants];
        }
        var result = ChromaticityMatch.CompareSpectra(input.Standard, input.Sample, conditionsToCompare);
        var start = input.Standard.StartingWavelength;
        var end = input.Standard.EndingWavelength;
        var step = input.Standard.WavelengthInterval;
        var observer = input.Observer == StandardObserver.Degree2 ? "2° · CIE 1931" : "10° · CIE 1964";
        var units = input.Fraction ? "比例（0.18 = 18%）" : "百分数（18 = 18%）";
        var conditions = $"两条相对反射光谱 · {start}–{end} nm / {step} nm · {observer} · {settings.FormulaName}\n" +
            "各光源使用相同波段的积分白点（Y = 100），标准品和样品保留输入反射率尺度。\n" + Explanation;
        var unavailable = new List<(string Name, string Reason)>();
        string Reason(SpectralComparisonRow row) =>
            start < row.IlluminantStart || end > row.IlluminantEnd
                ? $"光源仅覆盖 {row.IlluminantStart}–{row.IlluminantEnd} nm，无法按原波段计算。"
                : $"无法计算：{row.UnavailableReason}";
        if (result.Reference.UnavailableReason != null && !result.Results.Contains(result.Reference))
            unavailable.Add((result.ReferenceIlluminant, Reason(result.Reference)));

        var rows = result.Results.Select(row =>
        {
            var light = row.Illuminant == MeasuredId
                ? (Name: "实测 SPD", Id: MeasuredId, Reference: $"{row.IlluminantStart}–{row.IlluminantEnd} nm / {input.MeasuredLight!.WavelengthInterval} nm")
                : ColorInconstancyCalculations.Describe(row.Illuminant);
            var values = Enumerable.Repeat("—", 13).ToArray();
            var standardHex = "—";
            var sampleHex = "—";
            var rowConditions = conditions.Replace("\n", "; ") + "; achromatic: L* < 10 OR C* < 5; " +
                "preview: D65 / 10°, clipped sRGB; standard on left, sample on right; " +
                ColorInconstancyCalculations.IlluminantReferenceNotice;
            if (row.Comparison is { } comparison)
            {
                var standardLab = comparison.Reference.ToLab();
                var sampleLab = comparison.Sample.ToLab();
                var differences = comparison.Differences;
                values = [F(standardLab.CIEL), F(standardLab.CIEA), F(standardLab.CIEB),
                    F(sampleLab.CIEL), F(sampleLab.CIEA), F(sampleLab.CIEB), Value(row.DeltaE),
                    ..ColorEvaluationPresentation.Comments(comparison)[..3], F(differences.DeltaL), F(differences.DeltaChroma),
                    Value(differences.HueAngleDifferenceDegrees)];
                standardHex = ColorInconstancyCalculations.ScreenPreview(standardLab) ?? "—";
                sampleHex = ColorInconstancyCalculations.ScreenPreview(sampleLab) ?? "—";
            }
            else
            {
                var reason = Reason(row);
                unavailable.Add((light.Name, reason));
                rowConditions += $"。光源 {light.Name}：{reason}";
            }
            string[] cells = [light.Name, light.Reference, ..values,
                light.Id, observer, start.ToString(CultureInfo.InvariantCulture), end.ToString(CultureInfo.InvariantCulture),
                step.ToString(CultureInfo.InvariantCulture), units, settings.FormulaName, standardHex, sampleHex,
                result.ReferenceIlluminant, Value(result.ReferenceDeltaE), tolerance?.ToString(CultureInfo.InvariantCulture) ?? "—",
                row.Passed switch { true => "合格", false => "超差", _ => "—" },
                result.AvailableCount.ToString(CultureInfo.InvariantCulture), result.BestIlluminant ?? "—", Value(result.MinimumDeltaE),
                result.WorstIlluminant ?? "—", Value(result.MaximumDeltaE), Value(result.AverageDeltaE), Value(result.PassRate * 100),
                rowConditions];
            return cells;
        }).ToArray();
        conditions += ColorInconstancyCalculations.UnavailableLights(unavailable);
        return new TextileComparisonTable(["照明体", "照明体参考", "标样 L*", "标样 a*", "标样 b*", "样品 L*", "样品 a*", "样品 b*",
            settings.FormulaName, ..ColorEvaluationPresentation.Headers[..3], "ΔL*", "ΔC*", "Δh°", "光源数据 ID", "观察者",
            "起始波长 / nm", "结束波长 / nm", "间隔 / nm", "输入单位", "色差公式", "标样 sRGB", "样品 sRGB",
            "参考光源", "参考 ΔE", "ΔE 容差", "容差判定", "可计算光源", "最小色差光源", "最小 ΔE", "最大色差光源",
            "最大 ΔE", "平均 ΔE", "合格率 / %", "计算条件"], rows, conditions, result);
    }

    private static string Value(double? value) => value.HasValue ? F(value.Value) : "—";
    private static string F(double value) => ToolCalculations.F(value);
}
