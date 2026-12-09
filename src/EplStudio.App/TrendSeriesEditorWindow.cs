using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

public sealed class TrendSeriesEditorWindow : Window
{
    private readonly ObservableCollection<SeriesEntry> _series;
    private readonly ListBox _seriesList;
    private readonly TextBox _nameBox;
    private readonly TextBox _unitBox;
    private readonly TextBox _colorBox;
    private readonly ComboBox _dashStyleBox;
    private readonly CheckBox _visibleBox;
    private readonly TextBlock _validationText;
    private int _editingIndex = -1;

    public DesignerTrendSeriesDefinition PrimarySeries => Clone(_series[0].Definition);

    public IReadOnlyList<DesignerTrendSeriesDefinition> AdditionalSeries => _series
        .Skip(1)
        .Select(entry => Clone(entry.Definition))
        .ToArray();

    public TrendSeriesEditorWindow(
        DesignerTrendSeriesDefinition primarySeries,
        IEnumerable<DesignerTrendSeriesDefinition> additionalSeries,
        string title)
    {
        Title = title;
        Width = 620;
        Height = 680;
        MinWidth = 480;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;
        _series = new ObservableCollection<SeriesEntry>
        {
            new(Clone(primarySeries), true),
        };
        foreach (DesignerTrendSeriesDefinition series in additionalSeries)
            _series.Add(new SeriesEntry(Clone(series), false));

        _seriesList = new ListBox
        {
            ItemsSource = _series,
            ItemTemplate = CreateSeriesItemTemplate(),
            MinHeight = 110,
            MaxHeight = 180,
            Margin = new Thickness(0, 0, 0, 10),
        };
        _seriesList.SelectionChanged += SeriesList_SelectionChanged;
        _seriesList.AddHandler(CheckBox.CheckedEvent, new RoutedEventHandler(SeriesVisibility_Changed));
        _seriesList.AddHandler(CheckBox.UncheckedEvent, new RoutedEventHandler(SeriesVisibility_Changed));
        _nameBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _unitBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _colorBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center, Text = "#FF0072B2" };
        _dashStyleBox = new ComboBox { MinHeight = 28, Padding = new Thickness(3) };
        _dashStyleBox.Items.Add(new ComboBoxItem { Content = "实线", Tag = "solid" });
        _dashStyleBox.Items.Add(new ComboBoxItem { Content = "虚线", Tag = "dash" });
        _dashStyleBox.Items.Add(new ComboBoxItem { Content = "点线", Tag = "dot" });
        _dashStyleBox.SelectedIndex = 0;
        _visibleBox = new CheckBox { Content = "运行时初始显示此曲线", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
        _validationText = new TextBlock
        {
            Foreground = Brushes.Firebrick,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 4),
        };

        var addButton = CreateButton("新增曲线", (_, _) => PrepareNewSeries());
        var saveButton = CreateButton("应用修改", (_, _) => SaveSeries());
        var removeButton = CreateButton("删除所选", (_, _) => RemoveSelectedSeries());
        var showAllButton = CreateButton("全部显示", (_, _) => SetAllSeriesVisibility(true));
        var hideAllButton = CreateButton("全部隐藏", (_, _) => SetAllSeriesVisibility(false));
        var colorButton = CreateButton("选色…", ChooseColor);
        var listActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        listActions.Children.Add(addButton);
        listActions.Children.Add(saveButton);
        listActions.Children.Add(removeButton);
        listActions.Children.Add(showAllButton);
        listActions.Children.Add(hideAllButton);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = CreateButton("确定", Confirm_Click);
        okButton.IsDefault = true;
        okButton.MinWidth = 76;
        var cancelButton = CreateButton("取消", (_, _) => { DialogResult = false; });
        cancelButton.IsCancel = true;
        cancelButton.MinWidth = 76;
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var editor = new StackPanel();
        editor.Children.Add(new TextBlock
        {
            Text = "直接勾选曲线名称即可指定运行时显示哪些曲线；选择曲线可编辑其属性。默认曲线不可删除，所有曲线共用当前数值轴。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 8),
        });
        editor.Children.Add(_seriesList);
        editor.Children.Add(listActions);
        AddField(editor, "曲线名称（必填且不能重复）：", _nameBox);
        AddField(editor, "单位：", _unitBox);
        var colorRow = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
        colorRow.Children.Add(colorButton);
        DockPanel.SetDock(colorButton, Dock.Right);
        colorRow.Children.Add(_colorBox);
        AddField(editor, "曲线颜色：", colorRow);
        AddField(editor, "线型：", _dashStyleBox);
        editor.Children.Add(_visibleBox);
        editor.Children.Add(_validationText);
        editor.Children.Add(new TextBlock
        {
            Text = "最多可添加 15 条额外曲线；保存后会随窗体文件保存，并在程序启动时自动创建。",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });

