#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GlobalizationLab;

public static class GlobalizationRules
{
    private static readonly string[] Supported = { "zh-CN", "en-US", "de-DE", "" };

    public static bool IsSupported(string? cultureName)
        => cultureName is not null && Supported.Contains(cultureName);

    public static CultureInfo CultureFor(string? cultureName)
        => string.IsNullOrEmpty(cultureName) || !IsSupported(cultureName)
            ? CultureInfo.InvariantCulture
            : CultureInfo.GetCultureInfo(cultureName);

    public static string FormatNumber(decimal amount, string? cultureName)
        => amount.ToString("N2", CultureFor(cultureName));

    public static string FormatDate(DateTime utc, string? cultureName)
        => utc.ToUniversalTime().ToString("d", CultureFor(cultureName));

    /// <summary>按区域文化排序；不同文化对重音、大小写与字母顺序的处理不同。</summary>
    public static List<string> Sort(IEnumerable<string> items, string? cultureName)
    {
        if (items is null) throw new ArgumentNullException(nameof(items));
        var comparer = StringComparer.Create(CultureFor(cultureName), ignoreCase: false);
        return items.OrderBy(s => s, comparer).ToList();
    }

    /// <summary>固定偏移时区换算，避免依赖操作系统时区 ID（Windows / Linux 命名不同）。</summary>
    public static DateTime ToOffset(DateTime utc, int offsetHours)
        => utc.ToUniversalTime().AddHours(offsetHours);

    public static string FormatOffset(DateTime utc, int offsetHours)
        => ToOffset(utc, offsetHours).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
           + " UTC" + (offsetHours >= 0 ? "+" : "") + offsetHours.ToString(CultureInfo.InvariantCulture);

    public static string DescribeInvariant()
        => "持久化、日志、机器间交换用 UTC + InvariantCulture；显示给人才用具体 CultureInfo。混用会让同一份数据在不同区域设置下解析失败。";

    public static string DescribeUtc()
        => "DateTime 带 Kind 时先 ToUniversalTime()；带偏移的本地显示只用于界面，不写回数据库。";
}
