using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EplStudio.App;

internal sealed class RuntimeLogViewerWindow : Window
{
    private readonly string _logDirectory;
    private readonly ListBox _logs = new();
    private readonly TextBox _filter = new();
    private readonly TextBox _content = new();
    private readonly TextBlock _status = new();
    private string _loadedContent = string.Empty;

    public RuntimeLogViewerWindow(string logDirectory)
    {
        _logDirectory = logDirectory;
        Title = "运行日志查看器";
        Width = 900;
        Height = 620;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(10) };
        var toolbar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(toolbar, Dock.Top);
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var refresh = new Button { Content = "刷新", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        refresh.Click += (_, _) => RefreshLogs();
        var openFolder = new Button { Content = "打开日志目录", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 10, 0) };
        openFolder.Click += (_, _) => OpenLogDirectory();
        actions.Children.Add(refresh);
        actions.Children.Add(openFolder);
        actions.Children.Add(new TextBlock { Text = "筛选内容：", VerticalAlignment = VerticalAlignment.Center });
        _filter.MinWidth = 180;
        _filter.VerticalContentAlignment = VerticalAlignment.Center;
        _filter.TextChanged += (_, _) => ApplyFilter();
        actions.Children.Add(_filter);
        toolbar.Children.Add(actions);
        root.Children.Add(toolbar);

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _logs.SelectionChanged += (_, _) => LoadSelectedLog();
        split.Children.Add(_logs);
        var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Background = Brushes.LightGray };
        Grid.SetColumn(splitter, 1);
        split.Children.Add(splitter);
        var contentPanel = new DockPanel();
        DockPanel.SetDock(_status, Dock.Bottom);
        _status.Margin = new Thickness(4, 6, 0, 0);
        contentPanel.Children.Add(_status);
        _content.IsReadOnly = true;
        _content.AcceptsReturn = true;
        _content.TextWrapping = TextWrapping.NoWrap;
        _content.FontFamily = new FontFamily("Consolas");
        _content.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _content.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        _content.Padding = new Thickness(6);
        contentPanel.Children.Add(_content);
        Grid.SetColumn(contentPanel, 2);
        split.Children.Add(contentPanel);
        root.Children.Add(split);
        Content = root;
        Loaded += (_, _) => RefreshLogs();
    }

    private void RefreshLogs()
    {
        try
        {
            IReadOnlyList<RuntimeLogEntry> entries = RuntimeLogCatalog.List(_logDirectory);
            _logs.ItemsSource = entries;
            _status.Text = entries.Count == 0 ? "未找到运行日志。" : $"显示最近 {entries.Count} 个日志（最多 100 个）。";
            if (entries.Count > 0) _logs.SelectedIndex = 0;
            else { _loadedContent = string.Empty; _content.Clear(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _status.Text = "无法读取运行日志列表。";
            MessageBox.Show(this, $"无法读取运行日志目录“{_logDirectory}”：{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadSelectedLog()
    {
        if (_logs.SelectedItem is not RuntimeLogEntry entry) return;
        try
        {
            _loadedContent = RuntimeLogCatalog.Read(_logDirectory, entry.FileName);
            ApplyFilter();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _loadedContent = string.Empty;
            _content.Clear();
            _status.Text = $"无法读取 {entry.FileName}。";
            MessageBox.Show(this, $"无法读取运行日志“{entry.FileName}”：{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyFilter()
    {
        string query = _filter.Text;
        if (query.Length == 0)
        {
            _content.Text = _loadedContent;
            return;
        }

        string[] matchingLines = _loadedContent.Split('\n')
            .Where(line => line.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        _content.Text = string.Join(Environment.NewLine, matchingLines);
        _status.Text = $"筛选匹配 {matchingLines.Length} 行。";
    }

    private void OpenLogDirectory()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_logDirectory) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"无法打开运行日志目录“{_logDirectory}”：{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
