#nullable enable annotations
using System;
using System.Collections.Generic;

namespace ModernCSharpSyntaxLab;

public sealed record DeviceReading(string DeviceId, double Value)
{
    public string Tag { get; init; } = "";
}

public static class ModernSyntaxRules
{
    public static string Classify(double value)
        => double.IsNaN(value) ? "非数值" : value switch
        {
            < 0 => "负值",
            >= 0 and < 20 => "偏低",
            >= 20 and < 30 => "正常",
            >= 30 => "偏高",
            _ => "未知"
        };

    public static string Describe(object? value) => value switch
    {
        null => "空引用",
        string s when s.Length == 0 => "空字符串",
        string s => $"文本：{s}",
        int n => $"整数：{n}",
        DeviceReading r => $"记录：{r.DeviceId}/{r.Value}",
        _ => "其他类型"
    };

    /// <summary>yield return 是延迟执行：调用方法时一次都不跑，只有枚举时才产出。</summary>
    public static IEnumerable<int> Iterate(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        for (int i = 0; i < count; i++) yield return i * i;
    }

    public static int SumSpan(ReadOnlySpan<int> values)
    {
        int sum = 0;
        foreach (int value in values) sum += value;
        return sum;
    }

    public static int? ParseNullable(string? text)
        => int.TryParse(text, out int value) ? value : null;

    /// <summary>record 的 == 按值比较，而不是引用比较。</summary>
    public static bool IsRecordValueEqual(DeviceReading a, DeviceReading b) => a == b;
}
