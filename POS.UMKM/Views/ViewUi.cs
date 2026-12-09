using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PosUmkm.Views;

internal static class ViewUi
{
    internal static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    internal static TextBlock Text(string value, double size = 14, string color = "InkBrush", bool strong = false) =>
        new()
        {
            Text = value, FontSize = size, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap,
            FontWeight = strong ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal
        };

    internal static StackPanel Stack(double spacing, params UIElement[] children)
    {
        var stack = new StackPanel { Spacing = spacing };
        foreach (var child in children)
            stack.Children.Add(child);
        return stack;
    }

    internal static Border Card(UIElement child) =>
        new()
        {
            Child = child, Background = Brush("CardBrush"), Padding = new Thickness(18),
            BorderBrush = Brush("LineBrush"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12)
        };

    internal static Button Button(string text, RoutedEventHandler click, bool primary = false)
    {
        var button = new Button { Content = text, MinHeight = 36 };
        if (primary)
            button.Style = (Style)Application.Current.Resources["PrimaryButton"];
        button.Click += click;
        return button;
    }

    internal static TextBox Money(string label, long? amount = null) => new()
    {
        Header = label,
        PlaceholderText = "0",
        Text = amount?.ToString(CultureInfo.InvariantCulture) ?? "",
        InputScope = new Microsoft.UI.Xaml.Input.InputScope
        {
            Names = { new Microsoft.UI.Xaml.Input.InputScopeName { NameValue = Microsoft.UI.Xaml.Input.InputScopeNameValue.Number } }
        }
    };

    internal static bool TryMoney(string text, out long value) =>
        long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    internal static long ReadMoney(TextBox input, string description, bool emptyAllowed = false)
    {
        if (emptyAllowed && string.IsNullOrWhiteSpace(input.Text))
            return 0;
        if (!TryMoney(input.Text, out long value))
            throw new ArgumentException($"{description} harus berupa angka rupiah tanpa titik atau koma.");
        return value;
    }

    internal static StackPanel Row(params UIElement[] children)
    {
        var row = Stack(8, children);
        row.Orientation = Orientation.Horizontal;
        return row;
    }

    internal static Grid Split(FrameworkElement left, FrameworkElement right)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(left);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }
}
