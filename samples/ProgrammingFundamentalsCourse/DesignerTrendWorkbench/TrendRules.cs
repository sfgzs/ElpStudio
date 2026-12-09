#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DesignerTrendWorkbench;

public static class TrendRules
{
    public const double MinValue = 0.0;
    public const double MaxValue = 40.0;
    public const double AlarmThreshold = 30.0;

    public static double DeviceOffset(string? device) => device switch
    {
        "设备B" => 2.0,
        "设备C" => 4.0,
        _ => 0.0
    };

    /// <summary>确定性仿真值，不依赖随机数，便于测试与课堂复现。</summary>
    public static double NextValue(int index, double offset)
        => 20.0 + 9.0 * Math.Sin((index + offset) * Math.PI / 12.0);

    public static bool IsAlarm(double value) => value >= AlarmThreshold;

    public static string Format(double value)
        => value.ToString("F1", CultureInfo.InvariantCulture) + " °C";

    /// <summary>把数值序列映射为画布坐标；返回的元组不依赖 WPF 类型，可直接单元测试。</summary>
    public static List<(double X, double Y)> ToPoints(IReadOnlyList<double> values, double width, double height)
    {
        var points = new List<(double, double)>();
        if (values is null || values.Count == 0 || width <= 0 || height <= 0) return points;
        double step = values.Count > 1 ? width / (values.Count - 1) : 0.0;
        for (int i = 0; i < values.Count; i++)
        {
            double normalized = (values[i] - MinValue) / (MaxValue - MinValue);
            normalized = Math.Clamp(normalized, 0.0, 1.0);
            points.Add((i * step, height - normalized * height));
        }
        return points;
    }
}
