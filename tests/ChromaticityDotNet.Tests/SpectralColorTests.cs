using ChromaticityDotNet.Model;
using Xunit;
using static ChromaticityDotNet.Controller.ChromaticityConversion;
using static ChromaticityDotNet.Controller.ChromaticityMatch;
using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace ChromaticityDotNet.Tests;

public class SpectralColorTests
{
    private static Spectrum Ramp(int start = 400, int end = 700, int step = 10) => new()
    {
        StartingWavelength = start, EndingWavelength = end, WavelengthInterval = step,
        Spectrums = Enumerable.Range(0, (end - start) / step + 1).Select(i => i * step * 100d / (end - start)).ToArray()
    };

    [Fact]
    public void D65RampUsesTheMeasuredRangeWithoutIntermediateRounding()
    {
        // Independent Python math.fsum integration of the archived CIE D65 / 1931 CSVs
        // over 400..700 nm with reflectance fraction (wavelength - 400) / 300.
        var c = REFToColor(Ramp(), "d65", StandardObserver.Degree2);
        Assert.Equal("D65", c.Illuminant);
        Assert.Equal((400, 700, 10), (c.StartingWavelength, c.EndingWavelength, c.WavelengthInterval));
        Assert.Equal(94.911354729867, c.WhitePoint.CIEX, 10);
        Assert.Equal(100, c.WhitePoint.CIEY);
        Assert.Equal(108.60604734430927, c.WhitePoint.CIEZ, 10);
        Assert.Equal(52.744417657857895, c.XYZ.CIEX, 10);
        Assert.Equal(52.24088392466131, c.XYZ.CIEY, 10);
        Assert.Equal(20.190952829557343, c.XYZ.CIEZ, 10);
        Assert.Equal(77.42465328483989, c.Lab.CIEL, 10);
        Assert.Equal(8.384152550653944, c.Lab.CIEA, 10);
        Assert.Equal(46.9300508523798, c.Lab.CIEB, 10);
        Assert.Equal(47.67309185483559, c.Lch.CIEC, 10);
        Assert.Equal(79.87084862115127, c.Lch.CIEH, 10);
        Assert.Equal(c.Lab.CIEL, c.Luv.CIEL);
        Assert.Equal(37.809914207831085, c.Luv.CIEu, 10);
        Assert.Equal(55.987352843019444, c.Luv.CIEv, 10);
        Assert.Equal(0.4213612070882455, c.xyY!.CIEx, 12);
        Assert.Equal(0.4173386092276404, c.xyY.CIEy, 12);
        Assert.Equal(c.XYZ.CIEY, c.xyY.CIEY);
        Assert.Equal(0.23522186211172114, c.UpVp!.CIEu, 12);
        Assert.Equal(0.5241966205480215, c.UpVp.CIEv, 12);
    }

