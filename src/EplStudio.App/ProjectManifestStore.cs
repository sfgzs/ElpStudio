using System.IO;
using System.Text;
using System.Text.Json;

namespace EplStudio.App;

internal static class ProjectManifestStore
{
    public const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    public static EplProject Read(string path)
    {
        string contents = File.ReadAllText(path, Encoding.UTF8);
        using JsonDocument document = JsonDocument.Parse(contents);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("工程文件内容为空或 JSON 根节点不是工程对象。");
        bool HasProperty(string name) => document.RootElement.EnumerateObject()
            .Any(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (!HasProperty(nameof(EplProject.Name)) || !HasProperty(nameof(EplProject.EntryFile)))
            throw new InvalidDataException("工程文件缺少必需字段 Name 或 EntryFile。请修复 project.json 后重试。");

        EplProject project = JsonSerializer.Deserialize<EplProject>(contents, ReadOptions)
            ?? throw new InvalidDataException("工程文件内容为空或 JSON 根节点不是工程对象。");
        if (project.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"不支持的工程 schemaVersion：{project.SchemaVersion}；当前支持版本为 {CurrentSchemaVersion}。请使用兼容版本打开或升级工程文件。");
        if (string.IsNullOrWhiteSpace(project.Name))
            throw new InvalidDataException("工程文件缺少有效的 Name。请修复 project.json 后重试。");
        if (string.IsNullOrWhiteSpace(project.EntryFile))
            throw new InvalidDataException("工程文件缺少有效的 EntryFile。请修复 project.json 后重试。");
        string projectDirectory = Path.GetFullPath(Path.GetDirectoryName(path)!);
        string projectPrefix = projectDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string entryPath = Path.GetFullPath(Path.Combine(projectDirectory, project.EntryFile));
        if (!entryPath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("工程文件的 EntryFile 必须位于工程目录内。请修复 project.json 后重试。");
        return project;
    }

    public static void Write(string path, EplProject project, JsonSerializerOptions options)
    {
        project.SchemaVersion = CurrentSchemaVersion;
        WriteAtomically(path, JsonSerializer.Serialize(project, options));
    }

    public static void WriteAtomically(string path, string contents, Encoding? encoding = null)
    {
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("无法确定工程文件的保存目录。");
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(temporaryPath, contents, encoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temporaryPath, fullPath, overwrite: true);
    }
}
