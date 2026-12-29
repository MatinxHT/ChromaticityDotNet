using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Chromaticity.Tools.Services;
using Xunit;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace Chromaticity.Tools.Tests;

public class SpectralAnalysisTests
{
    private static TextileSpectra Example(string? lamp = null) => TextileMetamerismCalculations.Parse(
        TextileMetamerismExamples.Standard, TextileMetamerismExamples.MetamericSample, 380, 780, 10,
        false, StandardObserver.Degree10, lamp);

    [Fact]
    public void CatalogExportIncludesSummaryAndSelectableReference()
    {
        var ids = ToolCalculations.Illuminants.Select(light => light.Id).ToArray();
        var table = TextileMetamerismCalculations.Analyze(Example(), new(), ids, "FL12", 1);
        int Index(string name) => Array.IndexOf(table.Headers, name);
        Assert.Equal(50, table.Rows.Length);
        var worst = table.Rows.MaxBy(row => double.Parse(row[8], CultureInfo.InvariantCulture))!;
        Assert.Equal("HP2", worst[15]);
        Assert.Equal("4.9629", worst[8]);
        Assert.Equal("1.9782", worst[Index("平均 ΔE")]);
        Assert.Equal("26.0000", worst[Index("合格率 / %")]);
        Assert.Equal("超差", worst[Index("容差判定")]);
        Assert.Equal("合格", table.Rows[0][Index("容差判定")]);
        int passes = table.Rows.Count(row => row[Index("容差判定")] == "合格");
        Assert.All(table.Rows, row =>
        {
            Assert.Equal(table.Headers.Length, row.Length);
            Assert.Equal("50", row[Index("可计算光源")]);
            Assert.Equal("FL12", row[Index("参考光源")]);
            Assert.Equal("4.3534", row[Index("参考 ΔE")]);
            Assert.Equal(worst[8], row[Index("最大 ΔE")]);
            Assert.Equal("HP2", row[Index("最大色差光源")]);
            Assert.Equal(ToolCalculations.F(2 * passes), row[Index("合格率 / %")]);
        });
        var english = UiLanguage.TranslateTable(table, UiLanguage.English);
        Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", english.ToCsv());
        Assert.Contains("Pass rate / %", english.Headers);
        Assert.Equal(51, english.ToTsv().Split('\n').Length);
    }

    [Fact]
    public void SingleSpectrumUsesOriginalReferenceAndGroupsUnavailableLamps()
    {
        var reference = ToolCalculations.Reflectance(ColorInconstancyTests.Ramp(360, 830, 10), 360, 830, 10,
            false, "A", StandardObserver.Degree10);
        var ids = ToolCalculations.Illuminants.Select(info => info.Id).ToArray();
        var table = ColorInconstancyCalculations.Analyze(reference, new(), ids);
        Assert.Equal(50, table.Rows.Length);
        Assert.Equal("0.0000", table.Rows.Single(row => row[9] == "A")[5]);
        Assert.Contains("380–780 nm", table.Rows.Single(row => row[9] == "FL2")[^1]);
        Assert.True(table.Conditions.Split('\n').Length < 12);
        Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", UiLanguage.TranslateTable(table, UiLanguage.English).Conditions);
    }

    [Fact]
    public void MeasuredSpdHasItsOwnGridAndCanServeAsReferenceOrFailIndependently()
    {
        var csv = CsvDataFiles.Normalize("wavelength,relative power\n350,1\n600,2\n850,3", CsvInputKind.Illuminant);
        var table = TextileMetamerismCalculations.Analyze(Example(csv), new(), ["D65"], "SPD", 0);
        Assert.Equal(2, table.Rows.Length);
        Assert.Equal("SPD", table.Rows[0][15]);
        Assert.Equal("350–850 nm / 250 nm", table.Rows[0][1]);
        Assert.Equal(table.Rows[0][8], table.Rows[1][Array.IndexOf(table.Headers, "参考 ΔE")]);
        Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", UiLanguage.TranslateTable(table, UiLanguage.English).ToCsv());
        var partial = TextileMetamerismCalculations.Analyze(Example("400,1\n700,2"), new(), ["D65"], "SPD", 1);
        Assert.Equal("—", partial.Rows[0][8]);
        Assert.Contains("400–700 nm", partial.Conditions);
        Assert.Equal("100.0000", partial.Rows[1][Array.IndexOf(partial.Headers, "合格率 / %")]);
    }

