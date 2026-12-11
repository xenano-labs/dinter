using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Documentos;

namespace Dinter.Portable;

internal static class EditorControls
{
    internal static StackPanel Form() => new() { Spacing = 8, MaxWidth = 850, Margin = new Thickness(16) };
    internal static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
    internal static TextBox Field(Panel panel, string label, string value, bool multiline = false)
    {
        string caption = UiText.Get(label).TrimStart('_');
        panel.Children.Add(Label(caption));
        var box = new TextBox { Text = value, AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 110 : 36,
            MaxHeight = multiline ? 520 : double.PositiveInfinity };
        AutomationProperties.SetName(box, caption);
        panel.Children.Add(box);
        return box;
    }

    internal static ComboBox Select(Panel panel, string label, string[] items, int selected)
    {
        string caption = UiText.Get(label).TrimStart('_');
        panel.Children.Add(Label(caption));
        var box = new ComboBox { ItemsSource = items, SelectedIndex = selected, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(box, caption);
        panel.Children.Add(box);
        return box;
    }
}
