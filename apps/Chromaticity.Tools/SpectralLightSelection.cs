using Avalonia.Controls;
using Chromaticity.Tools.Services;

namespace Chromaticity.Tools;

public sealed partial class MainView
{
    /// <summary>Shared lamp groups for the single-material and pair analyses.</summary>
    private sealed class SpectralLightSelection
    {
        private readonly ComboBox _group = Select(["常用 5 种", "全部 50 种", "自选光源"]);
        private readonly Dictionary<string, CheckBox> _lights = new();
        private static readonly string[] Common = ColorInconstancyCalculations.Lights.Select(light => light.Id).ToArray();
        public Control View { get; }
        public event Action? Changed;

        public SpectralLightSelection(string prefix, params (string Label, Control Input)[] extra)
        {
            _group.Name = prefix + "LightGroup";
            var choices = new ScrollViewer { MaxHeight = 240, IsVisible = false };
            _group.SelectionChanged += (_, _) =>
            {
                choices.IsVisible = _group.SelectedIndex == 2;
                if (choices.IsVisible) choices.Content ??= CreateChoices(prefix);
                Changed?.Invoke();
            };
            View = Stack(Fields([("分析光源", _group), ..extra]), choices);
        }

        private WrapPanel CreateChoices(string prefix)
        {
            var choices = new WrapPanel();
            foreach (var light in ToolCalculations.Illuminants)
            {
                var box = new CheckBox
                {
                    Content = light.DisplayName, IsChecked = Common.Contains(light.Id), Width = 144,
                    Name = prefix + "Lamp" + _lights.Count
                };
                box.IsCheckedChanged += (_, _) => Changed?.Invoke();
                _lights.Add(light.Id, box);
                choices.Children.Add(box);
            }
            return choices;
        }

        public string[] Selected(bool hasMeasuredLight = false)
        {
            if (_group.SelectedIndex == 0) return Common;
            if (_group.SelectedIndex == 1) return ToolCalculations.Illuminants.Select(light => light.Id).ToArray();
            var ids = _lights.Where(light => light.Value.IsChecked == true)
                .Select(light => light.Key).ToArray();
            if (ids.Length == 0 && !hasMeasuredLight) throw new ArgumentException("请至少选择一种分析光源。");
            return ids;
        }
    }
}
