using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EplStudio.App;

public sealed class ToolboxPluginManifest
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string Homepage { get; set; } = "";
    public List<ToolboxPluginTool> Tools { get; set; } = new();
}

public sealed class ToolboxPluginTool
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Category { get; set; } = "插件";
    public string Description { get; set; } = "";
    public string Glyph { get; set; } = "✦";
    public string? Text { get; set; }
    public string? Items { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
    public int? IntervalMs { get; set; }
    public string? RemoteAddress { get; set; }
    public int? Port { get; set; }
    public int? TimeoutMs { get; set; }
    public string? DirectoryPath { get; set; }
    public string? WatcherFilter { get; set; }
    public bool? IncludeSubdirectories { get; set; }
    public string? Usage { get; set; }
    public string? CodeTemplate { get; set; }
}

public sealed record ToolboxPluginContribution(ToolboxPluginManifest Manifest, string ManifestPath);

public static class ToolboxPluginCatalog
{
    public const string ManifestExtension = ".epltoolbox.json";
    public const int MaximumManifestBytes = 256 * 1024;
    private const int MaximumPlugins = 100;
    private const int MaximumToolsPerPlugin = 50;
    private static readonly Regex IdentifierPattern = new("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$", RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static ToolboxPluginManifest ReadManifest(string path, IReadOnlySet<string> supportedTypes)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
            throw new FileNotFoundException("找不到插件清单。", path);
        if (file.Length > MaximumManifestBytes)
            throw new InvalidDataException($"插件清单超过 {MaximumManifestBytes / 1024} KB 限制。");

        ToolboxPluginManifest manifest;
        using (FileStream stream = file.OpenRead())
            manifest = JsonSerializer.Deserialize<ToolboxPluginManifest>(stream, JsonOptions)
                ?? throw new InvalidDataException("插件清单内容为空。");

        ValidateManifest(manifest, supportedTypes);
        return manifest;
    }

    public static void Uninstall(string manifestPath, string backupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);

