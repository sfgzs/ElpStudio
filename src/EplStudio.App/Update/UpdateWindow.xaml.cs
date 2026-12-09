using System.Diagnostics;
using System.Windows;
using EplStudio.Update;

namespace EplStudio.App.Update;

public partial class UpdateWindow : Window
{
    private readonly UpdateService _service;
    private UpdateCheckResult? _result;

    public UpdateWindow(UpdateService service)
    {
        InitializeComponent();
        _service = service;
        Loaded += async (_, _) => await CheckAsync();
    }

    private async Task CheckAsync()
    {
        SetBusy("正在检查更新...", "正在连接 GitHub Releases...");
        try
        {
            _result = await _service.CheckAsync().ConfigureAwait(true);
            TitleText.Text = _result.IsAvailable
                ? $"发现新版本 v{_result.LatestVersion}"
                : "检查更新完成";
            SummaryText.Text = _result.Reason;
            NotesText.Text = string.IsNullOrWhiteSpace(_result.Latest?.Body)
                ? "该版本未提供更新说明。"
                : _result.Latest.Body;
            UpdateButton.IsEnabled = _result.IsAvailable;
            OpenPageButton.IsEnabled = !string.IsNullOrWhiteSpace(_result.Latest?.HtmlUrl);
        }
        catch (UpdateSourceException ex)
        {
            TitleText.Text = "检查更新失败";
            SummaryText.Text = ex.Message;
            NotesText.Text = "可稍后重试，或到 GitHub Releases 页面手动下载。";
            if (!string.IsNullOrWhiteSpace(_service.ResolvedAppCastUrl))
            {
                OpenPageButton.IsEnabled = true;
                NotesText.Tag = ToReleasePage(_service.ResolvedAppCastUrl);
            }
        }
        catch (Exception ex)
        {
            TitleText.Text = "检查更新失败";
            SummaryText.Text = $"发生未知错误：{ex.Message}";
            NotesText.Text = "可稍后重试，或到 GitHub Releases 页面手动下载。";
        }
    }

    private void SetBusy(string title, string summary)
    {
        TitleText.Text = title;
        SummaryText.Text = summary;
        UpdateButton.IsEnabled = false;
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_result?.Package is null) return;
        UpdateButton.IsEnabled = false;
        CloseButton.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible;

        var progress = new Progress<double>(value =>
        {
            DownloadProgress.Value = value;
            ProgressText.Text = $"下载中... {value:P0}";
        });
        try
        {
            string package = await _service.DownloadAsync(_result.Package, progress).ConfigureAwait(true);
            ProgressText.Text = "下载完成，准备安装...";
            // 安装脚本会等待本进程退出，所以先启动再关闭。
            _service.Install(package);
            Application.Current.Shutdown();
        }
        catch (UpdateSourceException ex)
        {
            ProgressPanel.Visibility = Visibility.Collapsed;
            CloseButton.IsEnabled = true;
            SummaryText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            ProgressPanel.Visibility = Visibility.Collapsed;
            CloseButton.IsEnabled = true;
            SummaryText.Text = $"更新失败：{ex.Message}";
        }
    }

    private void OpenPageButton_Click(object sender, RoutedEventArgs e)
    {
        string? url = _result?.Latest?.HtmlUrl;
        if (string.IsNullOrWhiteSpace(url)) url = NotesText.Tag as string;
        if (string.IsNullOrWhiteSpace(url)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, $"无法打开发布页：{ex.Message}", "检查更新"); }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static string ToReleasePage(string apiUrl)
        => apiUrl.Replace("https://api.github.com/repos/", "https://github.com/", StringComparison.OrdinalIgnoreCase)
                 .Replace("/releases/latest", "", StringComparison.OrdinalIgnoreCase)
                 .TrimEnd('/') + "/releases";
}
