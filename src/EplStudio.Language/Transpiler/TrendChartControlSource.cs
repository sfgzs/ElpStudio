namespace EplStudio.Language.Transpiler;

internal static class TrendChartControlSource
{
    internal const string Source = """
        private sealed class EplTrendChart : System.Windows.FrameworkElement
        {
            private sealed record Sample(System.DateTimeOffset Timestamp, double Value, long Index);
            private sealed record AxisTick(double Value, string Label);
            private sealed class SeriesData
            {
                public required string Name { get; set; }
                public required string Unit { get; set; }
                public required string Color { get; set; }
                public required System.Windows.Media.Brush Brush { get; set; }
                public required string DashStyle { get; set; }
                public bool IsVisible { get; set; } = true;
                public System.DateTimeOffset? FirstSampleTimestamp { get; set; }
                public System.Collections.Generic.List<Sample> Samples { get; } = new();
            }

            private readonly System.Collections.Generic.List<SeriesData> _series = new();
            private readonly System.Collections.Generic.List<(System.Windows.Rect Bounds, SeriesData Series)> _legendHitRegions = new();
            private string _seriesName = "Trend";
            private string _unit = "";
            private double _minimum = 0;
            private double _maximum = 100;
            private int _timeWindowSeconds = 24;
            private double _valueTickInterval;
            private int _timeTickIntervalSeconds;
            private double _strokeThickness = 2.5;
            private string _xAxisMode = "Time";
            private string _interactionMode = "Cursor";
            private string _timeFormat = "HH:mm:ss.fff";
            private string _valueFormat = "0.000";
            private bool _autoScale;
            private bool _showLegend = true;
            private bool _legendToggleEnabled = true;
            private bool _showEmptyHint = true;
            private bool _showMarkers;
            private bool _showCurrentValue = true;
            private bool _zoomEnabled = true;
            private int _maximumSamples = 10000;
            private double? _viewXMinimum;
            private double? _viewXMaximum;
            private double? _viewYMinimum;
            private double? _viewYMaximum;
            private bool _isZoomed;
            private System.Windows.Point? _dragStart;
            private System.Windows.Point? _dragCurrent;
            private bool _isPanning;
            private System.Windows.Point? _panOrigin;
            private (double Minimum, double Maximum)? _panXRange;
            private (double Minimum, double Maximum)? _panYRange;
            private double? _measureStartX;
            private double? _measureStartY;
            private double? _measureEndX;
            private double? _measureEndY;
            private System.Windows.Point? _cursorPosition;
            private string _strokeDashArray = "solid";
            private string _lineColor = "#FFDA5A36";
            private string _gridColor = "#FFE7ECF2";
            private string _axisColor = "#FF667085";
            private string _plotBackground = "#FFFBFCFE";
            private string _surfaceColor = "#FFFFFFFF";
            private string _borderColor = "#FFE0E7EF";
            private System.Windows.Media.Brush _lineBrush = CreateFrozenBrush("#FFDA5A36");
            private System.Windows.Media.Brush _gridBrush = CreateFrozenBrush("#FFE7ECF2");
            private System.Windows.Media.Brush _axisBrush = CreateFrozenBrush("#FF667085");
            private System.Windows.Media.Brush _plotBrush = CreateFrozenBrush("#FFFBFCFE");
            private System.Windows.Media.Brush _surfaceBrush = CreateFrozenBrush("#FFFFFFFF");
            private System.Windows.Media.Brush _borderBrush = CreateFrozenBrush("#FFE0E7EF");
            private Sample? _hoveredSample;
            private SeriesData? _hoveredSeries;
            private System.Windows.Point? _hoverPosition;

            public EplTrendChart()
            {
                ClipToBounds = true;
                MinWidth = 240;
                MinHeight = 160;
                IsHitTestVisible = true;
                _series.Add(new SeriesData { Name = _seriesName, Unit = _unit, Color = _lineColor, Brush = _lineBrush, DashStyle = _strokeDashArray });
                MouseMove += HandleMouseMove;
                MouseLeave += HandleMouseLeave;
                MouseDown += HandleMouseDown;
                MouseUp += HandleMouseUp;
                MouseWheel += HandleMouseWheel;
            }

            public object? GetProperty(string property) => property switch
            {
                "SeriesName" => _seriesName,
                "Unit" => _unit,
                "MinValue" => _minimum,
                "MaxValue" => _maximum,
                "TimeWindowSeconds" => _timeWindowSeconds,
                "ValueTickInterval" => _valueTickInterval,
                "TimeTickIntervalSeconds" => _timeTickIntervalSeconds,
                "LineColor" => _lineColor,
                "GridColor" => _gridColor,
                "AxisColor" => _axisColor,
                "PlotBackground" => _plotBackground,
                "SurfaceColor" => _surfaceColor,
                "BorderColor" => _borderColor,
                "StrokeThickness" => _strokeThickness,
                "StrokeDashArray" => _strokeDashArray,
                "XAxisMode" => _xAxisMode,
                "InteractionMode" => _interactionMode,
                "TimeFormat" => _timeFormat,
                "ValueFormat" => _valueFormat,
                "AutoScale" => _autoScale,
                "ShowLegend" => _showLegend,
                "LegendToggleEnabled" => _legendToggleEnabled,
                "ShowEmptyHint" => _showEmptyHint,
                "ShowMarkers" => _showMarkers,
                "ShowCurrentValue" => _showCurrentValue,
                "ZoomEnabled" => _zoomEnabled,
                "MaximumSamples" => _maximumSamples,
                "SeriesNames" => string.Join(";", _series.Select(series => series.Name)),
                "Value" or "CurrentValue" => DefaultSeries.Samples.Count == 0 ? null : (object)DefaultSeries.Samples[^1].Value,
                "ElapsedSeconds" => DefaultSeries.FirstSampleTimestamp is not { } firstSample || DefaultSeries.Samples.Count == 0
                    ? 0d : (DefaultSeries.Samples[^1].Timestamp - firstSample).TotalSeconds,
                "SampleCount" => DefaultSeries.Samples.Count,
                "ExportCsv" => ExportCsv(),
                "IsZoomed" => _isZoomed,
                _ => throw new System.InvalidOperationException($"TrendChart 不支持属性 {property}。"),
            };

            public void SetProperty(string property, object? value)
            {
                switch (property)
                {
                    case "SeriesName":
                        string seriesName = ReadText(value).Trim();
                        if (seriesName.Length is < 1 or > 128 || seriesName.Contains(';') || _series.Skip(1).Any(series => series.Name.Equals(seriesName, System.StringComparison.OrdinalIgnoreCase)))
                            throw new System.ArgumentException("默认曲线名称不能为空、最多 128 个字符、不可包含分号且不可与其他曲线重复。", nameof(value));
                        _seriesName = seriesName; DefaultSeries.Name = seriesName;
                        break;
                    case "Unit": _unit = ReadText(value); DefaultSeries.Unit = _unit; break;
                    case "MinValue": SetRange(ReadNumber(value), _maximum); break;
                    case "MaxValue": SetRange(_minimum, ReadNumber(value)); break;
                    case "TimeWindowSeconds":
                        int seconds = System.Convert.ToInt32(value, System.Globalization.CultureInfo.CurrentCulture);
                        if (seconds is < 1 or > 3600) throw new System.ArgumentOutOfRangeException(nameof(value), "时间窗口必须在 1 到 3600 秒之间。");
                        if (_timeTickIntervalSeconds > 0 && System.Math.Ceiling(seconds / (double)_timeTickIntervalSeconds) > 19)
                            throw new System.ArgumentOutOfRangeException(nameof(value), "当前时间刻度间隔过密，请增大间隔后再缩短或延长窗口。");
                        _timeWindowSeconds = seconds;
                        TrimSamples();
                        break;
                    case "ValueTickInterval":
                        double valueTickInterval = ReadNumber(value);
                        if (valueTickInterval < 0 || valueTickInterval > 0 && valueTickInterval < 1e-9 || valueTickInterval > 1e12)
                            throw new System.ArgumentOutOfRangeException(nameof(value), "数值轴刻度间隔必须为 0（自动）或在 1e-9 到 1e12 之间。");
                        if (valueTickInterval > 0 && System.Math.Ceiling((_maximum - _minimum) / valueTickInterval) > 19)
                            throw new System.ArgumentOutOfRangeException(nameof(value), "数值轴刻度过密，当前量程下最多显示 20 个主刻度。");
                        _valueTickInterval = valueTickInterval;
                        break;
                    case "TimeTickIntervalSeconds":
                        int timeTickInterval = System.Convert.ToInt32(value, System.Globalization.CultureInfo.CurrentCulture);
                        if (timeTickInterval is < 0 or > 3600) throw new System.ArgumentOutOfRangeException(nameof(value), "时间轴刻度间隔必须为 0（自动）或在 1 到 3600 秒之间。");
                        if (timeTickInterval > 0 && System.Math.Ceiling(_timeWindowSeconds / (double)timeTickInterval) > 19)
                            throw new System.ArgumentOutOfRangeException(nameof(value), "当前时间窗下时间刻度过密，最多显示 20 个主刻度。");
                        _timeTickIntervalSeconds = timeTickInterval;
                        break;
                    case "LineColor": _lineColor = SetBrush(value, out _lineBrush); DefaultSeries.Color = _lineColor; DefaultSeries.Brush = _lineBrush; break;
                    case "GridColor": _gridColor = SetBrush(value, out _gridBrush); break;
                    case "AxisColor": _axisColor = SetBrush(value, out _axisBrush); break;
                    case "PlotBackground": _plotBackground = SetBrush(value, out _plotBrush); break;
                    case "SurfaceColor": _surfaceColor = SetBrush(value, out _surfaceBrush); break;
                    case "BorderColor": _borderColor = SetBrush(value, out _borderBrush); break;
                    case "StrokeThickness":
                        double thickness = ReadNumber(value);
                        if (thickness is < 0.5 or > 12) throw new System.ArgumentOutOfRangeException(nameof(value), "线宽必须在 0.5 到 12 之间。");
                        _strokeThickness = thickness;
                        break;
                    case "StrokeDashArray":
                        string style = ReadText(value);
                        if (style is not ("solid" or "dash" or "dot")) throw new System.ArgumentException("线型只支持 solid、dash 或 dot。", nameof(value));
                        _strokeDashArray = style;
                        DefaultSeries.DashStyle = style;
                        break;
                    case "XAxisMode": SetChoice(value, new[] { "Time", "Index" }, out _xAxisMode, "横轴模式只支持 Time 或 Index。"); ResetZoom(); break;
                    case "InteractionMode":
                        SetChoice(value, new[] { "Cursor", "Zoom", "Measure" }, out _interactionMode, "交互模式只支持 Cursor、Zoom 或 Measure。");
                        _measureStartX = _measureStartY = _measureEndX = _measureEndY = null;
                        _dragStart = _dragCurrent = null;
                        break;
                    case "TimeFormat": _timeFormat = ValidateFormat(value, "HH:mm:ss.fff"); break;
                    case "ValueFormat": _valueFormat = ValidateFormat(value, "0.000"); break;
                    case "AutoScale": _autoScale = ReadBoolean(value); if (_autoScale) ResetZoom(); break;
                    case "ShowLegend": _showLegend = ReadBoolean(value); break;
                    case "LegendToggleEnabled": _legendToggleEnabled = ReadBoolean(value); break;
                    case "ShowEmptyHint": _showEmptyHint = ReadBoolean(value); break;
                    case "ShowMarkers": _showMarkers = ReadBoolean(value); break;
                    case "ShowCurrentValue": _showCurrentValue = ReadBoolean(value); break;
                    case "ZoomEnabled": _zoomEnabled = ReadBoolean(value); break;
                    case "MaximumSamples": _maximumSamples = ReadBoundedInteger(value, 1, 100000, "最大样点数必须在 1 到 100000 之间。"); TrimSamples(); break;
                    case "AddPoint": AddPoint(value); break;
                    case "AddHistory": AddHistory(value); break;
                    case "AddSeries": AddSeries(value); break;
                    case "AddSeriesPoint": AddSeriesPoint(value); break;
                    case "AddSeriesPoints": AddSeriesPoints(value); break;
                    case "AddSeriesHistory": AddSeriesHistory(value); break;
                    case "SetSeriesVisible": SetSeriesVisible(value); break;
                    case "SetSeriesStyle": SetSeriesStyle(value); break;
                    case "ImportCsv": ImportCsv(value); break;
                    case "FitToData": if (ReadBoolean(value)) FitToData(); break;
                    case "ClearPoints": if (ReadBoolean(value)) ClearPoints(); break;
                    case "Value" or "CurrentValue" or "ElapsedSeconds" or "SampleCount" or "SeriesNames" or "ExportCsv" or "IsZoomed": throw new System.InvalidOperationException($"TrendChart 属性 {property} 是只读属性。");
                    default: throw new System.InvalidOperationException($"TrendChart 不支持设置属性 {property}。");
                }
                InvalidateVisual();
            }

            public void SetRange(double minimum, double maximum)
            {
                if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum || !double.IsFinite(maximum - minimum))
                    throw new System.ArgumentOutOfRangeException(nameof(minimum), "图表最大值必须大于最小值，且坐标范围及跨度必须是有限数值。");
                if (_valueTickInterval > 0 && System.Math.Ceiling((maximum - minimum) / _valueTickInterval) > 19)
                    throw new System.ArgumentOutOfRangeException(nameof(minimum), "当前数值轴刻度间隔过密，请增大间隔后再扩大量程。");
                _minimum = minimum;
                _maximum = maximum;
            }

            private SeriesData DefaultSeries => _series[0];

            private void AddPoint(object? value) => AddSample(DefaultSeries, System.DateTimeOffset.Now, ReadNumber(value));

            private void AddHistory(object? value)
            {
                if (value is not System.Collections.IEnumerable values || value is string)
                    throw new System.ArgumentException("AddHistory 需要 [查询结果, 时间列名, 数值列名] 数组。", nameof(value));
                object?[] items = values.Cast<object?>().ToArray();
                if (items.Length != 3 || items[0] is not System.Data.DataTable table)
                    throw new System.ArgumentException("AddHistory 需要查询结果及两个列名。", nameof(value));
                AddTableHistory(DefaultSeries, table, ReadText(items[1]), ReadText(items[2]));
            }

            private void AddSeries(object? value)
            {
                object?[] items = ReadArray(value, 3, "AddSeries 需要 [名称, 颜色, 单位] 数组。");
                string name = ReadText(items[0]).Trim();
                if (name.Length is < 1 or > 128 || name.Contains(';') || _series.Any(series => series.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase)))
                    throw new System.ArgumentException("曲线名称不能为空、最多 128 个字符、不可包含分号且不可重复。", nameof(value));
                if (_series.Count >= 16) throw new System.ArgumentOutOfRangeException(nameof(value), "单个趋势图最多支持 16 条曲线。");
                string color = ReadText(items[1]);
                System.Windows.Media.Brush brush = CreateFrozenBrush(color);
                string unit = ReadText(items[2]);
                if (unit.Length > 32) throw new System.ArgumentOutOfRangeException(nameof(value), "曲线单位最多 32 个字符。");
                string[] dashStyles = { "solid", "dash", "dot" };
                string dash = dashStyles[_series.Count % dashStyles.Length];
                _series.Add(new SeriesData { Name = name, Unit = unit, Color = color, Brush = brush, DashStyle = dash });
            }

            private void AddSeriesPoint(object? value)
            {
                object?[] items = ReadArray(value, 2, "AddSeriesPoint 需要 [曲线名称, 数值] 数组。");
                AddSample(GetSeries(ReadText(items[0])), System.DateTimeOffset.Now, ReadNumber(items[1]));
            }

            private void AddSeriesPoints(object? value)
            {
                if (value is not System.Collections.IEnumerable values || value is string)
                    throw new System.ArgumentException("AddSeriesPoints 需要 [[曲线名称, 数值], ...] 数组。", nameof(value));
                var staged = new System.Collections.Generic.List<(SeriesData Series, double Value)>();
                var names = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                foreach (object? item in values)
                {
                    object?[] pair = ReadArray(item, 2, "每个同步样点必须是 [曲线名称, 数值] 数组。");
                    string name = ReadText(pair[0]);
                    SeriesData series = GetSeries(name);
                    if (!names.Add(series.Name)) throw new System.ArgumentException($"同步样点中曲线重复：{series.Name}", nameof(value));
                    staged.Add((series, ReadNumber(pair[1])));
                }
                if (staged.Count == 0) throw new System.ArgumentException("AddSeriesPoints 至少需要一个曲线样点。", nameof(value));
                System.DateTimeOffset timestamp = System.DateTimeOffset.Now;
                if (staged.Any(item => item.Series.Samples.Count > 0 && timestamp < item.Series.Samples[^1].Timestamp))
                    throw new System.ArgumentOutOfRangeException(nameof(value), "同步样点时间戳不能早于任一曲线的最后样点。");
                foreach (var item in staged) AddSample(item.Series, timestamp, item.Value);
            }

            private void AddSeriesHistory(object? value)
            {
                object?[] items = ReadArray(value, 4, "AddSeriesHistory 需要 [曲线名称, 查询结果, 时间列名, 数值列名] 数组。");
                if (items[1] is not System.Data.DataTable table) throw new System.ArgumentException("历史查询结果必须是 DataTable。", nameof(value));
                AddTableHistory(GetSeries(ReadText(items[0])), table, ReadText(items[2]), ReadText(items[3]));
            }

            private void AddTableHistory(SeriesData series, System.Data.DataTable table, string timestampColumn, string valueColumn)
            {
                if (!table.Columns.Contains(timestampColumn) || !table.Columns.Contains(valueColumn))
                    throw new System.ArgumentException("历史查询结果缺少时间列或数值列。");
                var staged = new System.Collections.Generic.List<(System.DateTimeOffset Timestamp, double Value)>();
                foreach (System.Data.DataRow row in table.Rows)
                {
                    string timestampText = System.Convert.ToString(row[timestampColumn], System.Globalization.CultureInfo.InvariantCulture)
                        ?? throw new System.ArgumentException("历史样点时间戳不能为空。");
                    System.DateTimeOffset timestamp = System.DateTimeOffset.Parse(timestampText, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal);
                    staged.Add((timestamp, ReadNumber(row[valueColumn])));
                }
                if (staged.Zip(staged.Skip(1), (first, next) => next.Timestamp < first.Timestamp).Any(outOfOrder => outOfOrder))
                    throw new System.ArgumentException("历史样点时间戳必须按升序排列。", nameof(table));
                foreach (var sample in staged) AddSample(series, sample.Timestamp, sample.Value);
            }

            private void SetSeriesVisible(object? value)
            {
                object?[] items = ReadArray(value, 2, "SetSeriesVisible 需要 [曲线名称, 是否显示] 数组。");
                GetSeries(ReadText(items[0])).IsVisible = ReadBoolean(items[1]);
            }

            private void SetSeriesStyle(object? value)
            {
                object?[] items = ReadArray(value, 3, "SetSeriesStyle 需要 [曲线名称, 颜色, 线型] 数组。");
                SeriesData series = GetSeries(ReadText(items[0]));
                string style = ReadText(items[2]);
                if (style is not ("solid" or "dash" or "dot")) throw new System.ArgumentException("线型只支持 solid、dash 或 dot。", nameof(value));
                series.Color = SetBrush(items[1], out System.Windows.Media.Brush brush);
                series.Brush = brush;
                series.DashStyle = style;
                if (ReferenceEquals(series, DefaultSeries))
                {
                    _lineColor = series.Color;
                    _lineBrush = series.Brush;
                    _strokeDashArray = style;
                }
            }

            private void AddSample(SeriesData series, System.DateTimeOffset timestamp, double number)
            {
                if (series.Samples.Count > 0 && timestamp < series.Samples[^1].Timestamp)
                    throw new System.ArgumentOutOfRangeException(nameof(timestamp), "同一曲线样点必须按时间升序添加。");
                series.FirstSampleTimestamp ??= timestamp;
                long nextIndex = series.Samples.Count == 0 ? 0 : series.Samples[^1].Index + 1;
                series.Samples.Add(new Sample(timestamp, number, nextIndex));
                TrimSamples();
            }

            private void ClearPoints()
            {
                foreach (SeriesData series in _series)
                {
                    series.Samples.Clear();
                    series.FirstSampleTimestamp = null;
                }
                _hoveredSample = null;
                _hoveredSeries = null;
                _hoverPosition = _cursorPosition = null;
                _measureStartX = _measureStartY = _measureEndX = _measureEndY = null;
                ResetZoom();
            }

            private void TrimSamples()
            {
                foreach (SeriesData series in _series)
                    if (series.Samples.Count > _maximumSamples) series.Samples.RemoveRange(0, series.Samples.Count - _maximumSamples);
                if (_hoveredSample is not null && !_series.Any(series => series.Samples.Contains(_hoveredSample)))
                {
                    _hoveredSample = null;
                    _hoveredSeries = null;
                    _hoverPosition = null;
                }
            }

            private static object?[] ReadArray(object? value, int expectedLength, string message)
            {
                if (value is not System.Collections.IEnumerable values || value is string)
                    throw new System.ArgumentException(message, nameof(value));
                object?[] items = values.Cast<object?>().ToArray();
                if (items.Length != expectedLength) throw new System.ArgumentException(message, nameof(value));
                return items;
            }

            private SeriesData GetSeries(string name) => _series.FirstOrDefault(series => series.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                ?? throw new System.ArgumentException($"未找到曲线：{name}", nameof(name));

            private Sample? FindNearestSample(SeriesData series, double targetX)
            {
                int low = 0;
                int high = series.Samples.Count;
                while (low < high)
                {
                    int middle = low + (high - low) / 2;
                    if (GetSampleX(series.Samples[middle]) < targetX) low = middle + 1;
                    else high = middle;
                }
                if (low == 0) return series.Samples[0];
                if (low == series.Samples.Count) return series.Samples[^1];
                Sample before = series.Samples[low - 1];
                Sample after = series.Samples[low];
                return targetX - GetSampleX(before) <= GetSampleX(after) - targetX ? before : after;
            }

            private static int ReadBoundedInteger(object? value, int minimum, int maximum, string message)
            {
                int result = System.Convert.ToInt32(value, System.Globalization.CultureInfo.CurrentCulture);
                return result >= minimum && result <= maximum ? result : throw new System.ArgumentOutOfRangeException(nameof(value), message);
            }

            private static bool ReadBoolean(object? value) => value switch
            {
                bool boolean => boolean,
                string text when bool.TryParse(text, out bool parsed) => parsed,
                _ => System.Convert.ToBoolean(value, System.Globalization.CultureInfo.CurrentCulture),
            };

            private static void SetChoice(object? value, string[] choices, out string target, string message)
            {
                string choice = ReadText(value);
                if (!choices.Contains(choice, System.StringComparer.OrdinalIgnoreCase)) throw new System.ArgumentException(message, nameof(value));
                target = choices.First(candidate => candidate.Equals(choice, System.StringComparison.OrdinalIgnoreCase));
            }

            private static string ValidateFormat(object? value, string fallback)
            {
                string format = ReadText(value).Trim();
                if (format.Length == 0) return fallback;
                if (format.Length > 64) throw new System.ArgumentOutOfRangeException(nameof(value), "格式字符串最多 64 个字符。");
                try
                {
                    _ = System.DateTimeOffset.UnixEpoch.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
                    _ = 1.25.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
                }
                catch (System.FormatException exception)
                {
                    throw new System.ArgumentException("无效的日期或数值格式字符串。", nameof(value), exception);
                }
                return format;
            }

            private string ExportCsv()
            {
                var builder = new System.Text.StringBuilder("Series,Timestamp,Index,Value\r\n");
                foreach (SeriesData series in _series)
                    foreach (Sample sample in series.Samples)
                    {
                        string escapedName = series.Name.Contains(',') || series.Name.Contains('"') || series.Name.Contains('\n') || series.Name.Contains('\r')
                            ? "\"" + series.Name.Replace("\"", "\"\"") + "\"" : series.Name;
                        builder.Append(escapedName).Append(',')
                            .Append(sample.Timestamp.ToString("O", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                            .Append(sample.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                            .Append(sample.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append("\r\n");
                    }
                return builder.ToString();
            }

            private void ImportCsv(object? value)
            {
                if (value is not string csv || csv.Length > 10_000_000) throw new System.ArgumentException("ImportCsv 需要不超过 10 MB 的 CSV 文本。", nameof(value));
                System.Collections.Generic.List<string[]> records = ParseCsvRecords(csv);
                if (records.Count == 0 || records[0].Length != 4 || !records[0][0].Equals("Series", System.StringComparison.OrdinalIgnoreCase)
                    || !records[0][1].Equals("Timestamp", System.StringComparison.OrdinalIgnoreCase) || !records[0][2].Equals("Index", System.StringComparison.OrdinalIgnoreCase)
                    || !records[0][3].Equals("Value", System.StringComparison.OrdinalIgnoreCase))
                    throw new System.ArgumentException("CSV 首行必须是 Series,Timestamp,Index,Value。", nameof(value));
                var parsed = new System.Collections.Generic.List<(string Name, System.DateTimeOffset Timestamp, long Index, double Value)>();
                foreach (string[] columns in records.Skip(1))
                {
                    if (columns.Length != 4 || !System.DateTimeOffset.TryParse(columns[1], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out System.DateTimeOffset timestamp)
                        || !long.TryParse(columns[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long sampleIndex) || sampleIndex < 0
                        || !double.TryParse(columns[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sampleValue)
                        || !double.IsFinite(sampleValue) || columns[0].Length is < 1 or > 128)
                        throw new System.ArgumentException("CSV 样点格式无效；时间戳须为 ISO-8601，数值须为有限数字。", nameof(value));
                    parsed.Add((columns[0], timestamp, sampleIndex, sampleValue));
                }
                var staged = parsed.GroupBy(sample => sample.Name, System.StringComparer.OrdinalIgnoreCase)
                    .Select(group => (Name: group.Key, Samples: group.ToArray())).ToArray();
                if (staged.Length > 16 || staged.Any(group => group.Samples.Length > _maximumSamples))
                    throw new System.ArgumentOutOfRangeException(nameof(value), "CSV 数据超出曲线数或每条曲线样点上限。");
                if (staged.Any(group => group.Samples.Zip(group.Samples.Skip(1), (first, next) =>
                    next.Timestamp < first.Timestamp || next.Index <= first.Index).Any()))
                    throw new System.ArgumentException("CSV 每条曲线的时间戳必须升序且索引必须严格递增。", nameof(value));
                foreach (var group in staged)
                {
                    SeriesData series = _series.FirstOrDefault(candidate => candidate.Name.Equals(group.Name, System.StringComparison.OrdinalIgnoreCase))
                        ?? throw new System.ArgumentException($"CSV 曲线尚未创建：{group.Name}", nameof(value));
                    if (series.Samples.Count > 0) throw new System.InvalidOperationException("导入前请先清空目标曲线，避免重复或时间倒序。");
                }
                foreach (var group in staged)
                {
                    SeriesData series = GetSeries(group.Name);
                    if (group.Samples.Length > 0) series.FirstSampleTimestamp = group.Samples[0].Timestamp;
                    foreach (var sample in group.Samples)
                        series.Samples.Add(new Sample(sample.Timestamp, sample.Value, sample.Index));
                }
            }

            private static System.Collections.Generic.List<string[]> ParseCsvRecords(string csv)
            {
                var records = new System.Collections.Generic.List<string[]>();
                var row = new System.Collections.Generic.List<string>();
                var field = new System.Text.StringBuilder();
                bool quoted = false;
                for (int index = 0; index < csv.Length; index++)
                {
                    char character = csv[index];
                    if (quoted)
                    {
                        if (character == '"' && index + 1 < csv.Length && csv[index + 1] == '"') { field.Append('"'); index++; }
                        else if (character == '"') quoted = false;
                        else field.Append(character);
                    }
                    else if (character == '"' && field.Length == 0) quoted = true;
                    else if (character == ',') { row.Add(field.ToString()); field.Clear(); }
                    else if (character is '\r' or '\n')
                    {
                        if (character == '\r' && index + 1 < csv.Length && csv[index + 1] == '\n') index++;
                        row.Add(field.ToString()); field.Clear();
                        if (row.Any(item => item.Length > 0) || records.Count == 0) records.Add(row.ToArray());
                        row.Clear();
                    }
                    else field.Append(character);
                }
                if (quoted) throw new System.ArgumentException("CSV 包含未闭合的引号。", nameof(csv));
                if (field.Length > 0 || row.Count > 0)
                {
                    row.Add(field.ToString());
                    records.Add(row.ToArray());
                }
                return records;
            }

            private void FitToData()
            {
                Sample[] samples = _series.Where(series => series.IsVisible).SelectMany(series => series.Samples).ToArray();
                if (samples.Length == 0) { ResetZoom(); return; }
                double minimumX = samples.Min(GetSampleX);
                double maximumX = samples.Max(GetSampleX);
                double xPadding = maximumX > minimumX ? (maximumX - minimumX) * 0.02 : _timeWindowSeconds / 2d;
                double minimumY = samples.Min(sample => sample.Value);
                double maximumY = samples.Max(sample => sample.Value);
                double yPadding = Math.Max((maximumY - minimumY) * 0.05, Math.Max(Math.Abs(maximumY), 1) * 0.005);
                double paddedMinimumY = minimumY - yPadding;
                double paddedMaximumY = maximumY + yPadding;
                if (!double.IsFinite(paddedMinimumY) || !double.IsFinite(paddedMaximumY) || paddedMaximumY <= paddedMinimumY)
                    throw new System.InvalidOperationException("无法为当前曲线数据计算有限的纵轴范围。");
                _viewXMinimum = minimumX - xPadding;
                _viewXMaximum = maximumX + xPadding;
                _viewYMinimum = paddedMinimumY;
                _viewYMaximum = paddedMaximumY;
                _isZoomed = true;
            }

            private void ResetZoom()
            {
                _isZoomed = false;
                _viewXMinimum = _viewXMaximum = _viewYMinimum = _viewYMaximum = null;
                _measureStartX = _measureStartY = _measureEndX = _measureEndY = null;
            }

            private static double ReadNumber(object? value)
            {
                double number = System.Convert.ToDouble(value, System.Globalization.CultureInfo.CurrentCulture);
                if (!double.IsFinite(number)) throw new System.ArgumentOutOfRangeException(nameof(value), "图表数值必须是有限数字。");
                return number;
            }

            private static string ReadText(object? value) => System.Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;

            private static string SetBrush(object? value, out System.Windows.Media.Brush brush)
            {
                string color = ReadText(value);
                brush = CreateFrozenBrush(color);
                return color;
            }

            private static System.Windows.Media.Brush CreateFrozenBrush(string color)
            {
                if (new System.Windows.Media.BrushConverter().ConvertFromString(color) is not System.Windows.Media.Brush brush)
                    throw new System.ArgumentException($"无效的图表颜色：{color}", nameof(color));
                if (brush.CanFreeze) brush.Freeze();
                return brush;
            }

            private static double GetSampleX(Sample sample, string mode) => mode == "Index" ? sample.Index : (sample.Timestamp.UtcDateTime.Ticks - System.DateTime.UnixEpoch.Ticks) / (double)System.TimeSpan.TicksPerSecond;

            private double GetSampleX(Sample sample) => GetSampleX(sample, _xAxisMode);

            private (double Minimum, double Maximum) GetVisibleXRange()
            {
                if (_isZoomed && _viewXMinimum is { } zoomMinimum && _viewXMaximum is { } zoomMaximum)
                    return (zoomMinimum, zoomMaximum);
                Sample? latest = _series.Where(series => series.IsVisible && series.Samples.Count > 0)
                    .Select(series => series.Samples[^1]).MaxBy(sample => GetSampleX(sample));
                if (latest is null) return (0, _timeWindowSeconds);
                double maximum = GetSampleX(latest);
                return (maximum - _timeWindowSeconds, maximum);
            }

            private (double Minimum, double Maximum) GetVisibleYRange((double Minimum, double Maximum) xRange)
            {
                if (_isZoomed && _viewYMinimum is { } zoomMinimum && _viewYMaximum is { } zoomMaximum)
                    return (zoomMinimum, zoomMaximum);
                if (!_autoScale) return (_minimum, _maximum);
                double[] values = _series.Where(series => series.IsVisible).SelectMany(series => series.Samples)
                    .Where(sample => GetSampleX(sample) >= xRange.Minimum && GetSampleX(sample) <= xRange.Maximum)
                    .Select(sample => sample.Value).ToArray();
                if (values.Length == 0) return (_minimum, _maximum);
                double minimum = values.Min();
                double maximum = values.Max();
                double span = maximum - minimum;
                if (!double.IsFinite(span)) return (_minimum, _maximum);
                double padding = Math.Max(span * 0.05, Math.Max(Math.Abs(maximum), 1) * 0.005);
                double paddedMinimum = minimum - padding;
                double paddedMaximum = maximum + padding;
                return double.IsFinite(paddedMinimum) && double.IsFinite(paddedMaximum) && paddedMaximum > paddedMinimum
                    ? (paddedMinimum, paddedMaximum)
                    : (_minimum, _maximum);
            }

            private double MapX(double value, System.Windows.Rect plot, (double Minimum, double Maximum) range) =>
                plot.Left + Math.Clamp((value - range.Minimum) / Math.Max(range.Maximum - range.Minimum, double.Epsilon), 0, 1) * plot.Width;

            private double MapY(double value, System.Windows.Rect plot, (double Minimum, double Maximum) range) =>
                plot.Bottom - Math.Clamp((value - range.Minimum) / Math.Max(range.Maximum - range.Minimum, double.Epsilon), 0, 1) * plot.Height;

            private string FormatX(double value)
            {
                if (_xAxisMode == "Index") return value.ToString(_valueFormat, System.Globalization.CultureInfo.CurrentCulture);
                double minimumTicks = System.DateTime.MinValue.Ticks - (double)System.DateTime.UnixEpoch.Ticks;
                double maximumTicks = System.DateTime.MaxValue.Ticks - (double)System.DateTime.UnixEpoch.Ticks;
                long ticks = (long)Math.Clamp(Math.Round(value * System.TimeSpan.TicksPerSecond), minimumTicks, maximumTicks);
                return System.DateTimeOffset.UnixEpoch.AddTicks(ticks).ToLocalTime().ToString(_timeFormat, System.Globalization.CultureInfo.CurrentCulture);
            }

            private System.Collections.Generic.List<AxisTick> CreateValueAxisTicks(double minimum, double maximum)
            {
                double targetStep = (maximum - minimum) / 4;
                double magnitude = Math.Pow(10, Math.Floor(Math.Log10(targetStep)));
                double normalized = targetStep / magnitude;
                double automaticStep = (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 2.5 ? 2.5 : normalized <= 5 ? 5 : 10) * magnitude;
                double step = _valueTickInterval > 0 ? _valueTickInterval : automaticStep;
                int decimalPlaces = System.Math.Min(15, System.Math.Max(GetDecimalPlaces(step), System.Math.Max(GetDecimalPlaces(minimum), GetDecimalPlaces(maximum))));
                double first = _valueTickInterval > 0 ? minimum : Math.Ceiling(minimum / step - 1e-10) * step;
                var ticks = new System.Collections.Generic.List<AxisTick>();
                for (double value = first; value <= maximum + step * 1e-9 && ticks.Count < 20; value += step)
                {
                    double roundedValue = Math.Round(value, decimalPlaces, System.MidpointRounding.AwayFromZero);
                    string format = decimalPlaces == 0 ? "0" : "0." + new string('#', decimalPlaces);
                    ticks.Add(new AxisTick(roundedValue, roundedValue.ToString(format, System.Globalization.CultureInfo.CurrentCulture)));
                }
                if (_valueTickInterval > 0 && ticks.Count < 20 && (ticks.Count == 0 || ticks[^1].Value < maximum - step * 1e-9))
                {
                    string format = decimalPlaces == 0 ? "0" : "0." + new string('#', decimalPlaces);
                    double roundedMaximum = Math.Round(maximum, decimalPlaces, System.MidpointRounding.AwayFromZero);
                    ticks.Add(new AxisTick(roundedMaximum, roundedMaximum.ToString(format, System.Globalization.CultureInfo.CurrentCulture)));
                }
                return ticks;
            }

            private static int GetDecimalPlaces(double value)
            {
                string text = value.ToString("0.################", System.Globalization.CultureInfo.InvariantCulture);
                int decimalPoint = text.IndexOf('.');
                return decimalPoint < 0 ? 0 : text.Length - decimalPoint - 1;
            }

            private System.Collections.Generic.List<AxisTick> CreateXAxisTicks((double Minimum, double Maximum) range)
            {
                double span = range.Maximum - range.Minimum;
                int interval = _timeTickIntervalSeconds;
                int tickCount = interval == 0 ? 4 : Math.Min(19, Math.Max(1, (int)Math.Ceiling(span / interval)));
                var ticks = new System.Collections.Generic.List<AxisTick>();
                if (interval == 0)
                {
                    for (int index = 0; index <= tickCount; index++)
                    {
                        double value = range.Minimum + span * index / tickCount;
                        ticks.Add(new AxisTick(value, FormatX(value)));
                    }
                    return ticks;
                }
                double first = Math.Ceiling(range.Minimum / interval) * interval;
                for (double value = first; value < range.Maximum && ticks.Count < 19; value += interval)
                    ticks.Add(new AxisTick(value, FormatX(value)));
                if (ticks.Count == 0 || ticks[^1].Value < range.Maximum)
                    ticks.Add(new AxisTick(range.Maximum, FormatX(range.Maximum)));
                return ticks;
            }

            private System.Windows.Rect GetPlotRect(double width, double height, System.Collections.Generic.IReadOnlyList<AxisTick> ticks)
            {
                double labelWidth = ticks.Count == 0 ? 0 : ticks.Max(tick => CreateText(tick.Label, 10, _axisBrush).Width);
                double left = Math.Max(48, labelWidth + 18);
                double top = _showLegend ? 88 : 72;
                return new System.Windows.Rect(left, top, Math.Max(1, width - left - 18), Math.Max(1, height - top - 50));
            }

            protected override void OnRender(System.Windows.Media.DrawingContext drawingContext)
            {
                base.OnRender(drawingContext);
                double width = ActualWidth;
                double height = ActualHeight;
                if (width < 1 || height < 1) return;
                var bounds = new System.Windows.Rect(0, 0, width, height);
                drawingContext.DrawRoundedRectangle(_surfaceBrush, new System.Windows.Media.Pen(_borderBrush, 1), bounds, 9, 9);
                DrawText(drawingContext, _seriesName, new System.Windows.Point(18, 14), 17, _axisBrush, System.Windows.FontWeights.SemiBold);
                SeriesData? latestSeries = _series.Where(series => series.IsVisible && series.Samples.Count > 0).MaxBy(series => GetSampleX(series.Samples[^1]));
                string latestText = latestSeries is null ? "等待采样" : latestSeries.Samples[^1].Value.ToString(_valueFormat, System.Globalization.CultureInfo.CurrentCulture) + (string.IsNullOrEmpty(latestSeries.Unit) ? "" : " " + latestSeries.Unit);
                if (_showCurrentValue)
                {
                    System.Windows.Media.FormattedText latestLabel = CreateText(latestText, 15, latestSeries?.Brush ?? _lineBrush, System.Windows.FontWeights.SemiBold);
                    drawingContext.DrawText(latestLabel, new System.Windows.Point(Math.Max(18, width - latestLabel.Width - 18), 15));
                }
                DrawText(drawingContext, $"{(_xAxisMode == "Time" ? "时间" : "点数")}  ·  {_timeWindowSeconds} {_xAxisMode switch { "Time" => "秒", _ => "点" }}  ·  单击游标；双击重置滚动视图", new System.Windows.Point(20, 40), 10, _axisBrush);
                _legendHitRegions.Clear();

                var xRange = GetVisibleXRange();
                var yRange = GetVisibleYRange(xRange);
                System.Collections.Generic.List<AxisTick> valueTicks = CreateValueAxisTicks(yRange.Minimum, yRange.Maximum);
                System.Collections.Generic.List<AxisTick> xTicks = CreateXAxisTicks(xRange);
                System.Windows.Rect plot = GetPlotRect(width, height, valueTicks);
                drawingContext.DrawRoundedRectangle(_plotBrush, new System.Windows.Media.Pen(_borderBrush, 1), plot, 3, 3);
                var gridPen = new System.Windows.Media.Pen(_gridBrush, 1);
                var axisPen = new System.Windows.Media.Pen(_axisBrush, 1.2);
                foreach (AxisTick tick in valueTicks)
                {
                    double y = MapY(tick.Value, plot, yRange);
                    drawingContext.DrawLine(gridPen, new System.Windows.Point(plot.Left, y), new System.Windows.Point(plot.Right, y));
                    System.Windows.Media.FormattedText label = CreateText(tick.Label, 10, _axisBrush);
                    drawingContext.DrawText(label, new System.Windows.Point(plot.Left - label.Width - 10, y - label.Height / 2));
                    drawingContext.DrawLine(axisPen, new System.Windows.Point(plot.Left - 5, y), new System.Windows.Point(plot.Left, y));
                }
                foreach (AxisTick tick in xTicks)
                {
                    double x = MapX(tick.Value, plot, xRange);
                    drawingContext.DrawLine(gridPen, new System.Windows.Point(x, plot.Top), new System.Windows.Point(x, plot.Bottom));
                    drawingContext.DrawLine(axisPen, new System.Windows.Point(x, plot.Bottom), new System.Windows.Point(x, plot.Bottom + 5));
                    System.Windows.Media.FormattedText label = CreateText(tick.Label, 9, _axisBrush);
                    drawingContext.DrawText(label, new System.Windows.Point(Math.Clamp(x - label.Width / 2, plot.Left, Math.Max(plot.Left, plot.Right - label.Width)), plot.Bottom + 5));
                }
                drawingContext.DrawLine(axisPen, new System.Windows.Point(plot.Left, plot.Top), new System.Windows.Point(plot.Left, plot.Bottom));
                drawingContext.DrawLine(axisPen, new System.Windows.Point(plot.Left, plot.Bottom), new System.Windows.Point(plot.Right, plot.Bottom));
                if (_series.Any(series => series.IsVisible && series.Samples.Count > 0))
                {
                    foreach (SeriesData series in _series.Where(series => series.IsVisible)) DrawSamples(drawingContext, series, plot, xRange, yRange);
                    if (_hoveredSample is not null && _hoveredSeries is not null && _cursorPosition is not null)
                    {
                        double x = MapX(GetSampleX(_hoveredSample), plot, xRange);
                        double y = MapY(_hoveredSample.Value, plot, yRange);
                        var crosshair = new System.Windows.Media.Pen(_axisBrush, 1) { DashStyle = System.Windows.Media.DashStyles.Dash };
                        drawingContext.DrawLine(crosshair, new System.Windows.Point(x, plot.Top), new System.Windows.Point(x, plot.Bottom));
                        drawingContext.DrawLine(crosshair, new System.Windows.Point(plot.Left, y), new System.Windows.Point(plot.Right, y));
                        drawingContext.DrawEllipse(_hoveredSeries.Brush, new System.Windows.Media.Pen(_surfaceBrush, 2), new System.Windows.Point(x, y), 5, 5);
                        DrawHoverReadout(drawingContext, width, height);
                    }
                }
                else if (_showEmptyHint) DrawText(drawingContext, "点击“单步采样”或“开始采集”生成曲线样点", new System.Windows.Point(plot.Left + 18, plot.Top + 18), 12, _axisBrush);
                if (_showLegend) DrawLegend(drawingContext, plot);
                DrawMeasurement(drawingContext, plot, xRange, yRange);
                if (_dragStart is { } dragStart && _dragCurrent is { } dragCurrent && _interactionMode == "Zoom")
                {
                    var selection = new System.Windows.Rect(dragStart, dragCurrent);
                    drawingContext.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(36, 0, 120, 212)),
                        new System.Windows.Media.Pen(_axisBrush, 1) { DashStyle = System.Windows.Media.DashStyles.Dash }, selection);
                }
            }

            private void DrawLegend(System.Windows.Media.DrawingContext drawingContext, System.Windows.Rect plot)
            {
                if (_series.Count == 0) return;
                const double rowHeight = 18;
                int rowsPerColumn = Math.Max(1, (int)Math.Floor((plot.Height - 20) / rowHeight));
                int columns = (int)Math.Ceiling(_series.Count / (double)rowsPerColumn);
                double[] columnWidths = new double[columns];
                for (int index = 0; index < _series.Count; index++)
                {
                    int column = index / rowsPerColumn;
                    columnWidths[column] = Math.Max(columnWidths[column], CreateText(_series[index].Name, 10, _axisBrush).Width + 34);
                }
                double panelWidth = columnWidths.Sum() + 18 + (columns - 1) * 8;
                double rowCount = Math.Min(_series.Count, rowsPerColumn);
                double panelHeight = rowCount * rowHeight + 14;
                double left = Math.Max(plot.Left + 4, plot.Right - panelWidth - 10);
                double top = Math.Min(plot.Top + 10, Math.Max(plot.Top + 4, plot.Bottom - panelHeight - 4));
                var panel = new System.Windows.Rect(left, top, panelWidth, panelHeight);
                var panelBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(238, 255, 255, 255));
                panelBrush.Freeze();
                drawingContext.DrawRoundedRectangle(panelBrush, new System.Windows.Media.Pen(_borderBrush, 1), panel, 4, 4);
                double[] columnOffsets = new double[columns];
                for (int column = 1; column < columns; column++) columnOffsets[column] = columnOffsets[column - 1] + columnWidths[column - 1] + 8;
                for (int index = 0; index < _series.Count; index++)
                {
                    SeriesData series = _series[index];
                    int column = index / rowsPerColumn;
                    int row = index % rowsPerColumn;
                    double x = left + 9 + columnOffsets[column];
                    double y = top + 7 + row * rowHeight;
                    var hitBounds = new System.Windows.Rect(x - 4, y - 2, columnWidths[column], rowHeight);
                    _legendHitRegions.Add((hitBounds, series));
                    System.Windows.Media.Brush labelBrush = series.IsVisible ? _axisBrush : _borderBrush;
                    System.Windows.Media.FormattedText label = CreateText(series.Name, 10, labelBrush);
                    var pen = new System.Windows.Media.Pen(series.Brush, 2.5)
                    {
                        DashStyle = series.DashStyle switch
                        {
                            "dash" => System.Windows.Media.DashStyles.Dash,
                            "dot" => System.Windows.Media.DashStyles.Dot,
                            _ => System.Windows.Media.DashStyles.Solid,
                        },
                    };
                    drawingContext.PushOpacity(series.IsVisible ? 1 : 0.35);
                    drawingContext.DrawLine(pen, new System.Windows.Point(x, y + 7), new System.Windows.Point(x + 20, y + 7));
                    drawingContext.DrawText(label, new System.Windows.Point(x + 25, y));
                    drawingContext.Pop();
                }
            }

            private void DrawSamples(System.Windows.Media.DrawingContext drawingContext, SeriesData series, System.Windows.Rect plot,
                (double Minimum, double Maximum) xRange, (double Minimum, double Maximum) yRange)
            {
                var geometry = new System.Windows.Media.StreamGeometry();
                bool begun = false;
                using (System.Windows.Media.StreamGeometryContext context = geometry.Open())
                {
                    foreach (Sample sample in series.Samples)
                    {
                        double sampleX = GetSampleX(sample);
                        if (sampleX < xRange.Minimum || sampleX > xRange.Maximum) continue;
                        var point = new System.Windows.Point(MapX(sampleX, plot, xRange), MapY(sample.Value, plot, yRange));
                        if (!begun) { context.BeginFigure(point, false, false); begun = true; }
                        else context.LineTo(point, true, false);
                    }
                }
                if (geometry.CanFreeze) geometry.Freeze();
                var pen = new System.Windows.Media.Pen(series.Brush, _strokeThickness)
                {
                    LineJoin = System.Windows.Media.PenLineJoin.Round,
                    StartLineCap = System.Windows.Media.PenLineCap.Round,
                    EndLineCap = System.Windows.Media.PenLineCap.Round,
                    DashStyle = series.DashStyle switch
                    {
                        "dash" => System.Windows.Media.DashStyles.Dash,
                        "dot" => System.Windows.Media.DashStyles.Dot,
                        _ => System.Windows.Media.DashStyles.Solid,
                    },
                };
                drawingContext.PushClip(new System.Windows.Media.RectangleGeometry(plot));
                drawingContext.DrawGeometry(null, pen, geometry);
                if (_showMarkers)
                    foreach (Sample sample in series.Samples)
                    {
                        double sampleX = GetSampleX(sample);
                        if (sampleX < xRange.Minimum || sampleX > xRange.Maximum) continue;
                        drawingContext.DrawEllipse(series.Brush, null, new System.Windows.Point(MapX(sampleX, plot, xRange), MapY(sample.Value, plot, yRange)), 2.2, 2.2);
                    }
                drawingContext.Pop();
            }

            private void HandleMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
            {
                System.Windows.Point position = e.GetPosition(this);
                if (_isPanning && _panOrigin is { } origin && _panXRange is { } originalX && _panYRange is { } originalY)
                {
                    System.Windows.Rect panPlot = GetPlotRect(ActualWidth, ActualHeight, CreateValueAxisTicks(originalY.Minimum, originalY.Maximum));
                    double dx = (origin.X - position.X) / Math.Max(1, panPlot.Width) * (originalX.Maximum - originalX.Minimum);
                    double dy = (position.Y - origin.Y) / Math.Max(1, panPlot.Height) * (originalY.Maximum - originalY.Minimum);
                    _viewXMinimum = originalX.Minimum + dx; _viewXMaximum = originalX.Maximum + dx;
                    _viewYMinimum = originalY.Minimum + dy; _viewYMaximum = originalY.Maximum + dy;
                    _isZoomed = true;
                    InvalidateVisual();
                    return;
                }
                if (_dragStart is not null)
                {
                    _dragCurrent = position;
                    InvalidateVisual();
                    return;
                }
                var xRange = GetVisibleXRange();
                var yRange = GetVisibleYRange(xRange);
                System.Windows.Rect plot = GetPlotRect(ActualWidth, ActualHeight, CreateValueAxisTicks(yRange.Minimum, yRange.Maximum));
                if (!plot.Contains(position)) { ClearHover(); return; }
                Sample? nearest = null;
                SeriesData? nearestSeries = null;
                double targetX = xRange.Minimum + (position.X - plot.Left) / plot.Width * (xRange.Maximum - xRange.Minimum);
                double nearestDistance = double.PositiveInfinity;
                foreach (SeriesData series in _series.Where(candidate => candidate.IsVisible && candidate.Samples.Count > 0))
                {
                    Sample candidate = FindNearestSample(series, targetX)!;
                    double candidateX = GetSampleX(candidate);
                    if (candidateX < xRange.Minimum || candidateX > xRange.Maximum) continue;
                    double distance = Math.Abs(candidateX - targetX);
                    if (distance < nearestDistance) { nearest = candidate; nearestSeries = series; nearestDistance = distance; }
                }
                _hoveredSample = nearest;
                _hoveredSeries = nearestSeries;
                _hoverPosition = position;
                _cursorPosition = position;
                InvalidateVisual();
            }

            private void HandleMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    ResetZoom();
                    InvalidateVisual();
                    e.Handled = true;
                    return;
                }
                System.Windows.Point position = e.GetPosition(this);
                if (e.ChangedButton == System.Windows.Input.MouseButton.Left && _showLegend && _legendToggleEnabled)
                {
                    foreach (var region in _legendHitRegions)
                        if (region.Bounds.Contains(position))
                        {
                            region.Series.IsVisible = !region.Series.IsVisible;
                            InvalidateVisual();
                            e.Handled = true;
                            return;
                        }
                }
                if (e.ChangedButton == System.Windows.Input.MouseButton.Right && _zoomEnabled)
                {
                    var xRange = GetVisibleXRange();
                    var yRange = GetVisibleYRange(xRange);
                    _isPanning = true; _panOrigin = position; _panXRange = xRange; _panYRange = yRange;
                    CaptureMouse(); e.Handled = true; return;
                }
                if (e.ChangedButton != System.Windows.Input.MouseButton.Left) return;
                if (_interactionMode == "Zoom" && _zoomEnabled)
                {
                    _dragStart = _dragCurrent = position;
                    CaptureMouse(); e.Handled = true;
                }
                else if (_interactionMode == "Measure" && TryMapPositionToData(position, out double x, out double y))
                {
                    if (_measureStartX is null || _measureEndX is not null)
                    {
                        _measureStartX = x; _measureStartY = y; _measureEndX = _measureEndY = null;
                    }
                    else { _measureEndX = x; _measureEndY = y; }
                    InvalidateVisual(); e.Handled = true;
                }
            }

            private void HandleMouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (_isPanning)
                {
                    _isPanning = false; _panOrigin = null; ReleaseMouseCapture(); e.Handled = true; return;
                }
                if (_dragStart is { } start && _dragCurrent is { } end)
                {
                    var selection = new System.Windows.Rect(start, end);
                    var xRange = GetVisibleXRange();
                    var yRange = GetVisibleYRange(xRange);
                    System.Windows.Rect plot = GetPlotRect(ActualWidth, ActualHeight, CreateValueAxisTicks(yRange.Minimum, yRange.Maximum));
                    if (selection.Width >= 8 && selection.Height >= 8)
                    {
                        _viewXMinimum = xRange.Minimum + (Math.Clamp(selection.Left, plot.Left, plot.Right) - plot.Left) / plot.Width * (xRange.Maximum - xRange.Minimum);
                        _viewXMaximum = xRange.Minimum + (Math.Clamp(selection.Right, plot.Left, plot.Right) - plot.Left) / plot.Width * (xRange.Maximum - xRange.Minimum);
                        _viewYMaximum = yRange.Maximum - (Math.Clamp(selection.Top, plot.Top, plot.Bottom) - plot.Top) / plot.Height * (yRange.Maximum - yRange.Minimum);
                        _viewYMinimum = yRange.Maximum - (Math.Clamp(selection.Bottom, plot.Top, plot.Bottom) - plot.Top) / plot.Height * (yRange.Maximum - yRange.Minimum);
                        _isZoomed = true;
                    }
                    _dragStart = _dragCurrent = null;
                    ReleaseMouseCapture(); InvalidateVisual(); e.Handled = true;
                }
            }

            private void HandleMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
            {
                if (!_zoomEnabled) return;
                var xRange = GetVisibleXRange();
                var yRange = GetVisibleYRange(xRange);
                System.Windows.Rect plot = GetPlotRect(ActualWidth, ActualHeight, CreateValueAxisTicks(yRange.Minimum, yRange.Maximum));
                System.Windows.Point position = e.GetPosition(this);
                double xAnchor = Math.Clamp((position.X - plot.Left) / plot.Width, 0, 1);
                double yAnchor = Math.Clamp((plot.Bottom - position.Y) / plot.Height, 0, 1);
                double factor = e.Delta > 0 ? 0.8 : 1.25;
                double newXSpan = Math.Clamp((xRange.Maximum - xRange.Minimum) * factor, _xAxisMode == "Index" ? 1 : 0.01, 1e12);
                double newYSpan = Math.Clamp((yRange.Maximum - yRange.Minimum) * factor, 1e-9, 1e300);
                double xValue = xRange.Minimum + xAnchor * (xRange.Maximum - xRange.Minimum);
                double yValue = yRange.Minimum + yAnchor * (yRange.Maximum - yRange.Minimum);
                _viewXMinimum = xValue - xAnchor * newXSpan; _viewXMaximum = _viewXMinimum + newXSpan;
                _viewYMinimum = yValue - yAnchor * newYSpan; _viewYMaximum = _viewYMinimum + newYSpan;
                _isZoomed = true; InvalidateVisual(); e.Handled = true;
            }

            private void HandleMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
            {
                if (!_isPanning && _dragStart is null) ClearHover();
            }

            private void ClearHover()
            {
                _hoveredSample = null; _hoveredSeries = null; _hoverPosition = null; _cursorPosition = null;
                InvalidateVisual();
            }

            private bool TryMapPositionToData(System.Windows.Point position, out double x, out double y)
            {
                var xRange = GetVisibleXRange(); var yRange = GetVisibleYRange(xRange);
                System.Windows.Rect plot = GetPlotRect(ActualWidth, ActualHeight, CreateValueAxisTicks(yRange.Minimum, yRange.Maximum));
                if (!plot.Contains(position)) { x = y = 0; return false; }
                x = xRange.Minimum + (position.X - plot.Left) / plot.Width * (xRange.Maximum - xRange.Minimum);
                y = yRange.Maximum - (position.Y - plot.Top) / plot.Height * (yRange.Maximum - yRange.Minimum);
                return true;
            }

            private void DrawMeasurement(System.Windows.Media.DrawingContext drawingContext, System.Windows.Rect plot,
                (double Minimum, double Maximum) xRange, (double Minimum, double Maximum) yRange)
            {
                if (_measureStartX is not { } x1 || _measureStartY is not { } y1) return;
                double px1 = MapX(x1, plot, xRange); double py1 = MapY(y1, plot, yRange);
                if (_measureEndX is { } x2 && _measureEndY is { } y2)
                {
                    double px2 = MapX(x2, plot, xRange); double py2 = MapY(y2, plot, yRange);
                    var pen = new System.Windows.Media.Pen(_axisBrush, 1.5) { DashStyle = System.Windows.Media.DashStyles.Dash };
                    drawingContext.DrawLine(pen, new System.Windows.Point(px1, py1), new System.Windows.Point(px2, py2));
                    drawingContext.DrawEllipse(_axisBrush, null, new System.Windows.Point(px1, py1), 4, 4);
                    drawingContext.DrawEllipse(_axisBrush, null, new System.Windows.Point(px2, py2), 4, 4);
                    string deltaX = _xAxisMode == "Time" ? System.TimeSpan.FromSeconds(x2 - x1).ToString("c", System.Globalization.CultureInfo.CurrentCulture) : (x2 - x1).ToString(_valueFormat, System.Globalization.CultureInfo.CurrentCulture);
                    string text = $"ΔX={deltaX}  ΔY={(y2 - y1).ToString(_valueFormat, System.Globalization.CultureInfo.CurrentCulture)}";
                    DrawText(drawingContext, text, new System.Windows.Point(Math.Clamp((px1 + px2) / 2, plot.Left, plot.Right - 120), Math.Clamp((py1 + py2) / 2 - 22, plot.Top, plot.Bottom - 18)), 10, _axisBrush);
                }
                else drawingContext.DrawEllipse(_axisBrush, null, new System.Windows.Point(px1, py1), 4, 4);
            }

            private void DrawHoverReadout(System.Windows.Media.DrawingContext drawingContext, double width, double height)
            {
                if (_hoveredSample is null || _hoveredSeries is null || _hoverPosition is null) return;
                string xLabel = _xAxisMode == "Time"
                    ? _hoveredSample.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fffffff zzz", System.Globalization.CultureInfo.CurrentCulture)
                    : $"Index: {_hoveredSample.Index}";
                string value = _hoveredSample.Value.ToString(_valueFormat, System.Globalization.CultureInfo.CurrentCulture);
                string[] lines = { _hoveredSeries.Name, $"X: {xLabel}", $"Y: {value} {_hoveredSeries.Unit}" };
                System.Windows.Media.FormattedText[] text = lines.Select(line => CreateText(line, 11, _axisBrush)).ToArray();
                double boxWidth = text.Max(line => line.Width) + 20;
                double boxHeight = text.Sum(line => line.Height) + 14;
                System.Windows.Point cursor = _hoverPosition.Value;
                double left = cursor.X + 14;
                double top = cursor.Y + 14;
                if (left + boxWidth > width - 4) left = cursor.X - boxWidth - 14;
                if (top + boxHeight > height - 4) top = cursor.Y - boxHeight - 14;
                left = Math.Clamp(left, 4, Math.Max(4, width - boxWidth - 4));
                top = Math.Clamp(top, 4, Math.Max(4, height - boxHeight - 4));
                var box = new System.Windows.Rect(left, top, boxWidth, boxHeight);
                drawingContext.DrawRoundedRectangle(_surfaceBrush, new System.Windows.Media.Pen(_borderBrush, 1), box, 4, 4);
                double textTop = top + 7;
                foreach (System.Windows.Media.FormattedText line in text)
                {
                    drawingContext.DrawText(line, new System.Windows.Point(left + 10, textTop));
                    textTop += line.Height;
                }
            }

            private System.Windows.Media.FormattedText CreateText(string text, double size, System.Windows.Media.Brush brush, System.Windows.FontWeight? weight = null) =>
                new(text, System.Globalization.CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
                    new System.Windows.Media.Typeface(new System.Windows.Media.FontFamily("Segoe UI"), System.Windows.FontStyles.Normal, weight ?? System.Windows.FontWeights.Normal, System.Windows.FontStretches.Normal),
                    size, brush, System.Windows.Media.VisualTreeHelper.GetDpi(this).PixelsPerDip);

            private void DrawText(System.Windows.Media.DrawingContext drawingContext, string text, System.Windows.Point point, double size, System.Windows.Media.Brush brush, System.Windows.FontWeight? weight = null)
            {
                drawingContext.DrawText(CreateText(text, size, brush, weight), point);
            }
        }
        """;
}
