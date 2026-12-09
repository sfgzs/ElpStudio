using System.Text.Json.Serialization;

namespace EplStudio.Update;

/// <summary>update.json 的根结构。</summary>
public sealed class UpdateOptions
{
    [JsonPropertyName("updateSource")]
    public string UpdateSource { get; set; } = "github";

    [JsonPropertyName("checkOnStartup")]
    public bool CheckOnStartup { get; set; } = true;

    [JsonPropertyName("allowManualCheck")]
    public bool AllowManualCheck { get; set; } = true;

    [JsonPropertyName("askBeforeClosing")]
    public bool AskBeforeClosing { get; set; } = true;

    /// <summary>Ed25519 公钥（base64）。GitHub 更新链路使用 assets 的 sha256 digest，此字段保留给 custom 源。</summary>
    [JsonPropertyName("ed25519PublicKey")]
    public string Ed25519PublicKey { get; set; } = "";

    [JsonPropertyName("github")]
    public GitHubSource? GitHub { get; set; }

    [JsonPropertyName("custom")]
    public CustomSource? Custom { get; set; }
}

/// <summary>GitHub 更新源：直接读 Releases API，不需要 appcast.xml。</summary>
public sealed class GitHubSource
{
    [JsonPropertyName("owner")] public string Owner { get; set; } = "";
    [JsonPropertyName("repo")] public string Repo { get; set; } = "EplStudio";

    /// <summary>Asset 文件名前缀，用于从多个资产中定位更新包；为空时按 .zip + win-x64 规则猜测。</summary>
    [JsonPropertyName("assetPrefix")] public string AssetPrefix { get; set; } = "EplStudio";

    /// <summary>是否包含预发布版本。默认 false，与 /releases/latest 行为一致。</summary>
    [JsonPropertyName("includePrerelease")] public bool IncludePrerelease { get; set; } = false;
}

/// <summary>自建服务器更新源：保留兼容，指向一个返回同名 JSON 的地址。</summary>
public sealed class CustomSource
{
    [JsonPropertyName("latestJsonUrl")] public string LatestJsonUrl { get; set; } = "";
}

/// <summary>GitHub Release 或一个兼容 JSON 的精简表示。</summary>
public sealed record UpdateRelease(
    string TagName,
    string Name,
    string Body,
    DateTimeOffset PublishedAt,
    string HtmlUrl,
    bool Prerelease,
    IReadOnlyList<UpdateAsset> Assets);

/// <summary>Release 中的一个下载资产。</summary>
public sealed record UpdateAsset(
    string Name,
    long Size,
    string DownloadUrl,
    string Digest,
    string ContentType);

/// <summary>版本检查结果。</summary>
public sealed record UpdateCheckResult(
    bool IsAvailable,
    string Reason,
    UpdateRelease? Latest,
    UpdateAsset? Package,
    Version? LatestVersion,
    Version? CurrentVersion);