        string manifestFullPath = Path.GetFullPath(manifestPath);
        string backupFullPath = Path.GetFullPath(backupPath);
        if (!manifestFullPath.EndsWith(ManifestExtension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("卸载目标必须是插件清单。", nameof(manifestPath));
        if (!backupFullPath.EndsWith(".epltoolbox.backup.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("备份目标必须是插件备份清单。", nameof(backupPath));

        if (!string.Equals(Path.GetDirectoryName(manifestFullPath), Path.GetDirectoryName(backupFullPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("插件清单和备份必须位于同一目录。");

        if (File.Exists(backupFullPath)) File.Delete(backupFullPath);
        if (File.Exists(manifestFullPath)) File.Delete(manifestFullPath);
    }

    public static int CompareVersions(string left, string right)
    {
        if (!Version.TryParse(left?.Trim(), out Version? leftVersion) || !Version.TryParse(right?.Trim(), out Version? rightVersion))
            throw new ArgumentException("版本号必须为由数字组成的有效版本号。");
        return leftVersion.CompareTo(rightVersion);
    }

    public static (IReadOnlyList<ToolboxPluginContribution> Plugins, IReadOnlyList<string> Errors) LoadDirectory(
        string directory, IReadOnlySet<string> supportedTypes)
    {
        Directory.CreateDirectory(directory);
        string[] paths = Directory.EnumerateFiles(directory, "*" + ManifestExtension, SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Take(MaximumPlugins + 1)
            .ToArray();
        var plugins = new List<ToolboxPluginContribution>();
        var errors = new List<string>();
        if (paths.Length > MaximumPlugins)
            errors.Add($"插件目录最多允许 {MaximumPlugins} 个清单；超出的清单不会加载。");

        var pluginIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths.Take(MaximumPlugins))
        {
            try
            {
                ToolboxPluginManifest manifest = ReadManifest(path, supportedTypes);
                if (!pluginIds.Add(manifest.Id))
                    throw new InvalidDataException($"插件 ID“{manifest.Id}”重复。");
                plugins.Add(new ToolboxPluginContribution(manifest, path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
            {
                errors.Add($"{Path.GetFileName(path)}：{ex.Message}");
            }
        }

        return (plugins, errors);
    }

    private static void ValidateManifest(ToolboxPluginManifest manifest, IReadOnlySet<string> supportedTypes)
    {
        if (manifest.SchemaVersion != 1)
            throw new InvalidDataException($"不支持的 schemaVersion：{manifest.SchemaVersion}，当前仅支持 1。");
        RequireIdentifier(manifest.Id, "插件 id");
        RequireText(manifest.Name, "插件 name", 100);
        RequireText(manifest.Version, "插件 version", 40);
        if (!Version.TryParse(manifest.Version.Trim(), out _))
            throw new InvalidDataException("插件 version 必须是由最多四段数字组成的版本号，例如 1.0.0。");
        RequireText(manifest.Author, "插件 author", 100, allowEmpty: true);
        RequireText(manifest.Description, "插件 description", 1000, allowEmpty: true);
        RequireText(manifest.Homepage, "插件 homepage", 2048, allowEmpty: true);
        if (manifest.Homepage.Length > 0 &&
            (!Uri.TryCreate(manifest.Homepage, UriKind.Absolute, out Uri? homepage) ||
             homepage is null || (homepage.Scheme != Uri.UriSchemeHttp && homepage.Scheme != Uri.UriSchemeHttps)))
            throw new InvalidDataException("插件 homepage 必须是有效的 HTTP 或 HTTPS 地址。");
        if (manifest.Tools is null || manifest.Tools.Count is < 1 or > MaximumToolsPerPlugin)
            throw new InvalidDataException($"插件必须包含 1 到 {MaximumToolsPerPlugin} 个工具项。");

        var toolIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ToolboxPluginTool tool in manifest.Tools)
        {
            if (tool is null)
                throw new InvalidDataException("工具项不能为 null。");
            RequireIdentifier(tool.Id, "工具 id");
            if (!toolIds.Add(tool.Id))
                throw new InvalidDataException($"工具 id“{tool.Id}”重复。");
            RequireText(tool.Name, "工具 name", 100);
            RequireText(tool.Category, "工具 category", 64);
            RequireText(tool.Description, "工具 description", 500, allowEmpty: true);
            RequireText(tool.Glyph, "工具 glyph", 8, allowEmpty: true);
            if (string.IsNullOrWhiteSpace(tool.Type) || !supportedTypes.Contains(tool.Type))
                throw new InvalidDataException($"工具“{tool.Name}”使用了不支持的控件类型“{tool.Type}”。插件只能基于 IDE 已支持的控件类型创建预设。");
            RequireText(tool.Text, "工具 text", 2048, allowEmpty: true, allowNull: true);
            RequireText(tool.Items, "工具 items", 4096, allowEmpty: true, allowNull: true);
            ValidateDimension(tool.Width, "width", 1200);
            ValidateDimension(tool.Height, "height", 800);
            ValidateRange(tool.IntervalMs, "intervalMs", 1, 86_400_000);
            ValidateRange(tool.Port, "port", 1, 65535);
            ValidateRange(tool.TimeoutMs, "timeoutMs", 1, 600_000);
            RequireText(tool.RemoteAddress, "remoteAddress", 255, allowEmpty: false, allowNull: true);
            RequireText(tool.DirectoryPath, "directoryPath", 1024, allowEmpty: false, allowNull: true);
            RequireText(tool.WatcherFilter, "watcherFilter", 256, allowEmpty: false, allowNull: true);
            RequireText(tool.Usage, "usage", 6000, allowEmpty: true, allowNull: true);
            RequireText(tool.CodeTemplate, "codeTemplate", 4096, allowEmpty: true, allowNull: true);
        }
    }

    private static void RequireIdentifier(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value) || !IdentifierPattern.IsMatch(value))
            throw new InvalidDataException($"{field} 必须以字母或数字开头，且仅包含字母、数字、点、下划线或连字符（最多 64 个字符）。");
    }

    private static void RequireText(string? value, string field, int maximumLength, bool allowEmpty = false, bool allowNull = false)
    {
        if ((value is null && !allowNull) ||
            (value is not null && ((!allowEmpty && string.IsNullOrWhiteSpace(value)) || value.Length > maximumLength)))
            throw new InvalidDataException($"{field} 不能为空，且长度不得超过 {maximumLength} 个字符。");
    }

    private static void ValidateDimension(double? value, string field, double maximum)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value.Value < 16 || value.Value > maximum))
            throw new InvalidDataException($"{field} 必须在 16 到 {maximum} 之间。");
    }

    private static void ValidateRange(int? value, string field, int minimum, int maximum)
    {
        if (value.HasValue && (value.Value < minimum || value.Value > maximum))
            throw new InvalidDataException($"{field} 必须在 {minimum} 到 {maximum} 之间。");
    }
}
