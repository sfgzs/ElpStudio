using System.Globalization;
using System.Text.Json;

namespace EplStudio.Update;

/// <summary>
/// 更新流程的纯规则层：URL 拼装、版本比较、资产筛选、SHA256 校验。
/// 全部不碰网络与磁盘，便于单元测试。
/// </summary>
public static class UpdateRules
{
    private const string ApiRoot = "https://api.github.com";

    /// <summary>把 update.json 解析成可检查的元数据地址；占位或未配置给出人话原因。</summary>
    public static string? ResolveLatestUrl(UpdateOptions options, out string? error)
    {
        error = null;
        string source = options.UpdateSource?.Trim().ToLowerInvariant() ?? "github";
        switch (source)
        {
            case "github":
            {
                GitHubSource? github = options.GitHub;
                if (github is null || IsPlaceholder(github.Owner) || IsPlaceholder(github.Repo))
                {
                    error = "更新源为 github，但 update.json 里 owner/repo 尚未配置（仍是占位值）。" +
                            "请填写真实的 GitHub 仓库所有者与仓库名。";
                    return null;
                }
                string owner = Uri.EscapeDataString(github.Owner.Trim());
                string repo = Uri.EscapeDataString(github.Repo.Trim());
                string path = github.IncludePrerelease
                    ? $"/repos/{owner}/{repo}/releases"
                    : $"/repos/{owner}/{repo}/releases/latest";
                return ApiRoot + path;
            }
            case "custom":
            {
                string? url = options.Custom?.LatestJsonUrl;
                if (string.IsNullOrWhiteSpace(url) || IsPlaceholder(url!))
                {
                    error = "更新源为 custom，但 update.json 里 latestJsonUrl 尚未配置。";
                    return null;
                }
                return url!.Trim();
            }
            default:
                error = $"未知的 updateSource：{options.UpdateSource}（可选 github / custom）。";
                return null;
        }
    }

    private static bool IsPlaceholder(string value)
        => string.IsNullOrWhiteSpace(value) ||
           value.Contains("your-github-name", StringComparison.OrdinalIgnoreCase) ||
           value.Contains("your-server", StringComparison.OrdinalIgnoreCase) ||
           value.Contains("example.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>解析 Releases API 响应（单个对象或数组）为 release 列表，按发布日期降序。</summary>
    public static IReadOnlyList<UpdateRelease> ParseReleases(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new UpdateSourceException("GitHub 返回了空的更新数据。");

        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        });
        JsonElement root = document.RootElement;

        var releases = new List<UpdateRelease>();
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in root.EnumerateArray())
                if (TryParseRelease(item, out UpdateRelease? release)) releases.Add(release!);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            if (TryParseRelease(root, out UpdateRelease? release)) releases.Add(release!);
        }
        else
        {
            throw new UpdateSourceException("更新数据格式不正确（应为 JSON 对象或数组）。");
        }

        if (releases.Count == 0)
            throw new UpdateSourceException("GitHub 仓库还没有可用的 Release，请先发布一个版本。");
        return releases
            .OrderByDescending(item => item.Prerelease)
            .ThenByDescending(item => item.PublishedAt)
            .ToArray();
    }

    private static bool TryParseRelease(JsonElement element, out UpdateRelease? release)
    {
        release = null;
        if (element.ValueKind != JsonValueKind.Object) return false;
        string tag = GetString(element, "tag_name") ?? GetString(element, "tag") ?? "";
        if (string.IsNullOrWhiteSpace(tag)) return false;

        var assets = new List<UpdateAsset>();
        if (element.TryGetProperty("assets", out JsonElement assetsElement) &&
            assetsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assetsElement.EnumerateArray())
            {
                string name = GetString(asset, "name") ?? "";
                string url = GetString(asset, "browser_download_url") ?? GetString(asset, "url") ?? "";
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;
                assets.Add(new UpdateAsset(
                    name,
                    GetInt64(asset, "size"),
                    url,
                    GetString(asset, "digest") ?? "",
                    GetString(asset, "content_type") ?? "application/octet-stream"));
            }
        }

        release = new UpdateRelease(
            tag,
            GetString(element, "name") ?? tag,
            GetString(element, "body") ?? "",
            GetDateTimeOffset(element, "published_at") ?? DateTimeOffset.MinValue,
            GetString(element, "html_url") ?? "",
            element.TryGetProperty("prerelease", out JsonElement pre) && pre.ValueKind == JsonValueKind.True,
            assets);
        return true;
    }

    private static string? GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static long GetInt64(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) &&
           value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long result) ? result : 0;

    private static DateTimeOffset? GetDateTimeOffset(JsonElement element, string name)
    {
        string? text = GetString(element, name);
        if (string.IsNullOrWhiteSpace(text)) return null;
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTimeOffset result)
            ? result : null;
    }

    /// <summary>
    /// 从 release 里挑更新包：优先 assetPrefix + win-x64 + .zip，其次任意 win-x64 .zip，最后任意 .zip。
    /// 明确排除符号包与源码包。
    /// </summary>
    public static UpdateAsset? SelectPackage(UpdateRelease release, string? assetPrefix)
    {
        var candidates = release.Assets
            .Where(asset => !IsExcluded(asset.Name))
            .Where(asset => asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (candidates.Length == 0) return null;

        if (!string.IsNullOrWhiteSpace(assetPrefix))
        {
            UpdateAsset? prefixed = candidates.FirstOrDefault(a =>
                a.Name.StartsWith(assetPrefix.Trim(), StringComparison.OrdinalIgnoreCase));
            if (prefixed is not null) return prefixed;
        }
        UpdateAsset? winX64 = candidates.FirstOrDefault(a =>
            a.Name.Contains("win-x64", StringComparison.OrdinalIgnoreCase) ||
            a.Name.Contains("windows-x64", StringComparison.OrdinalIgnoreCase));
        return winX64 ?? candidates[0];
    }

    private static bool IsExcluded(string name)
        => name.Contains("symbols", StringComparison.OrdinalIgnoreCase) ||
           name.Contains("source", StringComparison.OrdinalIgnoreCase) ||
           name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase);

    /// <summary>把 tag（v1.2.3 / 1.2.3 / release-1.2）规范化成可比较的版本。</summary>
    public static Version? ParseVersion(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string text = tag.Trim().TrimStart('v', 'V');
        int dash = text.IndexOfAny(new[] { '-', '+' });
        if (dash > 0) text = text[..dash];
        return Version.TryParse(text, out Version? version) ? version : null;
    }

    /// <summary>latest 是否比 current 新；无法解析版本时返回 false。</summary>
    public static bool IsNewer(Version? latest, Version? current)
    {
        if (latest is null || current is null) return false;
        return latest > current;
    }

    /// <summary>从 GitHub 的 digest 字段（sha256:xxx）取出十六进制摘要；无 digest 返回 null。</summary>
    public static string? GetSha256(UpdateAsset asset)
    {
        if (string.IsNullOrWhiteSpace(asset.Digest)) return null;
        const string prefix = "sha256:";
        string digest = asset.Digest.Trim();
        return digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? digest[prefix.Length..] : null;
    }
}

/// <summary>更新源返回的、可直接展示给用户的错误。</summary>
public sealed class UpdateSourceException : Exception
{
    public UpdateSourceException(string message) : base(message) { }
    public UpdateSourceException(string message, Exception inner) : base(message, inner) { }
}
