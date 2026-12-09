#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DesignerLocalizationWorkbench;

public static class LocalizationRules
{
    public const string Chinese = "中文";
    public const string English = "English";
    private const decimal SampleAmount = 1234.50m;

    private static readonly Dictionary<string, (string Zh, string En)> Texts = new()
    {
        ["Title"] = ("多语言与区域格式", "Localization and regional formats"),
        ["Description"] = ("界面文本来自 C# 资源字典，不由设计器硬编码；金额与 UTC 时间按区域格式显示。",
                           "UI text comes from a C# dictionary, not hardcoded in the designer; amount and UTC time use regional formats."),
        ["LanguageLabel"] = ("界面语言", "Language"),
        ["Apply"] = ("应用语言", "Apply language"),
        ["AmountLabel"] = ("示例金额", "Sample amount"),
        ["TimeLabel"] = ("UTC 时间", "UTC time"),
        ["Hint"] = ("数字格式与 UTC 显示由 LocalizationRules 决定；比较 InvariantCulture 的差异。",
                    "Number and UTC display are decided by LocalizationRules; compare with InvariantCulture."),
        ["Ready"] = ("就绪：选择语言后点击应用。", "Ready: choose a language and click Apply."),
        ["Applied"] = ("已应用语言：", "Language applied: ")
    };

    public static bool IsSupported(string? language)
        => language is Chinese or English;

    public static string NormalizeLanguage(string? language)
        => IsSupported(language) ? language! : Chinese;

    public static string GetText(string key, string? language)
    {
        if (!Texts.TryGetValue(key, out var pair))
            throw new ArgumentException("未知的文本键：" + key, nameof(key));
        return NormalizeLanguage(language) == English ? pair.En : pair.Zh;
    }

    private static CultureInfo CultureFor(string? language)
        => NormalizeLanguage(language) == English
            ? CultureInfo.GetCultureInfo("en-US")
            : CultureInfo.GetCultureInfo("zh-CN");

    /// <summary>用区域文化格式化金额；分隔符与小数点会随语言变化。</summary>
    public static string FormatAmount(decimal amount, string? language)
    {
        string currency = NormalizeLanguage(language) == English ? "USD" : "CNY";
        return string.Format(CultureFor(language), "{0:N2} {1}", amount, currency);
    }

    public static string FormatSampleAmount(string? language) => FormatAmount(SampleAmount, language);

    /// <summary>UTC 时间用 InvariantCulture 固定格式，不受本机时区或区域设置影响。</summary>
    public static string FormatUtc(DateTime utc)
        => utc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    /// <summary>对照：把同一时刻按区域文化显示，用于说明为什么持久化要用 UTC + InvariantCulture。</summary>
    public static string FormatLocal(DateTime utc, string? language)
        => utc.ToUniversalTime().ToString("G", CultureFor(language));
}
