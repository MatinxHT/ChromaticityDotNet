using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Chromaticity.Tools.Services;
using Xunit;

namespace Chromaticity.Tools.Tests;

public class StartupViewTests
{
    [AvaloniaTheory]
    [InlineData("spectrum", 0)]
    [InlineData("difference", 0)]
    [InlineData("conversion", 0)]
    [InlineData("illuminant", 1)] // The initial query already has spectral data.
    [InlineData("grades", 0)]
    [InlineData("wavelength", 0)]
    [InlineData("metamerism", 0)]
    public void OnlyTabularResultsCreateGridsAtStartup(string tool, int count)
    {
        var page = new MainView(tool: tool);
        Assert.Equal(count, page.GetLogicalDescendants().OfType<DataGrid>().Count());
    }

    [AvaloniaFact]
    public void DifferenceGridIsCreatedOnSuccessAndReusedAfterInputChanges()
    {
        var page = new MainView(tool: "difference");
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>()
            .Single(button => button.Content is TextBlock text && text.Text == label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Click("计算色差");
        Assert.Empty(page.GetLogicalDescendants().OfType<DataGrid>());
        Click("载入示例");
        Click("计算色差");
        var grid = Assert.Single(page.GetLogicalDescendants().OfType<DataGrid>());
        Assert.Equal("DifferenceResultsTable", grid.Name);
        Assert.Equal(3, Assert.IsType<string[][]>(grid.ItemsSource).Length);
        var columns = grid.Columns.Count;

        page.GetLogicalDescendants().OfType<TextBox>().Single(box => box.Name == "SampleInput").Text = "51,19,-31";
        Assert.Null(grid.ItemsSource);
        Click("计算色差");
        Assert.Same(grid, Assert.Single(page.GetLogicalDescendants().OfType<DataGrid>()));
        Assert.Single(Assert.IsType<string[][]>(grid.ItemsSource));
        Assert.Equal(columns, grid.Columns.Count);
    }

    [AvaloniaFact]
    public void ToolNavigationKeepsEachPageAndIgnoresUnknownTools()
    {
        var page = new MainView();
        var first = page.Content;
        var pages = new Dictionary<string, object>();
        foreach (var tool in new[] { "spectrum", "difference", "conversion", "illuminant", "grades", "wavelength", "metamerism" })
        {
            Assert.True(page.ShowTool(tool));
            var content = Assert.IsType<ScrollViewer>(page.Content);
            Assert.DoesNotContain(content, pages.Values);
            pages.Add(tool, content);
        }
        Assert.Same(first, pages["spectrum"]);
        Assert.False(page.ShowTool("unknown"));
        Assert.Same(pages["metamerism"], page.Content);
        foreach (var (tool, content) in pages)
        {
            Assert.True(page.ShowTool(tool));
            Assert.Same(content, page.Content);
            Assert.Same(content, Assert.Single(page.GetLogicalChildren()));
        }
    }

    [AvaloniaFact]
    public void ReturningToAToolRestoresInputsAndResultsInTheCurrentLanguage()
    {
        var page = new MainView(tool: "difference");
        var window = new Window { Content = page };
        window.Show();
        try
        {
            var label = page.GetLogicalDescendants().OfType<TextBlock>().Single(text => text.Text == "色差计算");
            var input = page.GetLogicalDescendants().OfType<TextBox>().Single(box => box.Name == "SampleInput");
            var placeholder = input.PlaceholderText;
            void Click(string label) => page.GetLogicalDescendants().OfType<Button>()
                .Single(button => button.Content is TextBlock text && text.Text == label)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Click("载入示例");
            input.Text = "51,19,-31";
            Click("计算色差");
            var rows = Assert.Single(page.GetLogicalDescendants().OfType<DataGrid>()).ItemsSource;
            Assert.NotNull(rows);
            Assert.True(page.ShowTool("conversion"));
            Assert.DoesNotContain(input, page.GetLogicalDescendants());
            UiLanguage.Set(UiLanguage.English);
            Assert.True(page.ShowTool("difference"));
            Assert.Same(input, page.GetLogicalDescendants().OfType<TextBox>().Single(box => box.Name == "SampleInput"));
            Assert.Equal("51,19,-31", input.Text);
            Assert.Same(rows, Assert.Single(page.GetLogicalDescendants().OfType<DataGrid>()).ItemsSource);
            Assert.Equal("Color difference", label.Text);
            Assert.NotEqual(placeholder, input.PlaceholderText);
            UiLanguage.Set(UiLanguage.Chinese);
            Assert.Equal("色差计算", label.Text);
            Assert.Equal(placeholder, input.PlaceholderText);
        }
        finally
        {
            UiLanguage.Set(UiLanguage.Chinese);
            window.Close();
        }
    }
}
