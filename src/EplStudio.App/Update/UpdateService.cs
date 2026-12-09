using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using EplStudio.Update;

namespace EplStudio.App.Update;

/// <summary>
/// EplStudio 自更新服务：从 GitHub Releases（或 custom JSON）检查新版本，
/// 下载 zip、校验 SHA256、退出后由脚本解压安装并重启。
/// 任何失败都优雅降级，绝不阻断 IDE 启动。
/// </summary>
public sealed class UpdateService : IDisposable
{
    private readonly UpdateOptions _options;
    private readonly GitHubUpdateClient _client;
    private readonly string? _latestUrl;
    private readonly string? _unavailableReason;

    /// <summary>解析出的发布信息地址；未配置时为 null。</summary>
    public string? ResolvedAppCastUrl => _latestUrl;

    public string? UnavailableReason => _unavailableReason;

    public bool IsAvailable => _latestUrl is not null;

    private UpdateService(UpdateOptions options, GitHubUpdateClient client, string? url, string? reason)
    {
        _options = options;
        _client = client;
        _latestUrl = url;
        _unavailableReason = reason;
    }

    /// <summary>从 exe 同目录的 update.json 加载配置并构造服务。</summary>
    public static UpdateService Create()
    {
        UpdateOptions options;
        string configPath = Path.Combine(AppContext.BaseDirectory, "update.json");
        try
        {
            if (!File.Exists(configPath))
                return Unavailable(new UpdateOptions(), $"未找到更新配置：{configPath}");
            string json = File.ReadAllText(configPath);
            options = JsonSerializer.Deserialize<UpdateOptions>(json, JsonOptions) ?? new UpdateOptions();
        }
        catch (Exception ex)
        {
            return Unavailable(new UpdateOptions(), $"更新配置解析失败：{ex.Message}");
        }

        if (!options.CheckOnStartup && !options.AllowManualCheck)
            return Unavailable(options, "更新功能已在配置中关闭。");

        string? url = UpdateRules.ResolveLatestUrl(options, out string? resolveError);
        if (url is null)
            return Unavailable(options, resolveError ?? "无法解析更新源地址。");

        return new UpdateService(options, new GitHubUpdateClient(), url, null);
    }

    private static UpdateService Unavailable(UpdateOptions options, string reason)
        => new(options, new GitHubUpdateClient(), null, reason);

    /// <summary>启动时后台静默检查；当前不弹窗，仅写 Trace，避免打断用户。</summary>
    public void StartBackgroundChecking()
    {
        if (!_options.CheckOnStartup || !IsAvailable) return;
        _ = CheckAsync(showErrors: false, CancellationToken.None).ContinueWith(task =>
        {
            if (task.IsFaulted) System.Diagnostics.Trace.WriteLine($"[Update] 后台检查失败：{task.Exception?.Message}");
        }, TaskScheduler.Default);
    }

    /// <summary>
    /// 用户主动点「检查更新」：返回检查结果，由调用方展示 UI；抛 UpdateSourceException 表示网络/配置问题。
    /// </summary>
    public async Task<UpdateCheckResult> CheckAsync(bool showErrors = true, CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
            throw new UpdateSourceException(_unavailableReason ?? "更新功能不可用。");

        Version current = Application.Current?.GetType().Assembly.GetName().Version
                          ?? Assembly.GetExecutingAssembly().GetName().Version
                          ?? new Version(0, 0, 0);
        IReadOnlyList<UpdateRelease> releases = await _client.GetReleasesAsync(_latestUrl!, cancellationToken).ConfigureAwait(false);

        UpdateRelease? latestRelease = releases.FirstOrDefault();
        if (latestRelease is null)
            return new UpdateCheckResult(false, "没有找到可用的 Release。", null, null, null, current);

        Version? latestVersion = UpdateRules.ParseVersion(latestRelease.TagName);
        UpdateAsset? package = UpdateRules.SelectPackage(latestRelease, _options.GitHub?.AssetPrefix);
        bool newer = UpdateRules.IsNewer(latestVersion, current);

        // 若最新版没有可安装资产，明确提示，避免用户点了更新却什么都不发生。
        string reason = !newer
            ? $"当前已是最新版本（v{Format(current)}）。"
            : package is null
                ? $"发现新版本 v{Format(latestVersion)}，但 Release 中没有 .zip 更新包。"
                : $"发现新版本 v{Format(latestVersion)}。";
        return new UpdateCheckResult(newer && package is not null, reason, latestRelease, package, latestVersion, current);
    }

    /// <summary>下载更新包并返回本地路径，带进度回调。</summary>
    public async Task<string> DownloadAsync(UpdateAsset asset, IProgress<double> progress,
        CancellationToken cancellationToken = default)
    {
        string safeName = Path.GetInvalidFileNameChars()
            .Aggregate(asset.Name, (name, c) => name.Replace(c, '_'));
        string directory = Path.Combine(UpdateInstaller.UpdatesDirectory, safeName);
        string path = Path.Combine(directory, safeName);
        await _client.DownloadAsync(asset, path, progress, cancellationToken).ConfigureAwait(false);
        string? expected = UpdateRules.GetSha256(asset);
        if (!UpdateInstaller.Verify(path, expected))
            throw new UpdateSourceException("下载包的 SHA256 校验失败，已停止安装。请重新下载或稍后再试。");
        return path;
    }

    /// <summary>下载后启动安装脚本并请求主程序退出，由脚本完成解压与重启。</summary>
    public void Install(string packagePath)
    {
        string installDirectory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string exeName = Path.GetFileName(Process.GetCurrentProcess().MainModule?.FileName ?? "EplStudio.App.exe");
        string script = UpdateInstaller.BuildInstallScript(packagePath, installDirectory, exeName,
            Process.GetCurrentProcess().Id);
        UpdateInstaller.Launch(script);
    }

    public void Dispose() => _client.Dispose();

    private static string Format(Version? version)
        => version is null ? "未知" : $"{version.Major}.{version.Minor}.{version.Build}";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}
