#nullable enable annotations
using System;
using System.Windows;
using DesignerLocalizationWorkbench;

public partial class MainForm
{
    private string _language = LocalizationRules.Chinese;
    private readonly DateTime _sampleUtc = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MainForm()
    {
        InitializeComponent();
        语言选择.SelectedIndex = 0;
        应用界面文本();
        Loaded += (_, _) => 状态栏.Text = LocalizationRules.GetText("Ready", _language);
    }

    private void 应用语言()
    {
        _language = LocalizationRules.NormalizeLanguage(语言选择.SelectedItem?.ToString());
        应用界面文本();
        状态栏.Text = LocalizationRules.GetText("Applied", _language) + _language
            + " / " + LocalizationRules.FormatUtc(_sampleUtc);
    }

    private void 应用界面文本()
    {
        Title = LocalizationRules.GetText("Title", _language);
        标题.Content = LocalizationRules.GetText("Title", _language);
        说明.Text = LocalizationRules.GetText("Description", _language);
        语言标签.Content = LocalizationRules.GetText("LanguageLabel", _language);
        应用按钮.Content = LocalizationRules.GetText("Apply", _language);
        金额标签.Content = LocalizationRules.GetText("AmountLabel", _language);
        金额文本.Text = LocalizationRules.FormatSampleAmount(_language);
        时间标签.Content = LocalizationRules.GetText("TimeLabel", _language);
        时间文本.Text = LocalizationRules.FormatUtc(_sampleUtc);
        提示.Text = LocalizationRules.GetText("Hint", _language);
    }
}