    [Theory]
    [InlineData(StandardObserver.Degree2)]
    [InlineData(StandardObserver.Degree10)]
    public void CatalogUsesSameWhiteAndXyzAsIndividualIntegrations(StandardObserver observer)
    {
        var grid = Ramp(391, 771, 5);
        foreach (var light in CieSpectralData.Illuminants)
        {
            var c = REFToColor(grid, light.Id, observer);
            var xyz = REFToXYZ(grid, light.Id, observer);
            var white = GetStandardWhitePoint(light.Id, observer, 391, 771);
            Assert.Equal(white.CIEX, c.WhitePoint.CIEX);
            Assert.Equal(white.CIEZ, c.WhitePoint.CIEZ);
            Assert.Equal(xyz.CIEX, Math.Round(c.XYZ.CIEX, 4, MidpointRounding.AwayFromZero));
            Assert.Equal(xyz.CIEY, Math.Round(c.XYZ.CIEY, 4, MidpointRounding.AwayFromZero));
            Assert.Equal(xyz.CIEZ, Math.Round(c.XYZ.CIEZ, 4, MidpointRounding.AwayFromZero));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(18)]
    [InlineData(100)]
    [InlineData(115)]
    public void FlatReflectorsStayNeutralAndOnlyBlackHasNoChromaticity(double value)
    {
        var grid = Ramp();
        Array.Fill(grid.Spectrums!, value);
        var c = REFToColor(grid, Standardilluminant.CWF, StandardObserver.Degree10);
        Assert.Equal("FL2", c.Illuminant);
        Assert.Equal(value, c.XYZ.CIEY, 10);
        Assert.Equal(0, c.Lch.CIEC); Assert.Equal(0, c.Lch.CIEH);
        Assert.Equal(0, c.Luv.CIEu); Assert.Equal(0, c.Luv.CIEv);
        Assert.Equal(value == 0, c.xyY == null); Assert.Equal(value == 0, c.UpVp == null);
    }

    [Fact]
    public void CustomIlluminantAndReturnedValuesAreIndependentSnapshots()
    {
        var grid = Ramp();
        var light = CieSpectralData.GetIlluminantSpectrum("D65");
        var c = REFToColor(grid, light, StandardObserver.Degree2);
        Assert.Null(c.Illuminant);
        Array.Fill(grid.Spectrums!, 0); Array.Fill(light.Spectrums!, 0);
        c.Lab.CIEL = c.XYZ.CIEX = c.WhitePoint.CIEY = c.Luv.CIEu = c.UpVp!.CIEu = c.xyY!.CIEx = -1;
        Assert.True(c.Lab.CIEL > 0 && c.XYZ.CIEX > 0 && c.WhitePoint.CIEY == 100);
        Assert.True(c.Luv.CIEu > 0 && c.UpVp!.CIEu > 0 && c.xyY!.CIEx > 0);
    }

    [Theory]
    [InlineData(double.MaxValue)]
    [InlineData(double.Epsilon)]
    public void ExtremeRelativeLampScalesDoNotChangeColor(double scale)
    {
        var lamp = Ramp();
        Array.Fill(lamp.Spectrums!, 1);
        var normal = REFToColor(Ramp(), lamp, StandardObserver.Degree2);
        Array.Fill(lamp.Spectrums!, scale);
        var scaled = REFToColor(Ramp(), lamp, StandardObserver.Degree2);
        Assert.Equal(normal.Lab.CIEA, scaled.Lab.CIEA);
        Assert.Equal(normal.Lab.CIEB, scaled.Lab.CIEB);
        Assert.Equal(normal.XYZ.CIEY, scaled.XYZ.CIEY);
    }

    [Fact]
    public void InvalidConditionsAndUnusableWhiteAreRejected()
    {
        var grid = Ramp();
        Assert.Throws<ArgumentNullException>(() => REFToColor(null!, "A", StandardObserver.Degree2));
        Assert.Throws<ArgumentOutOfRangeException>(() => REFToColor(grid, "?", StandardObserver.Degree2));
        Assert.Throws<ArgumentOutOfRangeException>(() => REFToColor(grid, "A", (StandardObserver)42));
        Assert.Throws<ArgumentException>(() => REFToColor(Ramp(360, 830), "FL2", StandardObserver.Degree2));
        Assert.ThrowsAny<ArgumentException>(() => REFToColor(Ramp(600, 700), "A", StandardObserver.Degree10));
        grid.Spectrums![1] = double.NaN;
        Assert.Throws<ArgumentException>(() => REFToColor(grid, "A", StandardObserver.Degree10));
    }

    [Theory]
    [InlineData(ComparisonFormula.Cie76)]
    [InlineData(ComparisonFormula.Cmc)]
    [InlineData(ComparisonFormula.Ciede2000)]
    public void EveryComparisonUsesItsOwnWhiteAndSelectedFormula(ComparisonFormula formula)
    {
        var standard = Ramp();
        var sample = Ramp();
        Array.Reverse(sample.Spectrums!);
        var ids = new[] { "fl2", "D65", "A" };
        var options = new SpectralComparisonOptions
        {
            Illuminants = ids, Observer = StandardObserver.Degree2, Formula = formula,
            Cmc = new(2, 0.8), Ciede2000 = new(2, 0.7, 1.5)
        };
        var result = CompareSpectra(standard, sample, options);
        Assert.Equal(new[] { "FL2", "D65", "A" }, result.Results.Select(r => r.Illuminant));
        Assert.Same(result.Results[1], result.Reference);
        Assert.Null(result.PassRate); Assert.Null(result.PassCount);
        foreach (var row in result.Results)
        {
            var a = REFToColor(standard, row.Illuminant, options.Observer);
            var b = REFToColor(sample, row.Illuminant, options.Observer);
            var expected = CompareColors(a.Lab, b.Lab, new()
            {
                Cmc = options.Cmc, Ciede2000 = options.Ciede2000, Evaluation = new() { Formula = formula }
            });
            Assert.Equal(a.WhitePoint.CIEX, row.Sample!.WhitePoint.CIEX);
            Assert.Equal(a.Lab.CIEA, row.Standard!.Lab.CIEA);
            Assert.Equal(expected.Evaluation.Overall.DeltaE, row.DeltaE);
            Assert.Equal(expected.Differences.DeltaChroma, row.Comparison!.Differences.DeltaChroma);
            Assert.Null(row.Passed);
        }
        var values = result.Results.Select(r => r.DeltaE!.Value).ToArray();
        Assert.Equal(values.Min(), result.MinimumDeltaE); Assert.Equal(values.Max(), result.MaximumDeltaE);
        Assert.Equal(values.Average(), result.AverageDeltaE);
        options.Tolerance = values.Min();
        var graded = CompareSpectra(standard, sample, options);
        Assert.Equal(1, graded.PassCount); Assert.Equal(1d / 3, graded.PassRate);
        Assert.Equal(result.BestIlluminant, graded.Results.Single(r => r.Passed == true).Illuminant);
        ids[0] = "D50"; options.Formula = ComparisonFormula.Cie76;
        Assert.Equal("FL2", graded.Results[0].Illuminant);
        Assert.Equal(formula, graded.AppliedParameters.EvaluationFormula);
    }

    [Fact]
    public void UnavailableLampsAndSeparateReferenceDoNotBiasStatistics()
    {
        var grid = Ramp(360, 830);
        var options = new SpectralComparisonOptions { Illuminants = new[] { "FL2", "A", "L41" }, Tolerance = 0 };
        var result = CompareSpectra(grid, grid, options);
        Assert.Equal(0, result.ReferenceDeltaE);
        Assert.Equal(3, result.Results.Count); Assert.Equal(2, result.AvailableCount);
        Assert.Null(result.Results[0].Passed); Assert.Contains("380–780", result.Results[0].UnavailableReason);
        Assert.Equal("A", result.WorstIlluminant); Assert.Equal("A", result.BestIlluminant);
        Assert.Equal(1, result.PassRate); Assert.Equal(2, result.PassCount);
        options.Illuminants = new[] { "FL11" };
        result = CompareSpectra(grid, grid, options);
        Assert.Equal(0, result.AvailableCount); Assert.Null(result.PassRate); Assert.Null(result.AverageDeltaE);
        Assert.Null(result.BestIlluminant); Assert.Null(result.WorstIlluminant);
        Assert.Null(result.MaximumDeltaE); Assert.Null(result.MinimumDeltaE);
    }

    [Fact]
    public void MeasuredLampsCanBeMixedWithCatalogLights()
    {
        var light = CieSpectralData.GetIlluminantSpectrum("A");
        var dark = Ramp(); Array.Fill(dark.Spectrums!, 0);
        var result = CompareSpectra(Ramp(), dark, new()
        {
            CustomIlluminants = new Dictionary<string, Spectrum> { ["Booth"] = light, ["Off"] = dark },
            Illuminants = new[] { "A", "off", "booth" }, ReferenceIlluminant = "Booth"
        });
        Assert.Equal(2, result.AvailableCount); Assert.Equal("Booth", result.ReferenceIlluminant);
        Assert.Equal(result.Results[0].DeltaE, result.ReferenceDeltaE);
        Assert.NotNull(result.Results[1].UnavailableReason);
        Assert.Equal("Booth", result.Reference.Sample!.Illuminant);
    }

    [Fact]
    public void InvalidInputFailsBeforeAnyPartialResults()
    {
        var grid = Ramp();
        void Reject(SpectralComparisonOptions options) =>
            Assert.ThrowsAny<ArgumentException>(() => CompareSpectra(grid, grid, options));
        Reject(new() { Formula = (ComparisonFormula)99 }); Reject(new() { Observer = (StandardObserver)99 });
        Reject(new() { Tolerance = -1 }); Reject(new() { Tolerance = double.NaN });
        Reject(new() { Illuminants = Array.Empty<string>() }); Reject(new() { Illuminants = new[] { "a", "A" } });
        Reject(new() { ReferenceIlluminant = "?" }); Reject(new() { Illuminants = new[] { "A", "?" } });
        Reject(new() { CustomIlluminants = new Dictionary<string, Spectrum> { ["d65"] = grid } });
        Assert.Throws<ArgumentException>(() => CompareSpectra(grid, Ramp(step: 5)));
        Assert.Throws<ArgumentNullException>(() => CompareSpectra(null!, grid));
        Assert.Throws<ArgumentNullException>(() => CompareSpectra(grid, null!));
        grid.Spectrums![0] = -1;
        Reject(new());
    }
}
