using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace EplStudio.App;

public sealed class ShapePointsEditorWindow : Window
{
    private readonly ObservableCollection<Point> _points;
    private readonly ListBox _pointsList;
    private readonly TextBox _xBox;
    private readonly TextBox _yBox;
    private readonly TextBlock _validationText;
    private readonly int _minimumPoints;

    public string PointsText => string.Join(';', _points.Select(point =>
        $"{point.X.ToString("0.########", CultureInfo.InvariantCulture)},{point.Y.ToString("0.########", CultureInfo.InvariantCulture)}"));

    public ShapePointsEditorWindow(string pointsText, string title, int minimumPoints)
    {
        Title = title;
        Width = 420;
        Height = 470;
        MinWidth = 340;
        MinHeight = 350;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;
        _minimumPoints = minimumPoints;
        _points = new ObservableCollection<Point>(ParsePoints(pointsText));
        _pointsList = new ListBox { ItemsSource = _points, DisplayMemberPath = "", MinHeight = 150, Margin = new Thickness(0, 0, 0, 8) };
        _pointsList.SelectionChanged += PointsList_SelectionChanged;
        _xBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _yBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _validationText = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) };

        var addButton = new Button { Content = "添加点", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        addButton.Click += AddPoint_Click;
        var updateButton = new Button { Content = "更新所选", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        updateButton.Click += UpdatePoint_Click;
        var removeButton = new Button { Content = "删除", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        removeButton.Click += RemovePoint_Click;
        var upButton = new Button { Content = "上移", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        upButton.Click += (_, _) => MoveSelected(-1);
        var downButton = new Button { Content = "下移", Padding = new Thickness(8, 3, 8, 3) };
        downButton.Click += (_, _) => MoveSelected(1);
        var pointActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 10) };
        pointActions.Children.Add(addButton);
        pointActions.Children.Add(updateButton);
        pointActions.Children.Add(removeButton);
        pointActions.Children.Add(upButton);
        pointActions.Children.Add(downButton);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
        okButton.Click += Confirm_Click;
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4) };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var content = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        var editor = new StackPanel();
        editor.Children.Add(new TextBlock { Text = $"坐标点顺序（至少 {_minimumPoints} 个）：", Margin = new Thickness(0, 0, 0, 5) });
        editor.Children.Add(_pointsList);
        var coordinates = new Grid();
        coordinates.ColumnDefinitions.Add(new ColumnDefinition());
        coordinates.ColumnDefinitions.Add(new ColumnDefinition());
        var xEditor = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
        xEditor.Children.Add(new TextBlock { Text = "X 坐标：", Margin = new Thickness(0, 0, 0, 3) });
        xEditor.Children.Add(_xBox);
        var yEditor = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
        yEditor.Children.Add(new TextBlock { Text = "Y 坐标：", Margin = new Thickness(0, 0, 0, 3) });
        yEditor.Children.Add(_yBox);
        Grid.SetColumn(yEditor, 1);
        coordinates.Children.Add(xEditor);
        coordinates.Children.Add(yEditor);
        editor.Children.Add(coordinates);
        editor.Children.Add(_validationText);
        editor.Children.Add(pointActions);
        editor.Children.Add(new TextBlock
        {
            Text = "坐标以形状自身左上角为原点，使用不受系统区域设置影响的数字格式。",
            Foreground = System.Windows.Media.Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(editor);
        Content = content;
    }

    private static Point[] ParsePoints(string pointsText)
    {
        if (string.IsNullOrWhiteSpace(pointsText)) return Array.Empty<Point>();
        var points = new List<Point>();
        foreach (string part in pointsText.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] coordinates = part.Split(',', StringSplitOptions.TrimEntries);
            if (coordinates.Length != 2 ||
                !double.TryParse(coordinates[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                !double.TryParse(coordinates[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                !double.IsFinite(x) || !double.IsFinite(y))
                throw new FormatException("形状坐标格式无效；请使用 x,y;x,y 的格式。 ");
            points.Add(new Point(x, y));
        }
        return points.ToArray();
    }

    private bool TryReadPoint(out Point point)
    {
        if (double.TryParse(_xBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) && double.IsFinite(x) &&
            double.TryParse(_yBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double y) && double.IsFinite(y))
        {
            point = new Point(x, y);
            return true;
        }
        _validationText.Text = "X、Y 必须是有效的有限数字（小数点使用 .）。";
        point = default;
        return false;
    }

    private void PointsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_pointsList.SelectedItem is not Point point) return;
        _xBox.Text = point.X.ToString("0.########", CultureInfo.InvariantCulture);
        _yBox.Text = point.Y.ToString("0.########", CultureInfo.InvariantCulture);
        _validationText.Text = "";
    }

    private void AddPoint_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadPoint(out Point point)) return;
        _points.Add(point);
        _pointsList.SelectedIndex = _points.Count - 1;
        _validationText.Text = "";
    }

    private void UpdatePoint_Click(object sender, RoutedEventArgs e)
    {
        int index = _pointsList.SelectedIndex;
        if (index < 0)
        {
            _validationText.Text = "请先选择要更新的坐标点。";
            return;
        }
        if (!TryReadPoint(out Point point)) return;
        _points[index] = point;
        _pointsList.SelectedIndex = index;
        _validationText.Text = "";
    }

    private void RemovePoint_Click(object sender, RoutedEventArgs e)
    {
        int index = _pointsList.SelectedIndex;
        if (index < 0) return;
        _points.RemoveAt(index);
        _pointsList.SelectedIndex = Math.Min(index, _points.Count - 1);
        _validationText.Text = "";
    }

    private void MoveSelected(int offset)
    {
        int index = _pointsList.SelectedIndex;
        int target = index + offset;
        if (index < 0 || target < 0 || target >= _points.Count) return;
        _points.Move(index, target);
        _pointsList.SelectedIndex = target;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_points.Count < _minimumPoints)
        {
            _validationText.Text = $"该形状至少需要 {_minimumPoints} 个坐标点。";
            return;
        }
        DialogResult = true;
    }
}
