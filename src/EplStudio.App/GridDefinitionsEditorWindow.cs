using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace EplStudio.App;

public sealed class GridDefinitionsEditorWindow : Window
{
    private readonly TextBox _rowsBox;
    private readonly TextBox _columnsBox;
    private readonly TextBlock _validationText;

    public string RowDefinitions => _rowsBox.Text.Trim();
    public string ColumnDefinitions => _columnsBox.Text.Trim();

    public GridDefinitionsEditorWindow(string rows, string columns, string title)
    {
        Title = title;
        Width = 430;
        Height = 350;
        MinWidth = 350;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;

        _rowsBox = new TextBox { Text = rows, MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _columnsBox = new TextBox { Text = columns, MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _validationText = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
        okButton.Click += Confirm_Click;
        buttons.Children.Add(okButton);
        buttons.Children.Add(new Button { Content = "取消", IsCancel = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4) });

        var editor = new StackPanel { Margin = new Thickness(14) };
        editor.Children.Add(new TextBlock { Text = "行定义（用分号分隔）：", Margin = new Thickness(0, 0, 0, 3) });
        editor.Children.Add(_rowsBox);
        editor.Children.Add(new TextBlock { Text = "列定义（用分号分隔）：", Margin = new Thickness(0, 10, 0, 3) });
        editor.Children.Add(_columnsBox);
        editor.Children.Add(new TextBlock
        {
            Text = "每项可填写 Auto、*、2*（星号权重）或像素数值；留空时由 WPF 自动提供默认行列。",
            Foreground = System.Windows.Media.Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        });
        editor.Children.Add(_validationText);
        editor.Children.Add(buttons);
        Content = editor;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidate(_rowsBox.Text, out string error) || !TryValidate(_columnsBox.Text, out error))
        {
            _validationText.Text = error;
            return;
        }
        DialogResult = true;
    }

    private static bool TryValidate(string text, out string error)
    {
        string[] definitions = text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (definitions.Length > 100)
        {
            error = "行或列定义最多支持 100 项。";
            return false;
        }
        foreach (string definition in definitions)
        {
            if (IsValidLength(definition)) continue;
            error = $"无效的 Grid 长度“{definition}”；请使用 Auto、*、正权重* 或非负像素数值。";
            return false;
        }
        error = "";
        return true;
    }

    private static bool IsValidLength(string value)
    {
        if (value.Equals("Auto", StringComparison.OrdinalIgnoreCase) || value == "*") return true;
        if (value.EndsWith('*'))
            return double.TryParse(value[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double weight) &&
                   double.IsFinite(weight) && weight > 0 && weight <= 100000;
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pixels) &&
               double.IsFinite(pixels) && pixels >= 0 && pixels <= 100000;
    }
}
