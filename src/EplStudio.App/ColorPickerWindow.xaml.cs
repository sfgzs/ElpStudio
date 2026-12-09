using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EplStudio.App;

public partial class ColorPickerWindow : Window
{
    private bool _updating;
    private Color _color;

    public ColorPickerWindow(Color initialColor, IEnumerable<Color> recentColors)
    {
        InitializeComponent();
        _color = initialColor;
        SetColor(initialColor);
        foreach (Color color in recentColors.Distinct().Take(12))
            RecentColorsPanel.Children.Add(CreateColorSwatch(color));
        foreach (Color color in PresetColors)
            PresetColorsPanel.Children.Add(CreateColorSwatch(color));
    }

    public Color SelectedColor => _color;

    private static readonly Color[] PresetColors =
    {
        Colors.White, Colors.Black, Colors.Gray, Colors.DimGray,
        Colors.Red, Colors.OrangeRed, Colors.Orange, Colors.Gold,
        Colors.Yellow, Colors.GreenYellow, Colors.LimeGreen, Colors.Green,
        Colors.Teal, Colors.Cyan, Colors.DeepSkyBlue, Colors.DodgerBlue,
        Colors.Blue, Colors.MediumBlue, Colors.Indigo, Colors.MediumPurple,
        Colors.Purple, Colors.Magenta, Colors.HotPink, Colors.DeepPink,
        Colors.Brown, Colors.SaddleBrown, Colors.Tan, Colors.Beige,
        Colors.LightGray, Colors.Silver, Colors.LightBlue, Colors.LightGreen,
    };

    private Button CreateColorSwatch(Color color)
    {
        string hex = color.ToString();
        var button = new Button
        {
            Width = 25,
            Height = 25,
            Margin = new Thickness(2),
            Padding = new Thickness(0),
            Background = new SolidColorBrush(color),
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 198, 208)),
            BorderThickness = new Thickness(1),
            ToolTip = hex,
            Content = color.A < 255 ? "α" : null,
            Foreground = color.A < 128 ? Brushes.Black : Brushes.White,
        };
        button.Click += (_, _) => SetColor(color);
        return button;
    }

    private void SetColor(Color color)
    {
        _updating = true;
        try
        {
            _color = color;
            ColorPreview.Background = new SolidColorBrush(color);
            HexColorBox.Text = color.ToString();
            RedSlider.Value = color.R;
            GreenSlider.Value = color.G;
            BlueSlider.Value = color.B;
            AlphaSlider.Value = color.A;
            RedValue.Text = color.R.ToString(CultureInfo.InvariantCulture);
            GreenValue.Text = color.G.ToString(CultureInfo.InvariantCulture);
            BlueValue.Text = color.B.ToString(CultureInfo.InvariantCulture);
            AlphaValue.Text = color.A.ToString(CultureInfo.InvariantCulture);
            ValidationText.Text = "支持 #RGB、#ARGB、#RRGGBB、#AARRGGBB 或 WPF 颜色名称。";
            ValidationText.Foreground = new SolidColorBrush(Color.FromRgb(102, 112, 133));
        }
        finally
        {
            _updating = false;
        }
    }

    private void ChannelSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating || RedSlider is null) return;
        byte red = (byte)Math.Round(RedSlider.Value);
        byte green = (byte)Math.Round(GreenSlider.Value);
        byte blue = (byte)Math.Round(BlueSlider.Value);
        byte alpha = (byte)Math.Round(AlphaSlider.Value);
        SetColor(Color.FromArgb(alpha, red, green, blue));
    }

    private void HexColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating || HexColorBox is null) return;
        if (TryParseColor(HexColorBox.Text, out Color color))
        {
            _updating = true;
            try
            {
                _color = color;
                ColorPreview.Background = new SolidColorBrush(color);
                RedSlider.Value = color.R;
                GreenSlider.Value = color.G;
                BlueSlider.Value = color.B;
                AlphaSlider.Value = color.A;
                RedValue.Text = color.R.ToString(CultureInfo.InvariantCulture);
                GreenValue.Text = color.G.ToString(CultureInfo.InvariantCulture);
                BlueValue.Text = color.B.ToString(CultureInfo.InvariantCulture);
                AlphaValue.Text = color.A.ToString(CultureInfo.InvariantCulture);
                ValidationText.Text = "颜色值有效。";
                ValidationText.Foreground = new SolidColorBrush(Color.FromRgb(2, 122, 72));
            }
            finally
            {
                _updating = false;
            }
        }
        else
        {
            ValidationText.Text = "颜色格式无效。请使用 #RGB、#ARGB、#RRGGBB、#AARRGGBB 或 WPF 颜色名称。";
            ValidationText.Foreground = new SolidColorBrush(Color.FromRgb(180, 35, 24));
        }
    }

    private static bool TryParseColor(string text, out Color color)
    {
        string value = text.Trim();
        try
        {
            if (value.StartsWith('#'))
            {
                string hex = value[1..];
                if (hex.Length == 3)
                    hex = string.Concat(hex.Select(character => new string(character, 2)));
                if (hex.Length == 4)
                    hex = string.Concat(hex.Select(character => new string(character, 2)));
                if (hex.Length == 6)
                    hex = "FF" + hex;
                if (hex.Length is 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
                {
                    color = Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
                    return true;
                }
                color = Colors.Transparent;
                return false;
            }

            if (new BrushConverter().ConvertFromString(value) is SolidColorBrush namedBrush)
            {
                color = namedBrush.Color;
                return true;
            }
        }
        catch (FormatException)
        {
        }
        catch (NotSupportedException)
        {
        }

        color = Colors.Transparent;
        return false;
    }

    private void Transparent_Click(object sender, RoutedEventArgs e) =>
        SetColor(Color.FromArgb(0, _color.R, _color.G, _color.B));

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseColor(HexColorBox.Text, out Color parsed))
        {
            MessageBox.Show(this, "请先输入有效的颜色值。", "选择颜色", MessageBoxButton.OK, MessageBoxImage.Warning);
            HexColorBox.Focus();
            return;
        }
        _color = parsed;
        DialogResult = true;
    }
}