    [Theory]
    [InlineData("400,1")]
    [InlineData("400,1\n500,-1")]
    [InlineData("400,1\n500,2\n610,3")]
    [InlineData("500,1\n400,1")]
    [InlineData("380,1\n390,NaN")]
    [InlineData("380.5,1\n390,1")]
    public void InvalidMeasuredLampReportsAnInputError(string lamp)
    {
        var error = Assert.Throws<ArgumentException>(() => Example(lamp));
        Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", UiLanguage.Translate(error.Message, UiLanguage.English));
    }

    [AvaloniaTheory]
    [InlineData(1200)]
    [InlineData(390)]
    public void LightGroupsGradingAndMeasuredReferenceUpdateTheVisibleAnalysis(int width)
    {
        var page = new MainView(tool: "metamerism");
        var window = new Window { Width = width, Height = 1150, Content = page };
        window.Show();
        try
        {
            T Find<T>(string name) where T : Control => page.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            void Calculate() => Find<Button>("MetamerismCalculate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Grid Table()
            {
                using var frame = window.CaptureRenderedFrame();
                return Find<Grid>("MetamerismTable");
            }
            Calculate();
            var group = Find<ComboBox>("MetamerismLightGroup");
            var tolerance = Find<TextBox>("MetamerismTolerance");
            tolerance.Text = "1";
            group.SelectedIndex = 1;
            var table = Table();
            Assert.Equal(51, table.RowDefinitions.Count);
            Assert.Equal(14, table.ColumnDefinitions.Count);
            Assert.Contains(Find<Border>("MetamerismSummary").GetVisualDescendants().OfType<TextBlock>(),
                t => t.Text?.Contains("HP2") == true);
            Assert.True(Find<Border>("TextileMetamerismResult").Bounds.Width <= width);
            var directory = Environment.GetEnvironmentVariable("CHROMATICITY_METAMERISM_ARTIFACTS");
            if (directory != null)
            {
                Directory.CreateDirectory(directory);
                var scroll = (ScrollViewer)page.Content!;
                scroll.Offset = new Vector(0, Find<Border>("TextileMetamerismResult").TranslatePoint(default, scroll)!.Value.Y - 12);
                using var shot = window.CaptureRenderedFrame();
                shot!.Save(Path.Combine(directory, $"catalog-{width}.png"), PngBitmapEncoderOptions.Default);
            }
            group.SelectedIndex = 2;
            Assert.Equal(6, Table().RowDefinitions.Count);
            Find<CheckBox>("MetamerismLamp0").IsChecked = false;
            Assert.Equal(5, Table().RowDefinitions.Count);
            tolerance.Text = "-1";
            Assert.DoesNotContain(page.GetVisualDescendants(), c => c.Name == "MetamerismTable");
            tolerance.Text = "0";
            Assert.Equal(5, Table().RowDefinitions.Count);
            Find<CheckBox>("MetamerismUseMeasured").IsChecked = true;
            Find<TextBox>("MetamerismMeasured").Text = "380,1\n780,1";
            Find<ComboBox>("MetamerismReference").SelectedIndex = 50;
            Calculate();
            Assert.Equal(6, Table().RowDefinitions.Count);
            UiLanguage.Set(UiLanguage.English);
            Assert.All(page.GetVisualDescendants().OfType<TextBlock>(), t =>
                Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", t.Text ?? ""));
            Find<CheckBox>("MetamerismUseMeasured").IsChecked = false;
            Assert.Equal(0, Find<ComboBox>("MetamerismReference").SelectedIndex);
            Assert.DoesNotContain(page.GetVisualDescendants(), c => c.Name == "MetamerismTable");
        }
        finally { UiLanguage.Set(UiLanguage.Chinese); window.Close(); }
    }
}
