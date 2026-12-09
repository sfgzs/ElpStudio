#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DesignerTrendWorkbench;

public partial class MainForm
{
    private readonly Canvas _plot = new();
    private readonly Polyline _line = new() { Stroke = Brushes.SteelBlue, StrokeThickness = 2 };
    private readonly List<double> _values = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private int _index;

    public MainForm()
    {
        InitializeComponent();
        // 设计器只画 Border 占位；复杂可视化控件由 code-behind 注入，保持界面/逻辑分离。
        趋势容器.Child = _plot;
        _plot.Children.Add(_line);
        _timer.Tick += (_, _) => 采样();
        设备选择.SelectedIndex = 0;
        Loaded += (_, _) => 状态栏.Text = "就绪：点击开始采集。仿真值不是真实设备数据。";
    }

    private void 采样()
    {
        string device = 设备选择.SelectedItem?.ToString() ?? "设备A";
        double value = TrendRules.NextValue(_index++, TrendRules.DeviceOffset(device));
        _values.Add(value);
        if (_values.Count > 60) _values.RemoveAt(0);
        重绘();
        当前值.Text = TrendRules.Format(value);
        状态栏.Text = TrendRules.IsAlarm(value)
            ? $"告警：{device} 超过教学阈值 {TrendRules.AlarmThreshold:F1}"
            : $"采样中：{device}，{_values.Count} 个点（确定性公式，无真实采集）";
    }

    private void 重绘()
    {
        var points = TrendRules.ToPoints(_values, 趋势容器.Width, 趋势容器.Height);
        var collection = new PointCollection();
        foreach ((double x, double y) in points) collection.Add(new Point(x, y));
        _line.Points = collection;
    }

    private void 切换采集()
    {
        if (_timer.IsEnabled)
        {
            _timer.Stop();
            采集按钮.Content = "开始采集";
            状态栏.Text = "已停止采集：" + _values.Count + " 个点保留在内存中。";
        }
        else
        {
            _timer.Start();
            采集按钮.Content = "停止采集";
            状态栏.Text = "采集中：每 300 ms 追加一个确定性仿真点。";
        }
    }

    private void 切换设备()
    {
        _index = 0;
        _values.Clear();
        重绘();
        当前值.Text = "尚未采样";
        状态栏.Text = "已切换设备并清空曲线。";
    }
}
