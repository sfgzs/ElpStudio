using System.Globalization;

namespace EplStudio.App.Localization;

/// <summary>界面文本提供者：默认实现读 .resx，测试可注入内存字典。</summary>
public interface ILanguageTextProvider
{
    string? GetString(string key, string language);
}

/// <summary>业务代码只依赖这个接口取文本、切换语言，不直接操作控件。</summary>
public interface ILanguageService
{
    IReadOnlyList<string> SupportedLanguages { get; }
    string CurrentLanguage { get; }
    CultureInfo CurrentCulture { get; }
    IReadOnlyCollection<string> MissingKeys { get; }
    event EventHandler? LanguageChanged;
    string GetText(string key);
    string GetText(string key, params object[] args);
    bool SetLanguage(string? language);
}
