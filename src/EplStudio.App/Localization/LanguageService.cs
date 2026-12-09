using System.Globalization;
using System.IO;
using System.Resources;
using System.Text.Json;

namespace EplStudio.App.Localization;

/// <summary>用 ResourceManager 读取 EplStudio.App.Resources.Strings*.resx（附属程序集）。</summary>
public sealed class ResourceLanguageTextProvider : ILanguageTextProvider
{
    private readonly ResourceManager _resources =
        new("EplStudio.App.Resources.Strings", typeof(ResourceLanguageTextProvider).Assembly);

    public string? GetString(string key, string language)
    {
        try { return _resources.GetString(key, CultureInfo.GetCultureInfo(language)); }
        catch (MissingManifestResourceException) { return null; }
    }
}

/// <summary>测试与演练用：内存资源表，语义与 .resx 一致。</summary>
public sealed class DictionaryLanguageTextProvider : ILanguageTextProvider
{
    private readonly Dictionary<string, Dictionary<string, string>> _tables;

    public DictionaryLanguageTextProvider(Dictionary<string, Dictionary<string, string>> tables)
        => _tables = tables;

    public string? GetString(string key, string language)
        => _tables.TryGetValue(language, out var table) && table.TryGetValue(key, out string? value)
            ? value : null;
}

/// <summary>
/// 语言切换服务：回退链 = 当前语言 → 默认语言 → Key；切换时同时更新
/// CurrentCulture / CurrentUICulture，保存到设置文件，并只发一次变更事件。
/// </summary>
public sealed class LanguageService : ILanguageService
{
    public const string DefaultLanguage = "zh-CN";
    public static readonly string[] LanguageCodes = { "zh-CN", "en-US", "id-ID" };

    private readonly ILanguageTextProvider _provider;
    private readonly string _settingsPath;
    private readonly SortedSet<string> _missingKeys = new(StringComparer.Ordinal);
    private string _current;

    public LanguageService(ILanguageTextProvider? provider = null, string? settingsPath = null)
    {
        _provider = provider ?? new ResourceLanguageTextProvider();
        _settingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EplStudio", "language.json");
        _current = NormalizeLanguage(LoadSavedLanguage());
        ApplyCulture(_current);
    }

    public IReadOnlyList<string> SupportedLanguages => LanguageCodes;
    public string CurrentLanguage => _current;
    public CultureInfo CurrentCulture => CultureInfo.GetCultureInfo(_current);
    public IReadOnlyCollection<string> MissingKeys => _missingKeys;
    public event EventHandler? LanguageChanged;

    public static string NormalizeLanguage(string? language)
        => language is not null && LanguageCodes.Contains(language, StringComparer.OrdinalIgnoreCase)
            ? language : DefaultLanguage;

    public string GetText(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return key ?? string.Empty;
        string? value = _provider.GetString(key, _current);
        if (string.IsNullOrEmpty(value) && _current != DefaultLanguage)
            value = _provider.GetString(key, DefaultLanguage);
        if (string.IsNullOrEmpty(value))
        {
            _missingKeys.Add(key); // 记录问题 Key，便于发布后排查；不返回空串
            return key;
        }
        return value;
    }

    public string GetText(string key, params object[] args)
    {
        string template = GetText(key);
        try { return string.Format(CurrentCulture, template, args); }
        catch (FormatException) { return template; }
    }

    public bool SetLanguage(string? language)
    {
        string next = NormalizeLanguage(language);
        if (next == _current) return false; // 防止重复触发界面刷新
        _current = next;
        ApplyCulture(next);
        SaveLanguage(next);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static void ApplyCulture(string language)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    private string? LoadSavedLanguage()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return null;
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_settingsPath));
            return document.RootElement.TryGetProperty("Language", out var element) ? element.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null; // 设置损坏时回退默认语言，不影响启动
        }
    }

    private void SaveLanguage(string language)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(_settingsPath,
                JsonSerializer.Serialize(new Dictionary<string, string> { ["Language"] = language }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 设置不可写时只影响下次启动，当前会话仍然切换成功
        }
    }
}
