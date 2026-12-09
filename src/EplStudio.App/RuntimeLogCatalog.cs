using System.IO;
using System.Text;

namespace EplStudio.App;

internal sealed record RuntimeLogEntry(string FileName, DateTime LastWriteTimeUtc, long Length)
{
    public override string ToString() => $"{LastWriteTimeUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}  {FileName}  ({Length:N0} 字节)";
}

internal static class RuntimeLogCatalog
{
    public const int MaximumLogCount = 100;
    public const int MaximumReadBytes = 4 * 1024 * 1024;

    public static IReadOnlyList<RuntimeLogEntry> List(string directory, int maxCount = MaximumLogCount)
    {
        if (maxCount is < 1 or > MaximumLogCount)
            throw new ArgumentOutOfRangeException(nameof(maxCount), $"日志数量上限必须在 1 到 {MaximumLogCount} 之间。");
        if (!Directory.Exists(directory)) return Array.Empty<RuntimeLogEntry>();

        return Directory.EnumerateFiles(directory, "*.log", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Where(file => !file.Attributes.HasFlag(FileAttributes.Directory))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Take(maxCount)
            .Select(file => new RuntimeLogEntry(file.Name, file.LastWriteTimeUtc, file.Length))
            .ToArray();
    }

    public static string Read(string directory, string fileName, int maxBytes = MaximumReadBytes)
    {
        if (maxBytes is < 1 or > MaximumReadBytes)
            throw new ArgumentOutOfRangeException(nameof(maxBytes), $"单个日志读取上限必须在 1 到 {MaximumReadBytes} 字节之间。");
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or ".." ||
            !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(fileName), ".log", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("日志文件名必须是日志目录中的 .log 文件名。", nameof(fileName));

        string root = Path.GetFullPath(directory);
        string path = Path.GetFullPath(Path.Combine(root, fileName));
        string rootPrefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootPrefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ArgumentException("日志文件必须位于日志目录内。", nameof(fileName));

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long skippedBytes = Math.Max(0, stream.Length - maxBytes);
        stream.Position = skippedBytes;
        byte[] content = new byte[checked((int)(stream.Length - skippedBytes))];
        int read = 0;
        while (read < content.Length)
        {
            int count = stream.Read(content, read, content.Length - read);
            if (count == 0) break;
            read += count;
        }

        string text = Encoding.UTF8.GetString(content, 0, read);
        return skippedBytes == 0 ? text : $"[日志较大，仅显示末尾 {read:N0} 字节；已跳过 {skippedBytes:N0} 字节]{Environment.NewLine}{text}";
    }
}
