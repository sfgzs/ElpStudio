using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace EplStudio.Runtime;

public sealed class FileManagerComponent
{
    private const string FileBackupManifestEntryName = ".eplstudio-backup-manifest.json";
    private const int FileBackupMaxFiles = 1000;
    private const int FileBackupMaxDirectories = 1000;
    private const long FileBackupMaxFileBytes = 64L * 1024 * 1024;
    private const long FileBackupMaxTotalBytes = 256L * 1024 * 1024;
    private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private string _baseDirectory = string.Empty;

    private sealed record FileBackupManifest(List<FileBackupManifestEntry> Files, List<string> Directories);
    private sealed record FileBackupManifestEntry(string Path, long Length, string Sha256);
    private sealed record ValidatedFileBackup(List<FileBackupManifestEntry> Files, List<string> Directories);

    static FileManagerComponent() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public FileManagerComponent(string baseDirectory)
    {
        BaseDirectory = baseDirectory;
    }

    public string BaseDirectory
    {
        get => _baseDirectory;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("文件管理器根目录不能为空。", nameof(value));
            _baseDirectory = Path.GetFullPath(Path.IsPathRooted(value) ? value : Path.Combine(AppContext.BaseDirectory, value));
        }
    }

    public bool FileExists(string path) => File.Exists(ResolvePath(path));

    public bool DirectoryExists(string path = ".") => Directory.Exists(ResolvePath(path));

    public string ReadText(string path, string encodingName = "UTF-8")
    {
        string fullPath = ResolvePath(path);
        Encoding encoding = GetEncoding(encodingName);
        using var reader = new StreamReader(fullPath, encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    public void WriteText(string path, string content, string encodingName = "UTF-8")
    {
        ArgumentNullException.ThrowIfNull(content);
        File.WriteAllText(ResolvePath(path), content, GetEncoding(encodingName));
    }

    public List<string[]> ReadCsv(string path, string encodingName = "UTF-8") =>
        ParseCsv(ReadText(path, encodingName));

    public List<string[]> ReadCsvBounded(string path, int maxRows, string encodingName = "UTF-8")
    {
        if (maxRows is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "CSV 行数上限必须在 1 到 10000 之间。");

        string fullPath = ResolvePath(path);
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > 16L * 1024 * 1024)
            throw new InvalidDataException("CSV 文件超过 16 MiB 安全读取上限。");
        using var reader = new StreamReader(stream, GetEncoding(encodingName), detectEncodingFromByteOrderMarks: true);
        List<string[]> rows = ParseCsv(reader.ReadToEnd());
        if (rows.Count > maxRows + 1)
            throw new InvalidDataException($"CSV 数据行超过限制 {maxRows}。");
        if (rows.Any(row => row.Length is < 1 or > 256))
            throw new InvalidDataException("CSV 每行必须包含 1 到 256 列。");
        return rows;
    }

    public string ReadIniValue(string path, string section, string key, string defaultValue = "", string encodingName = "UTF-8")
    {
        ValidateIniSectionAndKey(section, key);
        string[] lines = File.ReadAllLines(ResolvePath(path), GetEncoding(encodingName));
        string currentSection = string.Empty;
        string? value = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                currentSection = line[1..^1].Trim();
                if (currentSection.Length == 0)
                    throw new FormatException($"INI 第 {i + 1} 行的节名称不能为空。");
                continue;
            }

            int separator = line.IndexOf('=');
            if (separator <= 0)
                throw new FormatException($"INI 第 {i + 1} 行必须使用“键=值”格式。");
            if (string.Equals(currentSection, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(line[..separator].Trim(), key, StringComparison.OrdinalIgnoreCase))
                value = line[(separator + 1)..].Trim();
        }
        return value ?? defaultValue;
    }

    public string ReadJsonValue(string path, string key, string defaultValue = "", string encodingName = "UTF-8")
    {
        ValidateJsonKey(key);
        JsonObject document = ReadJsonObject(path, encodingName);
        if (!document.TryGetPropertyValue(key, out JsonNode? value) || value is null)
            return defaultValue;
        if (value is JsonValue jsonValue && jsonValue.TryGetValue(out string? stringValue))
            return stringValue;
        return value.ToJsonString();
    }

    public void WriteJsonValue(string path, string key, string value, string encodingName = "UTF-8")
    {
        ValidateJsonKey(key);
        ArgumentNullException.ThrowIfNull(value);
        JsonObject document = File.Exists(ResolvePath(path))
            ? ReadJsonObject(path, encodingName)
            : new JsonObject();
        document[key] = JsonValue.Create(value);
        WriteJsonObjectAtomically(path, document, encodingName);
    }

    public string ReadXmlElementValue(string path, string elementName, string defaultValue = "", string encodingName = "UTF-8")
    {
        ValidateXmlElementName(elementName);
        XDocument document = ReadXmlDocument(path, encodingName);
        XElement? element = document.Root?.Element(elementName);
        return element?.Value ?? defaultValue;
    }

    public void WriteXmlElementValue(string path, string elementName, string value, string encodingName = "UTF-8")
    {
        ValidateXmlElementName(elementName);
        ArgumentNullException.ThrowIfNull(value);
        string destination = ResolvePath(path);
        XDocument document = File.Exists(destination)
            ? ReadXmlDocument(path, encodingName)
            : new XDocument(new XElement("Settings"));
        XElement root = document.Root ?? throw new FormatException("XML 配置必须包含根元素。");
        XElement? element = root.Element(elementName);
        if (element is null)
            root.Add(new XElement(elementName, value));
        else
        {
            element.RemoveNodes();
            element.Value = value;
        }
        WriteXmlDocumentAtomically(path, document, encodingName);
    }

    public void WriteIniValue(string path, string section, string key, string value, string encodingName = "UTF-8")
    {
        ValidateIniSectionAndKey(section, key);
        ArgumentNullException.ThrowIfNull(value);
        if (value.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("INI 单行值不能包含换行符。", nameof(value));

        string destination = ResolvePath(path);
        Encoding encoding = GetEncoding(encodingName);
        List<string> lines = File.Exists(destination)
            ? File.ReadAllLines(destination, encoding).ToList()
            : new List<string>();
        int sectionHeader = -1;
        int sectionEnd = lines.Count;
        int matchingKey = -1;
        string currentSection = string.Empty;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                currentSection = line[1..^1].Trim();
                if (currentSection.Length == 0)
                    throw new FormatException($"INI 第 {i + 1} 行的节名称不能为空。");
                if (string.Equals(currentSection, section, StringComparison.OrdinalIgnoreCase))
                {
                    sectionHeader = i;
                    sectionEnd = lines.Count;
                    matchingKey = -1;
                }
                else if (sectionHeader >= 0 && sectionEnd == lines.Count)
                {
                    sectionEnd = i;
                }
                continue;
            }

            int separator = line.IndexOf('=');
            if (separator <= 0)
                throw new FormatException($"INI 第 {i + 1} 行必须使用“键=值”格式。");
            if (string.Equals(currentSection, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(line[..separator].Trim(), key, StringComparison.OrdinalIgnoreCase))
                matchingKey = i;
        }

        if (matchingKey >= 0)
        {
            string originalKey = lines[matchingKey][..(lines[matchingKey].IndexOf('='))].Trim();
            lines[matchingKey] = $"{originalKey}={value}";
        }
        else if (sectionHeader >= 0)
        {
            lines.Insert(sectionEnd, $"{key}={value}");
        }
        else
        {
            if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1])) lines.Add(string.Empty);
            lines.Add($"[{section}]");
            lines.Add($"{key}={value}");
        }

        string parentDirectory = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parentDirectory);
        string temporaryPath = Path.Combine(parentDirectory, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllLines(temporaryPath, lines, encoding);
            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public void WriteCsv(string path, IEnumerable rows, string encodingName = "UTF-8")
    {
        ArgumentNullException.ThrowIfNull(rows);
        var content = new StringBuilder();
        foreach (object? row in rows)
        {
            if (row is not IEnumerable fields || row is string)
                throw new ArgumentException("CSV 每一行都必须是字段集合。", nameof(rows));

            bool firstField = true;
            foreach (object? field in fields)
            {
                if (!firstField) content.Append(',');
                AppendCsvField(content, Convert.ToString(field, CultureInfo.InvariantCulture) ?? string.Empty);
                firstField = false;
            }
            content.Append("\r\n");
        }

        string destination = ResolvePath(path);
        string temporaryPath = Path.Combine(Path.GetDirectoryName(destination)!, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, content.ToString(), GetEncoding(encodingName));
            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public void AppendText(string path, string content, string encodingName = "UTF-8")
    {
        ArgumentNullException.ThrowIfNull(content);
        File.AppendAllText(ResolvePath(path), content, GetEncoding(encodingName));
    }

    public byte[] ReadBytes(string path) => File.ReadAllBytes(ResolvePath(path));

    public void WriteBytes(string path, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        File.WriteAllBytes(ResolvePath(path), content);
    }

    public string GetSha256(string path)
    {
        using var stream = new FileStream(ResolvePath(path), FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    public string[] ListFiles(string directoryPath = ".", string searchPattern = "*", bool includeSubdirectories = false)
    {
        if (string.IsNullOrWhiteSpace(searchPattern))
            throw new ArgumentException("文件搜索模式不能为空。", nameof(searchPattern));
        string directory = ResolvePath(directoryPath);
        return Directory.EnumerateFiles(directory, searchPattern,
                includeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Select(ToRelativePath)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string[] ListDirectories(string directoryPath = ".", bool includeSubdirectories = false)
    {
        string directory = ResolvePath(directoryPath);
        return Directory.EnumerateDirectories(directory, "*",
                includeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Select(ToRelativePath)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public List<string[]> SearchTextFiles(
        string directoryPath,
        string searchPattern,
        string searchText,
        bool includeSubdirectories = false,
        string encodingName = "UTF-8",
        int maxResults = 500)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(searchPattern);
        ArgumentException.ThrowIfNullOrWhiteSpace(searchText);
        if (maxResults is < 1 or > 5000)
            throw new ArgumentOutOfRangeException(nameof(maxResults), "搜索结果上限必须在 1 到 5000 之间。");

        string searchRoot = ResolvePath(directoryPath);
        if (!Directory.Exists(searchRoot))
            throw new DirectoryNotFoundException($"搜索目录不存在：{directoryPath}");
        Encoding encoding = GetEncoding(encodingName);
        const long maxFileBytes = 4 * 1024 * 1024;
        const long maxTotalBytes = 64 * 1024 * 1024;
        const int maxDirectoryCount = 1000;
        var results = new List<string[]> { new[] { "文件路径", "行号", "匹配内容", "状态" } };
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(searchRoot);
        int scannedFileCount = 0;
        int scannedDirectoryCount = 0;
        long scannedByteCount = 0;
        bool truncated = false;

        while (pendingDirectories.TryPop(out string? currentDirectory))
        {
            if (++scannedDirectoryCount > maxDirectoryCount)
                throw new InvalidOperationException("文本搜索最多遍历 1000 个目录；请缩小搜索范围。");
            foreach (string filePath in Directory.EnumerateFiles(currentDirectory, searchPattern, SearchOption.TopDirectoryOnly))
            {
                if (++scannedFileCount > 1000)
                    throw new InvalidOperationException("文本搜索最多扫描 1000 个文件；请缩小搜索范围或使用更精确的文件模式。");
                if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"文本搜索拒绝符号链接或重解析点：{ToRelativePath(filePath)}");
                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (fileStream.Length > maxFileBytes)
                    throw new IOException($"文本搜索拒绝超过 4 MiB 的文件：{ToRelativePath(filePath)}");
                scannedByteCount += fileStream.Length;
                if (scannedByteCount > maxTotalBytes)
                    throw new InvalidOperationException("文本搜索累计读取量最多为 64 MiB；请缩小搜索范围。");

                using var reader = new StreamReader(fileStream, encoding, detectEncodingFromByteOrderMarks: true);
                string? line;
                int lineNumber = 0;
                while ((line = reader.ReadLine()) is not null)
                {
                    lineNumber++;
                    if (!line.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (results.Count - 1 == maxResults)
                    {
                        truncated = true;
                        break;
                    }
                    results.Add([ToRelativePath(filePath), lineNumber.ToString(CultureInfo.InvariantCulture), line, "匹配"]);
                }
                if (truncated)
                    break;
            }
            if (truncated || !includeSubdirectories)
                break;

            foreach (string subdirectory in Directory.EnumerateDirectories(currentDirectory, "*", SearchOption.TopDirectoryOnly))
            {
                if ((File.GetAttributes(subdirectory) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"文本搜索拒绝穿过符号链接或目录联接：{ToRelativePath(subdirectory)}");
                pendingDirectories.Push(subdirectory);
            }
        }

        if (truncated)
            results.Add([string.Empty, string.Empty, string.Empty, $"达到 {maxResults} 条结果上限；结果可能不完整。"]);
        return results;
    }

    public List<string[]> FindDuplicateFiles(
        string directoryPath,
        string searchPattern = "*",
        bool includeSubdirectories = false,
        int maxFiles = 1000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(searchPattern);
        if (maxFiles is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(maxFiles), "重复文件扫描上限必须在 1 到 1000 之间。");

        string searchRoot = ResolvePath(directoryPath);
        if (!Directory.Exists(searchRoot))
            throw new DirectoryNotFoundException($"重复文件扫描目录不存在：{directoryPath}");

        const long maxFileBytes = 64 * 1024 * 1024;
        const long maxTotalBytes = 256 * 1024 * 1024;
        var files = new List<(string Path, string RelativePath, long Length, string Hash)>();
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(searchRoot);
        int directoryCount = 0;
        long totalBytes = 0;

        while (pendingDirectories.TryPop(out string? currentDirectory))
        {
            if (++directoryCount > 1000)
                throw new InvalidOperationException("重复文件扫描最多遍历 1000 个目录；请缩小搜索范围。");

            foreach (string filePath in Directory.EnumerateFiles(currentDirectory, searchPattern, SearchOption.TopDirectoryOnly))
            {
                if (files.Count >= maxFiles)
                    throw new InvalidOperationException($"重复文件扫描超过 {maxFiles} 个文件上限；请缩小搜索范围。");
                if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"重复文件扫描拒绝符号链接或重解析点：{ToRelativePath(filePath)}");

                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                long length = stream.Length;
                if (length > maxFileBytes)
                    throw new IOException($"重复文件扫描拒绝超过 64 MiB 的文件：{ToRelativePath(filePath)}");
                totalBytes += length;
                if (totalBytes > maxTotalBytes)
                    throw new InvalidOperationException("重复文件扫描累计读取量最多为 256 MiB；请缩小搜索范围。");

                string hash = Convert.ToHexString(SHA256.HashData(stream));
                files.Add((filePath, ToRelativePath(filePath), length, hash));
            }

            if (!includeSubdirectories)
                continue;
            foreach (string subdirectory in Directory.EnumerateDirectories(currentDirectory, "*", SearchOption.TopDirectoryOnly))
            {
                if ((File.GetAttributes(subdirectory) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"重复文件扫描拒绝穿过符号链接或目录联接：{ToRelativePath(subdirectory)}");
                pendingDirectories.Push(subdirectory);
            }
        }

        var duplicateGroups = files
            .GroupBy(file => (file.Length, file.Hash))
            .Where(group => group.Count() > 1)
            .ToDictionary(group => group.Key, group => group.Select(file => file.RelativePath)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.Ordinal).ToArray());
        var results = new List<string[]> { new[] { "文件路径", "大小字节", "SHA256", "判定" } };
        foreach ((string path, string relativePath, long length, string hash) in files
                     .OrderBy(file => file.RelativePath, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(file => file.RelativePath, StringComparer.Ordinal))
        {
            string status = "唯一";
            if (duplicateGroups.TryGetValue((length, hash), out string[]? groupPaths))
                status = string.Equals(relativePath, groupPaths[0], PathComparison) ? "保留候选" : "重复候选";
            results.Add([relativePath, length.ToString(CultureInfo.InvariantCulture), hash, status]);
        }
        return results;
    }

    public long GetFileLength(string path) => new FileInfo(ResolvePath(path)).Length;

    public long GetTotalDiskSpace()
    {
        string volumeRoot = Path.GetPathRoot(_baseDirectory)
            ?? throw new IOException("无法确定文件管理器根目录所在的卷。");
        var drive = new DriveInfo(volumeRoot);
        if (!drive.IsReady)
            throw new IOException($"文件管理器所在的卷当前不可用：{volumeRoot}");
        return drive.TotalSize;
    }

    public long GetAvailableFreeSpace()
    {
        string volumeRoot = Path.GetPathRoot(_baseDirectory)
            ?? throw new IOException("无法确定文件管理器根目录所在的卷。");
        var drive = new DriveInfo(volumeRoot);
        if (!drive.IsReady)
            throw new IOException($"文件管理器所在的卷当前不可用：{volumeRoot}");
        return drive.AvailableFreeSpace;
    }

    public DateTime GetLastWriteTimeUtc(string path) => File.GetLastWriteTimeUtc(ResolvePath(path));

    public void CreateDirectory(string path = ".") => Directory.CreateDirectory(ResolvePath(path));

    public void CopyFile(string sourcePath, string destinationPath, bool overwrite = false) =>
        File.Copy(ResolvePath(sourcePath), ResolvePath(destinationPath), overwrite);

    public void MoveFile(string sourcePath, string destinationPath, bool overwrite = false) =>
        File.Move(ResolvePath(sourcePath), ResolvePath(destinationPath), overwrite);

    public List<string[]> PreviewFilesByExtension(IEnumerable sourcePaths, string destinationDirectoryPath)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        _ = ResolvePath(destinationDirectoryPath);
        var report = new List<string[]> { new[] { "源路径", "分类目录", "目标路径", "状态", "SHA256" } };
        var destinations = new HashSet<string>(PathComparer);
        foreach (object? item in sourcePaths)
        {
            if (report.Count - 1 >= 1000)
                throw new ArgumentOutOfRangeException(nameof(sourcePaths), "单次文件分类最多允许 1000 个文件。");
            if (item is not string sourceRelativePath || string.IsNullOrWhiteSpace(sourceRelativePath))
                throw new ArgumentException("分类源路径必须是非空相对路径文本。", nameof(sourcePaths));

            string source = ResolvePath(sourceRelativePath);
            if (!File.Exists(source))
                throw new FileNotFoundException($"分类源文件不存在：{sourceRelativePath}", source);
            if ((File.GetAttributes(source) & FileAttributes.Directory) != 0)
                throw new ArgumentException($"分类源必须是文件：{sourceRelativePath}", nameof(sourcePaths));

            string category = GetFileCategory(source);
            string relativeDestination = Path.Combine(destinationDirectoryPath, category, Path.GetFileName(source));
            string destination = ResolvePath(relativeDestination);
            string status = !destinations.Add(destination)
                ? "跳过：批次内目标重名"
                : File.Exists(destination) || Directory.Exists(destination)
                    ? "跳过：目标已存在"
                    : "可复制";
            report.Add([sourceRelativePath, category, ToRelativePath(destination), status, string.Empty]);
        }
        return report;
    }

    public List<string[]> CopyFilesByExtension(IEnumerable sourcePaths, string destinationDirectoryPath)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        string destinationRoot = ResolvePath(destinationDirectoryPath);
        List<string[]> report = PreviewFilesByExtension(sourcePaths, destinationDirectoryPath);
        var plans = new List<(string Source, string Destination, string RelativeSource, int ReportIndex)>();
        for (int reportIndex = 1; reportIndex < report.Count; reportIndex++)
        {
            if (report[reportIndex][3] != "可复制")
                continue;
            string source = ResolvePath(report[reportIndex][0]);
            string destination = ResolvePath(report[reportIndex][2]);
            plans.Add((source, destination, report[reportIndex][0], reportIndex));
        }
        if (plans.Count == 0)
            return report;

        Directory.CreateDirectory(destinationRoot);
        string stagingDirectory = Path.Combine(destinationRoot, $".batch-classify-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        var stagedFiles = new List<(string Staged, string Destination, int ReportIndex, string Hash)>();
        var createdDirectories = new HashSet<string>(PathComparer);
        try
        {
            for (int index = 0; index < plans.Count; index++)
            {
                (string source, string destination, string relativeSource, int reportIndex) = plans[index];
                if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"分类源文件是符号链接或重解析点：{relativeSource}");
                string stagedPath = Path.Combine(stagingDirectory, $"{index:D4}.tmp");
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
                using var stagedStream = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                string hash = Convert.ToHexString(SHA256.HashData(stagedStream));
                stagedFiles.Add((stagedPath, destination, reportIndex, hash));
            }

            var publishedFiles = new List<(string Path, string Hash)>();
            try
            {
                foreach ((string stagedPath, string destination, int reportIndex, string hash) in stagedFiles)
                {
                    string parentDirectory = Path.GetDirectoryName(destination)!;
                    if (!Directory.Exists(parentDirectory))
                        createdDirectories.Add(parentDirectory);
                    Directory.CreateDirectory(parentDirectory);
                    File.Move(stagedPath, destination);
                    publishedFiles.Add((destination, hash));
                }
            }
            catch (Exception publishException)
            {
                var rollbackExceptions = new List<Exception>();
                foreach ((string path, string hash) in publishedFiles.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (File.Exists(path) && GetSha256(ToRelativePath(path)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                            File.Delete(path);
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackExceptions.Add(rollbackException);
                    }
                }
                foreach (string directory in createdDirectories.OrderByDescending(path => path.Length))
                {
                    try
                    {
                        if (Directory.Exists(directory))
                            Directory.Delete(directory, recursive: false);
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackExceptions.Add(rollbackException);
                    }
                }
                if (rollbackExceptions.Count > 0)
                    throw new AggregateException("文件分类发布失败，且至少一个新文件或分类目录未能安全回滚。", [publishException, .. rollbackExceptions]);
                throw new IOException("文件分类发布失败；本批已发布文件已回滚。", publishException);
            }

            foreach ((string stagedPath, string destination, int reportIndex, string hash) in stagedFiles)
            {
                report[reportIndex][3] = "已复制";
                report[reportIndex][4] = hash;
            }
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }
        return report;
    }

    private static string GetFileCategory(string sourcePath)
    {
        string extension = Path.GetExtension(sourcePath);
        if (extension.Length == 0)
            return "无扩展名";
        string category = extension[1..].ToLowerInvariant();
        if (category.Length == 0)
            return "无扩展名";
        return category.All(character => char.IsLetterOrDigit(character) || character is '.' or '_' or '-')
            ? "扩展名_" + category
            : "其他格式";
    }

    public List<string[]> CopyFilesBatch(IEnumerable sourcePaths, string destinationDirectoryPath)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        string destinationDirectory = ResolvePath(destinationDirectoryPath);
        var report = new List<string[]> { new[] { "源路径", "目标路径", "状态", "SHA256" } };
        var plans = new List<(string Source, string Destination, string RelativeSource, string RelativeDestination, int ReportIndex)>();
        var plannedDestinations = new HashSet<string>(PathComparer);

        foreach (object? item in sourcePaths)
        {
            if (report.Count - 1 >= 1000)
                throw new ArgumentOutOfRangeException(nameof(sourcePaths), "单次批量复制最多允许 1000 个文件。");
            if (item is not string sourceRelativePath || string.IsNullOrWhiteSpace(sourceRelativePath))
                throw new ArgumentException("批量复制源路径必须是非空相对路径文本。", nameof(sourcePaths));

            string source = ResolvePath(sourceRelativePath);
            if (!File.Exists(source))
                throw new FileNotFoundException($"批量复制源文件不存在：{sourceRelativePath}", source);
            if ((File.GetAttributes(source) & FileAttributes.Directory) != 0)
                throw new ArgumentException($"批量复制源必须是文件：{sourceRelativePath}", nameof(sourcePaths));

            string relativeDestination = Path.Combine(destinationDirectoryPath, Path.GetFileName(source));
            string destination = ResolvePath(relativeDestination);
            string relativeDestinationPath = ToRelativePath(destination);
            int reportIndex = report.Count;
            report.Add([sourceRelativePath, relativeDestinationPath, "待复制", string.Empty]);
            if (!plannedDestinations.Add(destination))
            {
                report[reportIndex][2] = "跳过：批次内目标重名";
                continue;
            }
            if (File.Exists(destination) || Directory.Exists(destination))
            {
                report[reportIndex][2] = "跳过：目标已存在";
                continue;
            }
            plans.Add((source, destination, sourceRelativePath, relativeDestinationPath, reportIndex));
        }

        if (plans.Count == 0)
            return report;

        Directory.CreateDirectory(destinationDirectory);
        string stagingDirectory = Path.Combine(destinationDirectory, $".batch-copy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        var stagedFiles = new List<(string Staged, string Destination, string RelativeSource, string RelativeDestination, int ReportIndex, string Hash)>();
        try
        {
            foreach ((string source, string destination, string relativeSource, string relativeDestination, int reportIndex) in plans)
            {
                if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException($"批量复制源文件是符号链接或重解析点：{relativeSource}");
                string stagedPath = Path.Combine(stagingDirectory, Path.GetFileName(destination));
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
                using var stagedStream = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                string hash = Convert.ToHexString(SHA256.HashData(stagedStream));
                stagedFiles.Add((stagedPath, destination, relativeSource, relativeDestination, reportIndex, hash));
            }

            var publishedFiles = new List<(string Path, string Hash)>();
            try
            {
                foreach ((string stagedPath, string destination, string relativeSource, string relativeDestination, int reportIndex, string hash) in stagedFiles)
                {
                    File.Move(stagedPath, destination);
                    publishedFiles.Add((destination, hash));
                    report[reportIndex][2] = "已复制";
                    report[reportIndex][3] = hash;
                }
            }
            catch (Exception publishException)
            {
                var rollbackExceptions = new List<Exception>();
                foreach ((string path, string hash) in publishedFiles.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (File.Exists(path) && GetSha256(ToRelativePath(path)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                            File.Delete(path);
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackExceptions.Add(rollbackException);
                    }
                }
                if (rollbackExceptions.Count > 0)
                    throw new AggregateException("批量复制发布失败，且至少一个已发布文件未能安全回滚。", [publishException, .. rollbackExceptions]);
                throw new IOException("批量复制发布失败；本批已发布文件已回滚。", publishException);
            }
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }

        return report;
    }

    public List<string[]> MoveFilesBatch(IEnumerable sourcePaths, string destinationDirectoryPath)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        string destinationDirectory = ResolvePath(destinationDirectoryPath);
        var report = new List<string[]> { new[] { "源路径", "目标路径", "状态", "SHA256" } };
        var plans = new List<(string Source, string Destination, string RelativeSource, string RelativeDestination, int ReportIndex)>();
        var plannedDestinations = new HashSet<string>(PathComparer);

        foreach (object? item in sourcePaths)
        {
            if (report.Count - 1 >= 1000)
                throw new ArgumentOutOfRangeException(nameof(sourcePaths), "单次批量移动最多允许 1000 个文件。");
            if (item is not string sourceRelativePath || string.IsNullOrWhiteSpace(sourceRelativePath))
                throw new ArgumentException("批量移动源路径必须是非空相对路径文本。", nameof(sourcePaths));

            string source = ResolvePath(sourceRelativePath);
            if (!File.Exists(source))
                throw new FileNotFoundException($"批量移动源文件不存在：{sourceRelativePath}", source);
            if ((File.GetAttributes(source) & FileAttributes.Directory) != 0)
                throw new ArgumentException($"批量移动源必须是文件：{sourceRelativePath}", nameof(sourcePaths));

            string destination = ResolvePath(Path.Combine(destinationDirectoryPath, Path.GetFileName(source)));
            string relativeDestination = ToRelativePath(destination);
            int reportIndex = report.Count;
            report.Add([sourceRelativePath, relativeDestination, "待移动", string.Empty]);
            if (!plannedDestinations.Add(destination))
            {
                report[reportIndex][2] = "跳过：批次内目标重名";
                continue;
            }
            if (File.Exists(destination) || Directory.Exists(destination))
            {
                report[reportIndex][2] = "跳过：目标已存在";
                continue;
            }
            plans.Add((source, destination, sourceRelativePath, relativeDestination, reportIndex));
        }

        if (plans.Count == 0)
            return report;

        Directory.CreateDirectory(destinationDirectory);
        string stagingDirectory = Path.Combine(_baseDirectory, $".batch-move-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        var stagedFiles = new List<(string Staged, string Source, string Destination, int ReportIndex, string Hash)>();
        bool preserveStagingDirectory = false;
        try
        {
            try
            {
                foreach ((string source, string destination, string relativeSource, string relativeDestination, int reportIndex) in plans)
                {
                    if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                        throw new UnauthorizedAccessException($"批量移动源文件是符号链接或重解析点：{relativeSource}");
                    string stagedPath = Path.Combine(stagingDirectory, Path.GetFileName(source));
                    File.Move(source, stagedPath);
                    stagedFiles.Add((stagedPath, source, destination, reportIndex, string.Empty));
                    using var stagedStream = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    string hash = Convert.ToHexString(SHA256.HashData(stagedStream));
                    stagedFiles[^1] = (stagedPath, source, destination, reportIndex, hash);
                }
            }
            catch (Exception stagingException)
            {
                var rollbackExceptions = RestoreStagedFiles(stagedFiles);
                if (rollbackExceptions.Count > 0)
                {
                    preserveStagingDirectory = true;
                    throw new AggregateException($"批量移动暂存失败，且至少一个源文件未能恢复。请检查沙箱暂存目录 {ToRelativePath(stagingDirectory)}。", [stagingException, .. rollbackExceptions]);
                }
                throw new IOException("批量移动暂存失败；已暂存的源文件已恢复。", stagingException);
            }

            var publishedFiles = new List<(string Path, string Source, int ReportIndex, string Hash)>();
            try
            {
                foreach ((string stagedPath, string source, string destination, int reportIndex, string hash) in stagedFiles)
                {
                    File.Move(stagedPath, destination);
                    publishedFiles.Add((destination, source, reportIndex, hash));
                }
            }
            catch (Exception publishException)
            {
                var rollbackExceptions = new List<Exception>();
                foreach ((string path, string source, int reportIndex, string hash) in publishedFiles.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (!File.Exists(path) || !GetSha256(ToRelativePath(path)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                            throw new IOException($"目标文件缺失或内容已更改，无法安全恢复源文件：{ToRelativePath(path)}");
                        File.Move(path, source);
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackExceptions.Add(rollbackException);
                    }
                }
                rollbackExceptions.AddRange(RestoreStagedFiles(stagedFiles.Where(file => File.Exists(file.Staged)).ToList()));
                if (rollbackExceptions.Count > 0)
                {
                    preserveStagingDirectory = true;
                    throw new AggregateException($"批量移动发布失败，且至少一个文件未能安全恢复。请检查目标目录及沙箱暂存目录 {ToRelativePath(stagingDirectory)}。", [publishException, .. rollbackExceptions]);
                }
                throw new IOException("批量移动发布失败；本批源文件已恢复。", publishException);
            }

            foreach ((string stagedPath, string source, string destination, int reportIndex, string hash) in stagedFiles)
            {
                report[reportIndex][2] = "已移动";
                report[reportIndex][3] = hash;
            }
        }
        finally
        {
            if (!preserveStagingDirectory && Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }

        return report;
    }

    private static List<Exception> RestoreStagedFiles(
        IEnumerable<(string Staged, string Source, string Destination, int ReportIndex, string Hash)> stagedFiles)
    {
        var exceptions = new List<Exception>();
        foreach ((string stagedPath, string source, _, _, _) in stagedFiles.Reverse())
        {
            if (!File.Exists(stagedPath))
                continue;
            try
            {
                File.Move(stagedPath, source);
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }
        }
        return exceptions;
    }

    public void CreateZipFromDirectory(string sourceDirectoryPath, string archivePath, bool overwrite = false)
    {
        string sourceDirectory = ResolvePath(sourceDirectoryPath);
        string destinationArchive = ResolvePath(archivePath);
        if (!Directory.Exists(sourceDirectory))
            throw new DirectoryNotFoundException($"压缩源目录不存在：{sourceDirectoryPath}");
        if (IsPathWithin(destinationArchive, sourceDirectory))
            throw new ArgumentException("压缩文件不能放在待压缩目录内。", nameof(archivePath));
        if (Directory.Exists(destinationArchive))
            throw new IOException($"压缩目标是目录：{archivePath}");
        if (File.Exists(destinationArchive) && !overwrite)
            throw new IOException($"压缩文件已存在：{archivePath}");

        List<(string Path, bool IsDirectory)> entries = EnumerateWithoutReparsePoints(sourceDirectory);
        string destinationDirectory = Path.GetDirectoryName(destinationArchive)!;
        Directory.CreateDirectory(destinationDirectory);
        string temporaryArchive = Path.Combine(destinationDirectory, $".{Path.GetFileName(destinationArchive)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fileStream = new FileStream(temporaryArchive, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            {
                foreach ((string entryPath, bool isDirectory) in entries)
                {
                    string relativePath = Path.GetRelativePath(sourceDirectory, entryPath)
                        .Replace(Path.DirectorySeparatorChar, '/');
                    if (isDirectory)
                    {
                        archive.CreateEntry(relativePath.TrimEnd('/') + "/");
                        continue;
                    }

                    if ((File.GetAttributes(entryPath) & FileAttributes.ReparsePoint) != 0)
                        throw new UnauthorizedAccessException("压缩期间检测到符号链接或目录联接；操作已取消。");
                    ZipArchiveEntry entry = archive.CreateEntry(relativePath, CompressionLevel.Optimal);
                    using Stream source = new FileStream(entryPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    using Stream destination = entry.Open();
                    source.CopyTo(destination);
                }
            }
            File.Move(temporaryArchive, destinationArchive, overwrite);
        }
        finally
        {
            if (File.Exists(temporaryArchive))
                File.Delete(temporaryArchive);
        }
    }

    public void CreateVerifiedBackup(string sourceDirectoryPath, string archivePath)
    {
        string sourceDirectory = ResolvePath(sourceDirectoryPath);
        string destinationArchive = ResolvePath(archivePath);
        if (!Directory.Exists(sourceDirectory))
            throw new DirectoryNotFoundException($"备份源目录不存在：{sourceDirectoryPath}");
        if (IsPathWithin(destinationArchive, sourceDirectory))
            throw new ArgumentException("备份文件不能放在待备份目录内。", nameof(archivePath));
        if (Directory.Exists(destinationArchive) || File.Exists(destinationArchive))
            throw new IOException($"备份目标已存在；为避免覆盖，未修改目标：{archivePath}");

        List<(string Path, bool IsDirectory)> entries = EnumerateWithoutReparsePoints(sourceDirectory);
        List<string> files = entries.Where(entry => !entry.IsDirectory).Select(entry => entry.Path).ToList();
        int directoryCount = entries.Count(entry => entry.IsDirectory);
        if (files.Count > FileBackupMaxFiles || directoryCount > FileBackupMaxDirectories)
            throw new InvalidOperationException("安全备份最多包含 1000 个文件和 1000 个目录。");
        if (entries.Any(entry =>
        {
            string relativePath = Path.GetRelativePath(sourceDirectory, entry.Path).Replace(Path.DirectorySeparatorChar, '/');
            return relativePath.Equals(FileBackupManifestEntryName, StringComparison.OrdinalIgnoreCase) ||
                relativePath.StartsWith(FileBackupManifestEntryName + "/", StringComparison.OrdinalIgnoreCase);
        }))
            throw new IOException($"备份源目录不能包含保留路径：{FileBackupManifestEntryName}");

        string destinationDirectory = Path.GetDirectoryName(destinationArchive)!;
        Directory.CreateDirectory(destinationDirectory);
        string temporaryArchive = Path.Combine(destinationDirectory, $".{Path.GetFileName(destinationArchive)}.{Guid.NewGuid():N}.tmp");
        long totalBytes = 0;
        var manifestFiles = new List<FileBackupManifestEntry>(files.Count);
        var manifestDirectories = new List<string>(directoryCount);
        try
        {
            using (var fileStream = new FileStream(temporaryArchive, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            {
                foreach ((string entryPath, bool isDirectory) in entries)
                {
                    string relativePath = Path.GetRelativePath(sourceDirectory, entryPath).Replace(Path.DirectorySeparatorChar, '/');
                    ValidateBackupRelativePath(relativePath);
                    if (isDirectory)
                    {
                        if ((File.GetAttributes(entryPath) & FileAttributes.ReparsePoint) != 0)
                            throw new UnauthorizedAccessException("备份期间检测到符号链接或目录联接；操作已取消。");
                        archive.CreateEntry(relativePath.TrimEnd('/') + "/");
                        manifestDirectories.Add(relativePath);
                        continue;
                    }

                    string filePath = entryPath;
                    if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0)
                        throw new UnauthorizedAccessException("备份期间检测到符号链接或目录联接；操作已取消。");
                    var fileInfo = new FileInfo(filePath);
                    if (fileInfo.Length > FileBackupMaxFileBytes || totalBytes + fileInfo.Length > FileBackupMaxTotalBytes)
                        throw new IOException("安全备份超过单文件 64 MiB 或总计 256 MiB 的限制。");

                    ZipArchiveEntry entry = archive.CreateEntry(relativePath, CompressionLevel.Optimal);
                    using Stream source = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    using Stream destination = entry.Open();
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    byte[] buffer = new byte[81920];
                    long fileBytes = 0;
                    int bytesRead;
                    while ((bytesRead = source.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fileBytes += bytesRead;
                        totalBytes += bytesRead;
                        if (fileBytes > FileBackupMaxFileBytes || totalBytes > FileBackupMaxTotalBytes)
                            throw new IOException("安全备份超过单文件 64 MiB 或总计 256 MiB 的限制。");
                        destination.Write(buffer, 0, bytesRead);
                        hash.AppendData(buffer, 0, bytesRead);
                    }
                    manifestFiles.Add(new FileBackupManifestEntry(relativePath, fileBytes, Convert.ToHexString(hash.GetHashAndReset())));
                }

                byte[] manifestContent = JsonSerializer.SerializeToUtf8Bytes(new FileBackupManifest(manifestFiles, manifestDirectories));
                if (manifestContent.Length > 1024 * 1024)
                    throw new IOException("安全备份校验清单超过 1 MiB 限制。");
                ZipArchiveEntry manifestEntry = archive.CreateEntry(FileBackupManifestEntryName, CompressionLevel.Optimal);
                using Stream manifestStream = manifestEntry.Open();
                manifestStream.Write(manifestContent);
            }
            File.Move(temporaryArchive, destinationArchive);
        }
        finally
        {
            if (File.Exists(temporaryArchive))
                File.Delete(temporaryArchive);
        }
    }

    public List<string[]> VerifyFileBackup(string archivePath)
    {
        ValidatedFileBackup backup = ReadAndValidateFileBackup(ResolvePath(archivePath));
        var report = new List<string[]>(backup.Files.Count + 1) { new[] { "文件路径", "大小字节", "SHA256", "状态" } };
        report.AddRange(backup.Files.Select(file => new[] { file.Path.Replace('/', Path.DirectorySeparatorChar), file.Length.ToString(CultureInfo.InvariantCulture), file.Sha256, "校验通过" }));
        return report;
    }

    public List<string[]> RestoreFileBackup(string archivePath, string destinationDirectoryPath)
    {
        string sourceArchive = ResolvePath(archivePath);
        string destinationDirectory = ResolvePath(destinationDirectoryPath);
        if (!File.Exists(sourceArchive))
            throw new FileNotFoundException("安全备份文件不存在。", sourceArchive);
        if (PathEquals(destinationDirectory, _baseDirectory))
            throw new ArgumentException("不能将备份恢复到文件管理器根目录。", nameof(destinationDirectoryPath));
        if (Directory.Exists(destinationDirectory) || File.Exists(destinationDirectory))
            throw new IOException($"恢复目标已存在；为避免覆盖，未修改目标：{destinationDirectoryPath}");

        ValidatedFileBackup backup = ReadAndValidateFileBackup(sourceArchive);
        List<FileBackupManifestEntry> files = backup.Files;
        var expectedDirectories = backup.Directories.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string parentDirectory = Path.GetDirectoryName(destinationDirectory)!;
        Directory.CreateDirectory(parentDirectory);
        string stagingDirectory = Path.Combine(parentDirectory, $".{Path.GetFileName(destinationDirectory)}.restoring-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        try
        {
            var expectedFiles = files.ToDictionary(file => file.Path, StringComparer.OrdinalIgnoreCase);
            var restoredFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var restoredDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool manifestSeen = false;
            long restoredTotalBytes = 0;
            using (ZipArchive archive = ZipFile.OpenRead(sourceArchive))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.Equals(entry.FullName, FileBackupManifestEntryName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (manifestSeen)
                            throw new InvalidDataException("安全备份包含重复的校验清单。");
                        manifestSeen = true;
                        continue;
                    }
                    bool isDirectory = entry.FullName.EndsWith("/", StringComparison.Ordinal);
                    string relativePath = isDirectory ? entry.FullName[..^1] : entry.FullName;
                    ValidateBackupRelativePath(relativePath);
                    int unixFileType = (entry.ExternalAttributes >> 16) & 0xF000;
                    if ((entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 || unixFileType == 0xA000)
                        throw new InvalidDataException($"安全备份不允许包含链接：{relativePath}");
                    string targetPath = Path.Combine(stagingDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
                    if (isDirectory)
                    {
                        if (!expectedDirectories.Contains(relativePath) || !restoredDirectories.Add(relativePath))
                            throw new InvalidDataException($"安全备份恢复时发现清单外或重复目录：{relativePath}");
                        Directory.CreateDirectory(targetPath);
                        continue;
                    }
                    if (!expectedFiles.TryGetValue(relativePath, out FileBackupManifestEntry? expected) || !restoredFiles.Add(relativePath) || entry.Length != expected.Length)
                        throw new InvalidDataException($"安全备份恢复时发现清单外文件：{relativePath}");
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                    using Stream input = entry.Open();
                    using Stream output = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    byte[] buffer = new byte[81920];
                    long fileBytes = 0;
                    int bytesRead;
                    while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fileBytes += bytesRead;
                        restoredTotalBytes += bytesRead;
                        if (fileBytes > FileBackupMaxFileBytes || restoredTotalBytes > FileBackupMaxTotalBytes)
                            throw new InvalidDataException("安全备份实际展开数据超过大小限制。");
                        output.Write(buffer, 0, bytesRead);
                        hash.AppendData(buffer, 0, bytesRead);
                    }
                    if (fileBytes != expected.Length || !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), expected.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"恢复文件与备份校验清单不一致：{relativePath}");
                }
            }
            if (!manifestSeen || !restoredFiles.SetEquals(expectedFiles.Keys) || !restoredDirectories.SetEquals(expectedDirectories))
                throw new InvalidDataException("恢复时归档条目与已校验的文件/目录清单不一致。");
            List<(string Path, bool IsDirectory)> extractedEntries = EnumerateWithoutReparsePoints(stagingDirectory);
            List<string> extractedFiles = extractedEntries.Where(entry => !entry.IsDirectory).Select(entry => Path.GetRelativePath(stagingDirectory, entry.Path).Replace(Path.DirectorySeparatorChar, '/')).ToList();
            if (extractedFiles.Count != files.Count || !extractedFiles.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(files.Select(file => file.Path)))
                throw new InvalidDataException("安全备份恢复后的文件清单与校验清单不一致。");

            foreach (FileBackupManifestEntry file in files)
            {
                string restoredPath = Path.Combine(stagingDirectory, file.Path.Replace('/', Path.DirectorySeparatorChar));
                var info = new FileInfo(restoredPath);
                if (info.Length != file.Length || !string.Equals(GetSha256ForFullPath(restoredPath), file.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"恢复文件与备份校验清单不一致：{file.Path}");
            }

            Directory.Move(stagingDirectory, destinationDirectory);
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }

        var report = new List<string[]>(files.Count + 1) { new[] { "文件路径", "大小字节", "SHA256", "状态" } };
        report.AddRange(files.Select(file => new[] { file.Path.Replace('/', Path.DirectorySeparatorChar), file.Length.ToString(CultureInfo.InvariantCulture), file.Sha256, "已校验并恢复" }));
        return report;
    }

    private static ValidatedFileBackup ReadAndValidateFileBackup(string archivePath)
    {
        if (!File.Exists(archivePath))
            throw new FileNotFoundException("安全备份文件不存在。", archivePath);

        using var fileStream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read);
        if (archive.Entries.Count > FileBackupMaxFiles + FileBackupMaxDirectories + 1)
            throw new InvalidDataException("安全备份条目数量超过限制。");

        ZipArchiveEntry? manifestEntry = null;
        var archiveFiles = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var archiveDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.Equals(entry.FullName, FileBackupManifestEntryName, StringComparison.OrdinalIgnoreCase))
            {
                if (manifestEntry is not null)
                    throw new InvalidDataException("安全备份包含重复的校验清单。");
                if (entry.Length > 1024 * 1024)
                    throw new InvalidDataException("安全备份校验清单超过 1 MiB 限制。");
                manifestEntry = entry;
                continue;
            }

            bool isDirectory = entry.FullName.EndsWith("/", StringComparison.Ordinal);
            string relativePath = isDirectory ? entry.FullName[..^1] : entry.FullName;
            ValidateBackupRelativePath(relativePath);
            if (!allPaths.Add(relativePath))
                throw new InvalidDataException($"安全备份包含重复或大小写冲突的路径：{relativePath}");
            if (relativePath.Equals(FileBackupManifestEntryName, StringComparison.OrdinalIgnoreCase) || relativePath.StartsWith(FileBackupManifestEntryName + "/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("安全备份使用了保留的校验清单路径。");
            int unixFileType = (entry.ExternalAttributes >> 16) & 0xF000;
            if ((entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 || unixFileType == 0xA000)
                throw new InvalidDataException($"安全备份不允许包含链接：{relativePath}");

            if (isDirectory)
            {
                AddBackupDirectoryAndParents(relativePath, archiveDirectories);
                if (archiveDirectories.Count > FileBackupMaxDirectories)
                    throw new InvalidDataException("安全备份目录数量超过 1000 个的限制。");
                continue;
            }

            if (archiveFiles.Count >= FileBackupMaxFiles)
                throw new InvalidDataException("安全备份文件数量超过 1000 个的限制。");
            if (entry.Length < 0 || entry.Length > FileBackupMaxFileBytes || totalBytes > FileBackupMaxTotalBytes - entry.Length)
                throw new InvalidDataException("安全备份超过单文件 64 MiB 或总计 256 MiB 的限制。");
            totalBytes += entry.Length;
            archiveFiles.Add(relativePath, entry);
            AddBackupDirectoryAndParents(Path.GetDirectoryName(relativePath.Replace('/', Path.DirectorySeparatorChar))?.Replace(Path.DirectorySeparatorChar, '/') ?? string.Empty, archiveDirectories);
            if (archiveDirectories.Count > FileBackupMaxDirectories)
                throw new InvalidDataException("安全备份目录数量超过 1000 个的限制。");
        }

        foreach (string filePath in archiveFiles.Keys)
        {
            if (archiveDirectories.Contains(filePath))
                throw new InvalidDataException($"安全备份文件与目录路径冲突：{filePath}");
            string parentPath = filePath;
            while (parentPath.Contains('/'))
            {
                parentPath = parentPath[..parentPath.LastIndexOf('/')];
                if (archiveFiles.ContainsKey(parentPath))
                    throw new InvalidDataException($"安全备份文件与目录路径冲突：{parentPath}");
            }
        }

        if (manifestEntry is null)
            throw new InvalidDataException("安全备份缺少校验清单。");

        FileBackupManifest? manifest;
        try
        {
            using Stream manifestStream = manifestEntry.Open();
            manifest = JsonSerializer.Deserialize<FileBackupManifest>(manifestStream);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("安全备份校验清单格式无效。", exception);
        }
        if (manifest?.Files is null || manifest.Directories is null || manifest.Files.Count != archiveFiles.Count)
            throw new InvalidDataException("安全备份文件或目录清单与归档内容不一致。");
        var manifestDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string directory in manifest.Directories)
        {
            ValidateBackupRelativePath(directory);
            if (!manifestDirectories.Add(directory))
                throw new InvalidDataException($"安全备份目录清单包含重复路径：{directory}");
        }
        if (!manifestDirectories.SetEquals(archiveDirectories))
            throw new InvalidDataException("安全备份目录清单与归档内容不一致。");

        var manifestPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long verifiedTotalBytes = 0;
        foreach (FileBackupManifestEntry? file in manifest.Files)
        {
            if (file is null)
                throw new InvalidDataException("安全备份校验清单包含无效文件项。");
            ValidateBackupRelativePath(file.Path);
            if (!manifestPaths.Add(file.Path) || !archiveFiles.TryGetValue(file.Path, out ZipArchiveEntry? entry))
                throw new InvalidDataException($"安全备份校验清单包含重复或不存在的文件：{file.Path}");
            if (file.Length < 0 || file.Length != entry.Length || string.IsNullOrEmpty(file.Sha256) || file.Sha256.Length != 64 || !file.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException($"安全备份校验清单中的长度或 SHA-256 无效：{file.Path}");

            using Stream content = entry.Open();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            long bytesReadTotal = 0;
            int bytesRead;
            while ((bytesRead = content.Read(buffer, 0, buffer.Length)) > 0)
            {
                bytesReadTotal += bytesRead;
                verifiedTotalBytes += bytesRead;
                if (bytesReadTotal > FileBackupMaxFileBytes || verifiedTotalBytes > FileBackupMaxTotalBytes)
                    throw new InvalidDataException($"安全备份文件超过单文件或总大小限制：{file.Path}");
                hash.AppendData(buffer, 0, bytesRead);
            }
            string actualHash = Convert.ToHexString(hash.GetHashAndReset());
            if (bytesReadTotal != file.Length || !string.Equals(actualHash, file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"安全备份文件的长度或 SHA-256 校验失败：{file.Path}");
        }
        return new ValidatedFileBackup(manifest.Files, manifest.Directories);
    }

    private static void AddBackupDirectoryAndParents(string path, HashSet<string> directories)
    {
        string current = path;
        while (!string.IsNullOrEmpty(current))
        {
            directories.Add(current);
            int separator = current.LastIndexOf('/');
            current = separator < 0 ? string.Empty : current[..separator];
        }
    }

    private static void ValidateBackupRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains('\\') || path.Contains(':'))
            throw new InvalidDataException($"安全备份包含无效的相对路径：{path}");
        foreach (string segment in path.Split('/'))
        {
            string deviceName = segment.Split('.')[0];
            bool reservedDeviceName = new[] { "CON", "PRN", "AUX", "NUL" }.Contains(deviceName, StringComparer.OrdinalIgnoreCase) ||
                (deviceName.Length == 4 && (deviceName.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || deviceName.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && deviceName[3] is >= '1' and <= '9');
            if (segment.Length == 0 || segment is "." or ".." || segment.EndsWith(' ') || segment.EndsWith('.') || reservedDeviceName ||
                segment.Any(character => character < 32 || "<>\"|?*".Contains(character)))
                throw new InvalidDataException($"安全备份包含不安全的路径段：{path}");
        }
    }

    private static string GetSha256ForFullPath(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    public void ExtractZip(string archivePath, string destinationDirectoryPath)
    {
        string sourceArchive = ResolvePath(archivePath);
        string destinationDirectory = ResolvePath(destinationDirectoryPath);
        if (!File.Exists(sourceArchive))
            throw new FileNotFoundException("压缩文件不存在。", sourceArchive);
        if (PathEquals(destinationDirectory, _baseDirectory))
            throw new ArgumentException("不能将压缩文件解压到文件管理器根目录。", nameof(destinationDirectoryPath));
        if (Directory.Exists(destinationDirectory) || File.Exists(destinationDirectory))
            throw new IOException($"解压目标已存在；为避免覆盖，未修改目标：{destinationDirectoryPath}");

        string parentDirectory = Path.GetDirectoryName(destinationDirectory)!;
        Directory.CreateDirectory(parentDirectory);
        string stagingDirectory = Path.Combine(parentDirectory, $".{Path.GetFileName(destinationDirectory)}.extracting-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        try
        {
            ZipFile.ExtractToDirectory(sourceArchive, stagingDirectory);
            _ = EnumerateWithoutReparsePoints(stagingDirectory);
            Directory.Move(stagingDirectory, destinationDirectory);
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    public void DeleteFile(string path) => File.Delete(ResolvePath(path));

    public void DeleteDirectory(string path, bool recursive)
    {
        string fullPath = ResolvePath(path);
        if (PathEquals(fullPath, _baseDirectory))
            throw new ArgumentException("不能删除文件管理器根目录。", nameof(path));
        Directory.Delete(fullPath, recursive);
    }

    private string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("文件路径不能为空。", nameof(path));
        if (Path.IsPathRooted(path))
            throw new ArgumentException("文件管理器只接受相对于根目录的路径。", nameof(path));

        string fullPath = Path.GetFullPath(Path.Combine(_baseDirectory, path));
        string relativePath = Path.GetRelativePath(_baseDirectory, fullPath);
        if (relativePath == ".." || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, PathComparison) ||
            relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, PathComparison) || Path.IsPathRooted(relativePath))
            throw new ArgumentException("文件路径不能超出文件管理器根目录。", nameof(path));
        RejectReparsePointTraversal(fullPath);
        return fullPath;
    }

    private void RejectReparsePointTraversal(string fullPath)
    {
        string relativePath = Path.GetRelativePath(_baseDirectory, fullPath);
        if (relativePath == ".") return;

        string currentPath = _baseDirectory;
        foreach (string segment in relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            currentPath = Path.Combine(currentPath, segment);
            try
            {
                if ((File.GetAttributes(currentPath) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("文件操作不能穿过符号链接或目录联接。");
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }

    private string ToRelativePath(string fullPath)
    {
        string relativePath = Path.GetRelativePath(_baseDirectory, fullPath);
        _ = ResolvePath(relativePath);
        return relativePath;
    }

    private static List<(string Path, bool IsDirectory)> EnumerateWithoutReparsePoints(string rootDirectory)
    {
        var entries = new List<(string Path, bool IsDirectory)>();
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(rootDirectory);
        while (pendingDirectories.TryPop(out string? directory))
        {
            foreach (string entryPath in Directory.EnumerateFileSystemEntries(directory))
            {
                FileAttributes attributes = File.GetAttributes(entryPath);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("压缩操作不能穿过符号链接或目录联接。");

                bool isDirectory = (attributes & FileAttributes.Directory) != 0;
                entries.Add((entryPath, isDirectory));
                if (isDirectory)
                    pendingDirectories.Push(entryPath);
            }
        }
        return entries.OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsPathWithin(string path, string directory)
    {
        string directoryPrefix = Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;
        return path.StartsWith(directoryPrefix, PathComparison);
    }

    private XDocument ReadXmlDocument(string path, string encodingName)
    {
        Encoding encoding = GetEncoding(encodingName);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var textReader = new StreamReader(ResolvePath(path), GetEncoding(encodingName), detectEncodingFromByteOrderMarks: true);
            using var reader = XmlReader.Create(textReader, settings);
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            throw new FormatException("XML 配置文件格式无效或包含被禁止的 DTD。", exception);
        }
    }

    private void WriteXmlDocumentAtomically(string path, XDocument document, string encodingName)
    {
        string destination = ResolvePath(path);
        string parentDirectory = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parentDirectory);
        string temporaryPath = Path.Combine(parentDirectory, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        try
        {
            Encoding encoding = GetEncoding(encodingName);
            document.Declaration ??= new XDeclaration("1.0", encoding.WebName, null);
            document.Declaration.Encoding = encoding.WebName;
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = encoding, Indent = true }))
                document.Save(writer);
            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void ValidateXmlElementName(string elementName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementName);
        try
        {
            XmlConvert.VerifyNCName(elementName);
        }
        catch (XmlException exception)
        {
            throw new ArgumentException("XML 元素名必须是有效的未限定名称。", nameof(elementName), exception);
        }
    }

    private JsonObject ReadJsonObject(string path, string encodingName)
    {
        string content = ReadText(path, encodingName);
        try
        {
            return JsonNode.Parse(content) as JsonObject
                ?? throw new FormatException("JSON 配置根节点必须是对象。");
        }
        catch (JsonException exception)
        {
            throw new FormatException("JSON 配置文件格式无效。", exception);
        }
    }

    private void WriteJsonObjectAtomically(string path, JsonObject document, string encodingName)
    {
        string destination = ResolvePath(path);
        string parentDirectory = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parentDirectory);
        string temporaryPath = Path.Combine(parentDirectory, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), GetEncoding(encodingName));
            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void ValidateJsonKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (key.Contains('\0'))
            throw new ArgumentException("JSON 属性名不能包含空字符。", nameof(key));
    }

    private static void ValidateIniSectionAndKey(string section, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(section);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (section.IndexOfAny(['[', ']', '\r', '\n']) >= 0)
            throw new ArgumentException("INI 节名称不能包含方括号或换行符。", nameof(section));
        if (key.IndexOfAny(['=', '[', ']', '\r', '\n']) >= 0)
            throw new ArgumentException("INI 键名不能包含等号、方括号或换行符。", nameof(key));
    }

    private static List<string[]> ParseCsv(string content)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        bool afterClosingQuote = false;
        bool rowStarted = false;

        void FinishRow()
        {
            fields.Add(field.ToString());
            rows.Add(fields.ToArray());
            fields.Clear();
            field.Clear();
            rowStarted = false;
            afterClosingQuote = false;
        }

        for (int i = 0; i < content.Length; i++)
        {
            char current = content[i];
            if (inQuotes)
            {
                if (current == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                        afterClosingQuote = true;
                    }
                }
                else
                {
                    field.Append(current);
                }
                continue;
            }

            if (afterClosingQuote && current != ',' && current != '\r' && current != '\n')
                throw new FormatException($"CSV 第 {rows.Count + 1} 行包含结束引号后的多余字符。");

            if (current == '"')
            {
                if (field.Length != 0 || afterClosingQuote)
                    throw new FormatException($"CSV 第 {rows.Count + 1} 行的引号位置无效。");
                inQuotes = true;
                rowStarted = true;
            }
            else if (current == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                rowStarted = true;
                afterClosingQuote = false;
            }
            else if (current is '\r' or '\n')
            {
                FinishRow();
                if (current == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
            }
            else
            {
                field.Append(current);
                rowStarted = true;
            }
        }

        if (inQuotes)
            throw new FormatException($"CSV 第 {rows.Count + 1} 行的引号未闭合。");
        if (rowStarted || fields.Count > 0 || field.Length > 0 || afterClosingQuote)
            FinishRow();
        return rows;
    }

    private static void AppendCsvField(StringBuilder content, string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            content.Append(value);
            return;
        }

        content.Append('"');
        content.Append(value.Replace("\"", "\"\"", StringComparison.Ordinal));
        content.Append('"');
    }

    private static Encoding GetEncoding(string encodingName)
    {
        if (string.IsNullOrWhiteSpace(encodingName))
            throw new ArgumentException("文件编码名称不能为空。", nameof(encodingName));
        return encodingName.Equals("UTF-8", StringComparison.OrdinalIgnoreCase) ||
               encodingName.Equals("UTF8", StringComparison.OrdinalIgnoreCase)
            ? Utf8WithoutBom
            : Encoding.GetEncoding(encodingName, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private static bool PathEquals(string left, string right) =>
        string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right), PathComparison);

    private static StringComparer PathComparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private static StringComparison PathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;
}
