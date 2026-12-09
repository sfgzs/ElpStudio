using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

public sealed class DataGridSchemaEditorWindow : Window
{
    private const int MaximumColumns = 64;
    private const int MaximumRows = 5000;
    private const int MaximumCellLength = 4096;
    private readonly ObservableCollection<DesignerDataGridColumnDefinition> _columns;
    private readonly ListBox _columnsList;
    private readonly TextBox _headerBox;
    private readonly TextBox _rowsBox;
    private readonly TextBlock _validationText;

    public List<DesignerDataGridColumnDefinition> Columns => _columns
        .Select(column => new DesignerDataGridColumnDefinition { Header = column.Header.Trim() }).ToList();

    public List<List<string>> Rows { get; private set; } = new();

    public DataGridSchemaEditorWindow(DesignerControlDefinition control, string title)
    {
        Title = title;
        Width = 620;
        Height = 600;
        MinWidth = 480;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;

        _columns = new ObservableCollection<DesignerDataGridColumnDefinition>(
            (control.DataGridColumns ?? new List<DesignerDataGridColumnDefinition>())
                .Select(column => new DesignerDataGridColumnDefinition { Header = column.Header ?? "" }));
        if (_columns.Count == 0) _columns.Add(new DesignerDataGridColumnDefinition { Header = "项目" });
        _columnsList = new ListBox { ItemsSource = _columns, DisplayMemberPath = nameof(DesignerDataGridColumnDefinition.Header), MinHeight = 90, Margin = new Thickness(0, 0, 0, 6) };
        _columnsList.SelectionChanged += ColumnsList_SelectionChanged;
        _headerBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _rowsBox = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            MinHeight = 150,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
        };
        IEnumerable<List<string>> initialRows = control.DataGridColumns is { Count: > 0 }
            ? control.DataGridRows ?? new List<List<string>>()
            : (control.Items ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(item => new List<string> { item });
        _rowsBox.Text = FormatRows(initialRows);
        _validationText = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) };

        var addButton = new Button { Content = "添加列", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        addButton.Click += AddColumn_Click;
        var updateButton = new Button { Content = "更新列名", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        updateButton.Click += UpdateColumn_Click;
        var removeButton = new Button { Content = "删除列", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        removeButton.Click += RemoveColumn_Click;
        var moveUpButton = new Button { Content = "上移列", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        moveUpButton.Click += (_, _) => MoveColumn(-1);
        var moveDownButton = new Button { Content = "下移列", Padding = new Thickness(8, 3, 8, 3) };
        moveDownButton.Click += (_, _) => MoveColumn(1);
        var columnActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        columnActions.Children.Add(addButton);
        columnActions.Children.Add(updateButton);
        columnActions.Children.Add(removeButton);
        columnActions.Children.Add(moveUpButton);
        columnActions.Children.Add(moveDownButton);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
        okButton.Click += Confirm_Click;
        buttons.Children.Add(okButton);
        buttons.Children.Add(new Button { Content = "取消", IsCancel = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4) });

        var content = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        var editor = new StackPanel();
        editor.Children.Add(new TextBlock { Text = "列定义（标题按顺序对应每行单元格）：", Margin = new Thickness(0, 0, 0, 4) });
        editor.Children.Add(_columnsList);
        var headerEditor = new Grid();
        headerEditor.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerEditor.ColumnDefinitions.Add(new ColumnDefinition());
        headerEditor.Children.Add(new TextBlock { Text = "列标题：", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        Grid.SetColumn(_headerBox, 1);
        headerEditor.Children.Add(_headerBox);
        editor.Children.Add(headerEditor);
        editor.Children.Add(columnActions);
        editor.Children.Add(new TextBlock { Text = "数据行（每行一条记录，单元格之间按 Tab 分隔）：", Margin = new Thickness(0, 0, 0, 4) });
        editor.Children.Add(_rowsBox);
        editor.Children.Add(new TextBlock
        {
            Text = "空单元格可留空；每行的单元格数量必须与列数一致。旧版分号分隔项目会作为单列数据导入。",
            Foreground = System.Windows.Media.Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
        });
        editor.Children.Add(_validationText);
        content.Children.Add(editor);
        Content = content;
    }

    private static string FormatRows(IEnumerable<List<string>> rows) => string.Join(Environment.NewLine, rows.Select(row => string.Join('\t', row)));

    private void ColumnsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_columnsList.SelectedItem is DesignerDataGridColumnDefinition column)
        {
            _headerBox.Text = column.Header;
            _validationText.Text = "";
        }
    }

    private bool TryGetHeader(out string header)
    {
        header = _headerBox.Text.Trim();
        if (header.Length is > 0 and <= 64 && !header.Contains('\t') && !header.Contains('\r') && !header.Contains('\n')) return true;
        _validationText.Text = "列标题不能为空、不能超过 64 个字符，也不能包含制表符或换行。";
        return false;
    }

    private void AddColumn_Click(object sender, RoutedEventArgs e)
    {
        if (_columns.Count >= MaximumColumns) { _validationText.Text = $"最多支持 {MaximumColumns} 列。"; return; }
        if (!TryGetHeader(out string header)) return;
        if (_columns.Any(column => column.Header.Equals(header, StringComparison.OrdinalIgnoreCase)))
        {
            _validationText.Text = "列标题不能重复。";
            return;
        }
        if (!TryAdjustRowCells(_columns.Count, add: true)) return;
        _columns.Add(new DesignerDataGridColumnDefinition { Header = header });
        _columnsList.SelectedIndex = _columns.Count - 1;
        _validationText.Text = "";
    }

    private void UpdateColumn_Click(object sender, RoutedEventArgs e)
    {
        int index = _columnsList.SelectedIndex;
        if (index < 0) { _validationText.Text = "请先选择要更新的列。"; return; }
        if (!TryGetHeader(out string header)) return;
        if (_columns.Where((_, itemIndex) => itemIndex != index).Any(column => column.Header.Equals(header, StringComparison.OrdinalIgnoreCase)))
        {
            _validationText.Text = "列标题不能重复。";
            return;
        }
        _columns[index].Header = header;
        _columnsList.Items.Refresh();
        _columnsList.SelectedIndex = index;
        _validationText.Text = "";
    }

    private void RemoveColumn_Click(object sender, RoutedEventArgs e)
    {
        if (_columns.Count <= 1) { _validationText.Text = "DataGrid 至少需要一列。"; return; }
        int index = _columnsList.SelectedIndex;
        if (index < 0) return;
        if (!TryAdjustRowCells(index, add: false)) return;
        _columns.RemoveAt(index);
        _columnsList.SelectedIndex = Math.Min(index, _columns.Count - 1);
        _validationText.Text = "";
    }

    private bool TryAdjustRowCells(int index, bool add)
    {
        string[] lines = _rowsBox.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var adjustedLines = new List<string>(lines.Length);
        foreach (string line in lines)
        {
            string[] cells = line.TrimEnd('\r').Split('\t');
            if (cells.Length != _columns.Count)
            {
                _validationText.Text = $"请先确保每行有 {_columns.Count} 个单元格，再增删列。";
                return false;
            }
            string[] adjustedCells = add
                ? cells.Append("").ToArray()
                : cells.Where((_, cellIndex) => cellIndex != index).ToArray();
            adjustedLines.Add(string.Join('\t', adjustedCells));
        }
        _rowsBox.Text = string.Join(Environment.NewLine, adjustedLines);
        return true;
    }

    private void MoveColumn(int offset)
    {
        int index = _columnsList.SelectedIndex;
        int target = index + offset;
        if (index < 0 || target < 0 || target >= _columns.Count) return;
        string[] lines = _rowsBox.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var reorderedLines = new List<string>(lines.Length);
        foreach (string line in lines)
        {
            string[] cells = line.TrimEnd('\r').Split('\t');
            if (cells.Length != _columns.Count)
            {
                _validationText.Text = $"请先确保每行有 {_columns.Count} 个单元格，再调整列顺序。";
                return;
            }
            (cells[index], cells[target]) = (cells[target], cells[index]);
            reorderedLines.Add(string.Join('\t', cells));
        }
        _rowsBox.Text = string.Join(Environment.NewLine, reorderedLines);
        _columns.Move(index, target);
        _columnsList.SelectedIndex = target;
        _validationText.Text = "";
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_columns.Count is < 1 or > MaximumColumns)
        {
            _validationText.Text = $"列数必须在 1 到 {MaximumColumns} 之间。";
            return;
        }
        string[] headers = _columns.Select(column => column.Header.Trim()).ToArray();
        if (headers.Any(header => header.Length is 0 or > 64) || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Length)
        {
            _validationText.Text = "列标题必须非空、最多 64 个字符且不能重复。";
            return;
        }
        string[] lines = _rowsBox.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length > MaximumRows)
        {
            _validationText.Text = $"最多支持 {MaximumRows} 行数据。";
            return;
        }
        var rows = new List<List<string>>(lines.Length);
        foreach (string line in lines)
        {
            string[] cells = line.TrimEnd('\r').Split('\t');
            if (cells.Length != headers.Length)
            {
                _validationText.Text = $"每行必须有 {headers.Length} 个单元格（当前有 {cells.Length} 个）。";
                return;
            }
            if (cells.Any(cell => cell.Length > MaximumCellLength))
            {
                _validationText.Text = $"单元格内容不能超过 {MaximumCellLength} 个字符。";
                return;
            }
            rows.Add(cells.ToList());
        }
        Rows = rows;
        DialogResult = true;
    }
}