        var editorScrollViewer = new ScrollViewer
        {
            Content = editor,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
        };
        var content = new DockPanel { Margin = new Thickness(14), LastChildFill = true };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        content.Children.Add(editorScrollViewer);
        Content = content;
        _seriesList.SelectedIndex = 0;
    }

    private sealed class SeriesEntry : INotifyPropertyChanged
    {
        private bool _isVisible;

        public DesignerTrendSeriesDefinition Definition { get; set; }
        public bool IsPrimary { get; }
        public string DisplayName => $"{(IsPrimary ? "默认曲线 · " : "曲线 · ")}{Definition.Name}  ·  {Definition.Unit}";

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value) return;
                _isVisible = value;
                Definition.IsVisible = value;
                OnPropertyChanged();
            }
        }

        public SeriesEntry(DesignerTrendSeriesDefinition definition, bool isPrimary)
        {
            Definition = definition;
            IsPrimary = isPrimary;
            _isVisible = definition.IsVisible;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static DataTemplate CreateSeriesItemTemplate()
    {
        var row = new FrameworkElementFactory(typeof(CheckBox));
        row.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding(nameof(SeriesEntry.DisplayName)));
        row.SetBinding(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding(nameof(SeriesEntry.IsVisible))
        {
            Mode = System.Windows.Data.BindingMode.TwoWay,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
        });
        row.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 4, 3, 4));
        return new DataTemplate { VisualTree = row };
    }

    private static DesignerTrendSeriesDefinition Clone(DesignerTrendSeriesDefinition series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return new DesignerTrendSeriesDefinition
        {
            Name = series.Name ?? "",
            Color = series.Color ?? "#FF0072B2",
            Unit = series.Unit ?? "",
            DashStyle = series.DashStyle ?? "solid",
            IsVisible = series.IsVisible,
        };
    }

    private static Button CreateButton(string label, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = label,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 6, 0),
        };
        button.Click += handler;
        return button;
    }

    private static void AddField(Panel panel, string label, UIElement editor)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2) });
        panel.Children.Add(editor);
    }

    private void PrepareNewSeries()
    {
        _editingIndex = -1;
        _seriesList.SelectedIndex = -1;
        _nameBox.Clear();
        _unitBox.Clear();
        _colorBox.Text = "#FF0072B2";
        _dashStyleBox.SelectedIndex = 0;
        _visibleBox.IsChecked = true;
        _validationText.Text = "新增曲线：填写属性后点击“应用修改”。";
        _nameBox.Focus();
    }

    private void SeriesVisibility_Changed(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not CheckBox { DataContext: SeriesEntry entry }) return;
        int index = _series.IndexOf(entry);
        if (index < 0) return;
        if (_seriesList.SelectedIndex != index) _seriesList.SelectedIndex = index;
        if (_editingIndex == index) _visibleBox.IsChecked = entry.IsVisible;
    }

    private void SetAllSeriesVisibility(bool isVisible)
    {
        foreach (SeriesEntry entry in _series) entry.IsVisible = isVisible;
        _visibleBox.IsChecked = isVisible;
        _validationText.Text = isVisible ? "已选中显示全部曲线。" : "已取消显示全部曲线。";
    }

    private void SeriesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = _seriesList.SelectedIndex;
        if (index < 0 || index >= _series.Count) return;
        _editingIndex = index;
        DesignerTrendSeriesDefinition series = _series[index].Definition;
        _nameBox.Text = series.Name;
        _unitBox.Text = series.Unit;
        _colorBox.Text = series.Color;
        SelectDashStyle(series.DashStyle);
        _visibleBox.IsChecked = series.IsVisible;
        _validationText.Text = "修改所选曲线后点击“应用修改”。";
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_editingIndex >= 0 && _editingIndex < _series.Count)
        {
            DesignerTrendSeriesDefinition current = _series[_editingIndex].Definition;
            bool changed = _nameBox.Text.Trim() != current.Name || _unitBox.Text.Trim() != current.Unit ||
                _colorBox.Text.Trim() != current.Color || (_dashStyleBox.SelectedItem as ComboBoxItem)?.Tag as string != current.DashStyle ||
                (_visibleBox.IsChecked == true) != current.IsVisible;
            if (changed && !SaveSeries()) return;
        }
        else if (!string.IsNullOrWhiteSpace(_nameBox.Text) && !SaveSeries())
        {
            return;
        }
        DialogResult = true;
    }

    private bool SaveSeries()
    {
        string name = _nameBox.Text.Trim();
        string unit = _unitBox.Text.Trim();
        string color = _colorBox.Text.Trim();
        string dashStyle = (_dashStyleBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        if (name.Length is 0 or > 128)
        {
            _validationText.Text = "曲线名称不能为空，且不能超过 128 个字符。";
            return false;
        }
        if (unit.Length > 32)
        {
            _validationText.Text = "单位不能超过 32 个字符。";
            return false;
        }
        if (_series.Where((_, index) => index != _editingIndex)
            .Any(entry => entry.Definition.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _validationText.Text = "曲线名称不能与默认曲线或其他曲线重复。";
            return false;
        }
        if (!TryReadColor(color))
        {
            _validationText.Text = "颜色格式无效，请使用“选色…”或输入 WPF 颜色名称 / 十六进制颜色。";
            return false;
        }

        var updated = new DesignerTrendSeriesDefinition
        {
            Name = name,
            Unit = unit,
            Color = color,
            DashStyle = dashStyle,
            IsVisible = _visibleBox.IsChecked == true,
        };
        if (_editingIndex < 0)
        {
            if (_series.Count - 1 >= 15)
            {
                _validationText.Text = "最多只能添加 15 条额外曲线。";
                return false;
            }
            _series.Add(new SeriesEntry(updated, false));
            _editingIndex = _series.Count - 1;
        }
        else
        {
            _series[_editingIndex] = new SeriesEntry(updated, _series[_editingIndex].IsPrimary);
        }
        _seriesList.SelectedIndex = _editingIndex;
        _validationText.Text = "曲线已更新；点击“确定”保存到窗体。";
        return true;
    }

    private void RemoveSelectedSeries()
    {
        int index = _seriesList.SelectedIndex;
        if (index == 0)
        {
            _validationText.Text = "默认曲线不能删除；如需隐藏，请取消勾选“运行时初始显示此曲线”。";
            return;
        }
        if (index < 0) return;
        _series.RemoveAt(index);
        _editingIndex = -1;
        _seriesList.SelectedIndex = Math.Min(index, _series.Count - 1);
        if (_seriesList.SelectedIndex < 0) PrepareNewSeries();
        _validationText.Text = "所选曲线已删除；点击“确定”保存。";
    }

    private void ChooseColor(object sender, RoutedEventArgs e)
    {
        Color initialColor = TryReadColor(_colorBox.Text, out Color parsedColor) ? parsedColor : Color.FromRgb(0, 114, 178);
        var dialog = new ColorPickerWindow(initialColor, Array.Empty<Color>()) { Owner = this };
        if (dialog.ShowDialog() == true) _colorBox.Text = dialog.SelectedColor.ToString();
    }

    private static bool TryReadColor(string value) => TryReadColor(value, out _);

    private static bool TryReadColor(string value, out Color color)
    {
        try
        {
            if (new BrushConverter().ConvertFromString(value) is SolidColorBrush brush)
            {
                color = brush.Color;
                return true;
            }
        }
        catch (FormatException)
        {
        }
        color = default;
        return false;
    }

    private void SelectDashStyle(string dashStyle)
    {
        _dashStyleBox.SelectedItem = _dashStyleBox.Items
            .Cast<ComboBoxItem>()
            .FirstOrDefault(item => Equals(item.Tag, dashStyle));
        if (_dashStyleBox.SelectedIndex < 0) _dashStyleBox.SelectedIndex = 0;
    }
}
