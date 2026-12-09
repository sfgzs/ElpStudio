#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace LocalizationCourse;

/// <summary>
/// 多语言课程规则层：六节内容全部是内存对象/纯函数，不访问网络、不写文件，
/// 便于在测试里直接验证「资源 → 服务 → 补全 → 打包 → 排查 → 优化」的完整链路。
/// </summary>
public static class LocalizationRules
{
    public const string DefaultLanguage = "zh-CN";
    public static readonly string[] SupportedLanguages = { "zh-CN", "en-US", "id-ID" };

    // ---------- 第 1 节：资源文件（.resx 的内存模型）----------
    // 真实项目把同样的键值放进 Resources.resx / Resources.en-US.resx / Resources.id-ID.resx；
    // x:Key 是稳定标识，ResourceManager.GetString(key, culture) 负责取译文。
    private static readonly Dictionary<string, Dictionary<string, string>> Resources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zh-CN"] = new()
        {
            ["Common_Save"] = "保存",
            ["Common_Cancel"] = "取消",
            ["Status_Ready"] = "就绪：已加载 {0} 条记录",
            ["Title_Main"] = "设备管理工作台",
            ["Term_PLC"] = "PLC"
        },
        ["en-US"] = new()
        {
            ["Common_Save"] = "Save",
            ["Common_Cancel"] = "Cancel",
            ["Status_Ready"] = "Ready: {0} records loaded",
            ["Title_Main"] = "Device Management Workbench",
            ["Term_PLC"] = "PLC"
        },
        ["id-ID"] = new()
        {
            ["Common_Save"] = "Simpan",
            ["Common_Cancel"] = "Batal",
            ["Status_Ready"] = "Siap: {0} rekaman dimuat",
            ["Title_Main"] = "Meja Kerja Manajemen Perangkat",
            // Term_PLC 故意缺失：用于演示「缺失回退到默认语言」
        }
    };

    public static bool IsSupported(string? language)
        => language is not null && SupportedLanguages.Contains(language, StringComparer.OrdinalIgnoreCase);

    public static string NormalizeLanguage(string? language)
        => IsSupported(language) ? language! : DefaultLanguage;

    /// <summary>回退链：当前语言 → 默认语言 → Key 本身（永不返回空串）。</summary>
    public static string GetText(string key, string? language)
    {
        if (string.IsNullOrWhiteSpace(key)) return key ?? string.Empty;
        string culture = NormalizeLanguage(language);
        if (Resources.TryGetValue(culture, out var table) && table.TryGetValue(key, out string? value))
            return value;
        if (Resources[DefaultLanguage].TryGetValue(key, out string? fallback))
            return fallback;
        return key;
    }

    /// <summary>占位符格式化：各语言参数顺序可能不同，必须交给 string.Format 按目标语言处理。</summary>
    public static string Format(string key, string? language, params object[] args)
    {
        string template = GetText(key, language);
        try { return string.Format(CultureFor(language), template, args); }
        catch (FormatException) { return template; }
    }

    public static CultureInfo CultureFor(string? language)
        => CultureInfo.GetCultureInfo(NormalizeLanguage(language));

    /// <summary>资源文件里是否真的有这条译文（不经过回退），用于打包校验。</summary>
    public static bool HasTranslation(string key, string language)
        => Resources.TryGetValue(NormalizeLanguage(language), out var table)
           && table.ContainsKey(key);

    private static readonly Regex PlaceholderPattern = new(@"\{\d+(?::[^}]*)?\}", RegexOptions.Compiled);

    public static string[] Placeholders(string template)
        => PlaceholderPattern.Matches(template).Cast<Match>().Select(m => m.Value).Distinct().OrderBy(s => s).ToArray();

    /// <summary>发布前校验：目标语言占位符必须与默认语言一致，否则运行时会抛 FormatException。</summary>
    public static bool PlaceholdersMatch(string key, string language)
    {
        string expected = string.Join(",", Placeholders(GetText(key, DefaultLanguage)));
        string actual = string.Join(",", Placeholders(GetText(key, language)));
        return expected == actual;
    }

    public static string DescribeResourceRules()
        => "资源键值对放在 .resx；Key 稳定不变、不要用中文当键；缺失回退默认语言；" +
           "占位符 {0} 用 string.Format 按目标语言填充；日期/数字/货币交给 CultureInfo。";

    // ---------- 第 2 节：语言切换服务 ----------
    public sealed record LanguageItem(string Code, string DisplayName, bool IsSelected);

    /// <summary>ILanguageService 的最小可用实现；业务代码只 GetText，不直接操作控件。</summary>
    public sealed class LanguageService
    {
        private readonly Dictionary<string, string> _settings;
        private string _current;

        public LanguageService(Dictionary<string, string>? settings = null)
        {
            _settings = settings ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _current = NormalizeLanguage(_settings.TryGetValue("Language", out string? saved) ? saved : null);
        }

        public string CurrentLanguage => _current;
        public IReadOnlyList<LanguageItem> Languages => SupportedLanguages
            .Select(code => new LanguageItem(code, DisplayName(code), code == _current)).ToList();

        public event EventHandler? LanguageChanged;

        public bool SetLanguage(string? code)
        {
            string next = NormalizeLanguage(code);
            if (next == _current) return false; // 防止重复触发事件
            _current = next;
            _settings["Language"] = next;
            Thread.CurrentThread.CurrentCulture = CultureFor(next);
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(next);
            LanguageChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public string GetText(string key) => LocalizationRules.GetText(key, _current);
        public string GetText(string key, params object[] args) => LocalizationRules.Format(key, _current, args);

        public string SaveSelection() => _settings.TryGetValue("Language", out string? saved) ? saved : _current;
    }

    public static string DisplayName(string code) => code switch
    {
        "zh-CN" => "简体中文",
        "en-US" => "English",
        "id-ID" => "Bahasa Indonesia",
        _ => code ?? string.Empty
    };

    // ---------- 第 3 节：在线翻译补全（离线优先）----------
    /// <summary>模拟 HttpClient 翻译接口：真实项目用 HttpClient + ApiKey + 超时/重试/熔断。</summary>
    public sealed class TranslationClient
    {
        private readonly Func<string, string, string, string> _request;
        private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);
        public int RequestCount { get; private set; }
        public string? LastError { get; private set; }

        public TranslationClient(Func<string, string, string, string> request) => _request = request;

        private static string CacheKey(string text, string from, string to) => from + "|" + to + "|" + text;

        public string Translate(string text, string from, string to)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            string key = CacheKey(text, from, to);
            if (_cache.TryGetValue(key, out string? cached)) return cached; // 强缓存：避免重复调用
            try
            {
                RequestCount++; // 统计真实接口请求；命中缓存不会走到这里
                string result = _request(text, from, to);
                if (!Placeholders(text).SequenceEqual(Placeholders(result)))
                    throw new InvalidOperationException("译文占位符与原文不一致");
                _cache[key] = result;
                LastError = null;
                return result;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return text; // 失败回退：返回原文，绝不阻塞主流程
            }
        }

        public string[] TranslateBatch(IEnumerable<string> texts, string from, string to)
            => texts.Select(text => Translate(text, from, to)).ToArray();

        public void ClearCache() => _cache.Clear(); // 语言包版本变化时清缓存
    }

    public static string DescribeOnlineRules()
        => "离线 .resx 优先，只有缺失 Key 才请求在线翻译；保留占位符与专业术语；" +
           "失败回退原文、不记录密钥、切换语言时取消旧请求。";

    // ---------- 第 4 节：发布与资源打包校验 ----------
    public sealed record PackageIssue(string Key, string Language, string Problem);

    public static List<PackageIssue> ValidatePackage(IEnumerable<string> keys, IEnumerable<string> languages)
    {
        var issues = new List<PackageIssue>();
        string[] allKeys = keys.ToArray();
        if (allKeys.Length != allKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            issues.Add(new PackageIssue("*", "*", "存在重复 Key"));
        foreach (string language in languages)
        {
            foreach (string key in allKeys)
            {
                string value = GetText(key, language);
                if (!HasTranslation(key, language))
                    issues.Add(new PackageIssue(key, language, "缺失译文（依赖回退）"));
                else if (string.IsNullOrWhiteSpace(value))
                    issues.Add(new PackageIssue(key, language, "译文为空"));
                else if (!PlaceholdersMatch(key, language))
                    issues.Add(new PackageIssue(key, language, "占位符不一致"));
            }
        }
        return issues;
    }

    public static string DescribePublishRules()
        => "发布时确认附属程序集 zh-CN/en-US/id-ID 均打包；遍历全部 Key 检查缺失、重复、空值与占位符；" +
           "语言包带版本号，更新失败保留旧包。";

    // ---------- 第 5 节：常见故障排查 ----------
    public static string[] Diagnose(string symptom) => symptom switch
    {
        "显示Key" => new[] { "检查 Key 拼写与大小写", "确认 .resx 已保存并嵌入", "检查 bin 下附属程序集与语言码 zh-CN/en-US/id-ID" },
        "切换无效" => new[] { "同时设置 CurrentCulture 与 CurrentUICulture", "StaticResource 改 DynamicResource 或重新加载页面", "确认没有重复触发切换事件" },
        "文字溢出" => new[] { "英文/印尼语通常更长", "改自动换行与自适应宽度", "长文本单独样式或图标代替" },
        "占位符错乱" => new[] { "核对 {0} 数量与顺序", "用 string.Format 而非手工拼接", "检查译文是否漏掉符号" },
        "回退错误" => new[] { "缺失译文应回默认语言而非显示 Key", "记录问题 Key 供人工补译", "回归测试全部语言" },
        _ => new[] { "记录当前语言与 Key（不记录敏感内容）", "先离线资源后在线补全", "修复后回归测试" }
    };

    // ---------- 第 6 节：优化方案 ----------
    private static readonly Regex KeyPattern = new(@"^[A-Za-z][A-Za-z0-9]*(_[A-Za-z0-9]+){2,}$", RegexOptions.Compiled);

    /// <summary>Key 命名规范：模块_控件_含义，例如 Login_Btn_Save。</summary>
    public static bool IsValidKey(string key) => key is not null && KeyPattern.IsMatch(key);

    public static Dictionary<string, string> BuildGlossary() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["PLC"] = "PLC", ["HMI"] = "HMI", ["Modbus"] = "Modbus", ["OPC UA"] = "OPC UA"
    };

    /// <summary>术语库优先：固定工业术语不被在线翻译改写。</summary>
    public static string ApplyGlossary(string text, Dictionary<string, string> glossary)
        => glossary.Aggregate(text, (current, pair) => current.Replace(pair.Key, pair.Value));

    public sealed class TextCache
    {
        private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);
        private readonly int _capacity;
        public TextCache(int capacity = 64) => _capacity = Math.Max(1, capacity);
        public string GetOrAdd(string key, Func<string> factory)
        {
            if (_cache.TryGetValue(key, out string? value)) return value;
            value = factory();
            if (_cache.Count >= _capacity) _cache.Clear();
            _cache[key] = value;
            return value;
        }
        public int Count => _cache.Count;
    }

    public static string DescribeOptimization()
        => "统一 Key 命名、缺失/重复/空值自动扫描、术语库固定译法；高频文本缓存、异步加载；" +
           "翻译与业务分离，本地可用、在线增强，任何失败都不影响主流程。";
}
