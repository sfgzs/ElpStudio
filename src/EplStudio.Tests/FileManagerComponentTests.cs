using System.IO.Compression;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class FileManagerComponentTests
{
    [Fact]
    public void TextFiles_SupportUtf8AppendAndExplicitUnicodeEncoding()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("中文.txt", "你好", "UTF-8");
            manager.AppendText("中文.txt", "，世界", "UTF-8");

            Assert.Equal("你好，世界", manager.ReadText("中文.txt", "UTF-8"));
            Assert.Equal(15, manager.GetFileLength("中文.txt"));
            Assert.True(manager.FileExists("中文.txt"));

            manager.WriteText("unicode.txt", "文字", "Unicode");
            Assert.Equal("文字", manager.ReadText("unicode.txt", "UTF-8"));

            manager.WriteText("gbk.txt", "你好", "GBK");
            Assert.Equal("你好", manager.ReadText("gbk.txt", "GBK"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FileOperations_EnumerateCopyMoveAndDeleteWithinRoot()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("nested");
            manager.WriteText("nested/source.txt", "data");
            manager.CopyFile("nested/source.txt", "copy.txt");

            Assert.Equal(new[] { "copy.txt" }, manager.ListFiles(".", "*.txt"));
            Assert.Equal(new[] { "copy.txt", Path.Combine("nested", "source.txt") }, manager.ListFiles(".", "*.txt", includeSubdirectories: true));
            Assert.Equal("data", manager.ReadText("copy.txt"));
            Assert.Equal(new[] { "nested" }, manager.ListDirectories(".", includeSubdirectories: true));

            manager.MoveFile("copy.txt", "moved.txt");
            Assert.False(manager.FileExists("copy.txt"));
            Assert.True(manager.FileExists("moved.txt"));
            manager.DeleteFile("moved.txt");
            Assert.False(manager.FileExists("moved.txt"));
            manager.DeleteDirectory("nested", recursive: true);
            Assert.False(manager.DirectoryExists("nested"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SearchTextFiles_FindsCaseInsensitiveMatchesWithRelativePathsAndLineNumbers()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox/nested");
            manager.WriteText("Inbox/one.csv", "Device,Status\nTemperature,OK\nPump,Ready");
            manager.WriteText("Inbox/nested/two.csv", "Temperature sensor,OK\nPump,Ready");

            List<string[]> results = manager.SearchTextFiles("Inbox", "*.csv", "temperature", includeSubdirectories: true);

            Assert.Equal(new[] { "文件路径", "行号", "匹配内容", "状态" }, results[0]);
            Assert.Contains(results, row => row[0] == Path.Combine("Inbox", "one.csv") && row[1] == "2" && row[2] == "Temperature,OK");
            Assert.Equal("Inbox" + Path.DirectorySeparatorChar + "nested" + Path.DirectorySeparatorChar + "two.csv", results[2][0]);
            Assert.Equal("1", results[2][1]);
            Assert.Equal("匹配", results[2][3]);
            Assert.Equal("Device,Status", manager.ReadText("Inbox/one.csv").Split('\n')[0]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SearchTextFiles_ValidatesLimitsAndMarksTruncatedResults()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("matches.txt", "match one\nmatch two\nmatch three");

            List<string[]> results = manager.SearchTextFiles(".", "*.txt", "match", maxResults: 2);

            Assert.Equal(2, results.Count(row => row[3] == "匹配"));
            Assert.Contains(results, row => row[3].Contains("可能不完整", StringComparison.Ordinal));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SearchTextFiles(".", "*.txt", "match", maxResults: 5001));
            Assert.Throws<ArgumentException>(() => manager.SearchTextFiles(".", "*.txt", " "));
            manager.WriteBytes("large.txt", new byte[4 * 1024 * 1024 + 1]);
            Assert.Throws<IOException>(() => manager.SearchTextFiles(".", "large.txt", "match"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FindDuplicateFiles_GroupsByContentAndDoesNotDeleteAnything()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox/nested");
            manager.WriteText("Inbox/a.txt", "same bytes");
            manager.WriteText("Inbox/nested/b.txt", "same bytes");
            manager.WriteText("Inbox/c.txt", "other data");

            List<string[]> results = manager.FindDuplicateFiles("Inbox", "*.txt", includeSubdirectories: true);

            Assert.Equal(new[] { "文件路径", "大小字节", "SHA256", "判定" }, results[0]);
            Assert.Equal("保留候选", Assert.Single(results, row => row[0] == Path.Combine("Inbox", "a.txt"))[3]);
            Assert.Equal("重复候选", Assert.Single(results, row => row[0] == Path.Combine("Inbox", "nested", "b.txt"))[3]);
            Assert.Equal("唯一", Assert.Single(results, row => row[0] == Path.Combine("Inbox", "c.txt"))[3]);
            Assert.Equal(manager.GetSha256("Inbox/a.txt"), Assert.Single(results, row => row[0] == Path.Combine("Inbox", "nested", "b.txt"))[2]);
            Assert.Equal("same bytes", manager.ReadText("Inbox/a.txt"));
            Assert.Equal("same bytes", manager.ReadText("Inbox/nested/b.txt"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FindDuplicateFiles_EnforcesFileAndSizeLimits()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.WriteText("Inbox/one.txt", "one");
            manager.WriteText("Inbox/two.txt", "two");

            Assert.Throws<InvalidOperationException>(() => manager.FindDuplicateFiles("Inbox", maxFiles: 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.FindDuplicateFiles("Inbox", maxFiles: 1001));

            manager.WriteBytes("Inbox/large.bin", new byte[64 * 1024 * 1024 + 1]);
            Assert.Throws<IOException>(() => manager.FindDuplicateFiles("Inbox", "large.bin"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DiskSpaceQueries_ReportTheVolumeContainingTheSandboxRoot()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            string volumeRoot = Path.GetPathRoot(Path.GetFullPath(root))!;
            var drive = new DriveInfo(volumeRoot);

            long totalSize = manager.GetTotalDiskSpace();
            long availableSize = manager.GetAvailableFreeSpace();

            Assert.True(totalSize > 0);
            Assert.InRange(totalSize, 1, drive.TotalSize + 1024 * 1024);
            Assert.InRange(availableSize, 0, totalSize);
            Assert.InRange(drive.AvailableFreeSpace, 0, drive.TotalSize);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void PreviewFilesByExtension_ReportsDestinationsAndConflictsWithoutCreatingFiles()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.CreateDirectory("Inbox/one");
            manager.CreateDirectory("Inbox/two");
            manager.CreateDirectory("Sorted/扩展名_csv");
            manager.WriteText("Inbox/report.csv", "incoming");
            manager.WriteText("Inbox/readme", "no extension");
            manager.WriteText("Inbox/one/duplicate.csv", "one");
            manager.WriteText("Inbox/two/duplicate.csv", "two");
            manager.WriteText("Sorted/扩展名_csv/report.csv", "existing");

            List<string[]> preview = manager.PreviewFilesByExtension(new[] { "Inbox/report.csv", "Inbox/readme", "Inbox/one/duplicate.csv", "Inbox/two/duplicate.csv" }, "Sorted");

            Assert.Equal(new[] { "源路径", "分类目录", "目标路径", "状态", "SHA256" }, preview[0]);
            Assert.Equal(new[] { "Inbox/report.csv", "扩展名_csv", Path.Combine("Sorted", "扩展名_csv", "report.csv"), "跳过：目标已存在", string.Empty }, preview[1]);
            Assert.Equal("无扩展名", preview[2][1]);
            Assert.Equal("可复制", preview[2][3]);
            Assert.Equal("可复制", preview[3][3]);
            Assert.Equal("跳过：批次内目标重名", preview[4][3]);
            Assert.False(manager.DirectoryExists("Sorted/无扩展名"));
            Assert.Equal("incoming", manager.ReadText("Inbox/report.csv"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CopyFilesByExtension_CopiesIntoCategoryFoldersAndReturnsHashes()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.WriteText("Inbox/data.CSV", "csv data");
            manager.WriteText("Inbox/readme", "text data");

            List<string[]> result = manager.CopyFilesByExtension(new[] { "Inbox/data.CSV", "Inbox/readme" }, "Sorted");

            Assert.Equal("已复制", result[1][3]);
            Assert.Equal("已复制", result[2][3]);
            Assert.Equal("csv data", manager.ReadText(Path.Combine("Sorted", "扩展名_csv", "data.CSV")));
            Assert.Equal("text data", manager.ReadText(Path.Combine("Sorted", "无扩展名", "readme")));
            Assert.Equal(manager.GetSha256(Path.Combine("Sorted", "扩展名_csv", "data.CSV")), result[1][4]);
            Assert.Equal(manager.GetSha256(Path.Combine("Sorted", "无扩展名", "readme")), result[2][4]);
            Assert.True(manager.FileExists("Inbox/data.CSV"));
            Assert.True(manager.FileExists("Inbox/readme"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CopyFilesBatch_ReportsConflictsAndCopiesEligibleFilesWithoutChangingSources()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.CreateDirectory("Archive");
            manager.WriteText("Inbox/keep.csv", "original target");
            manager.WriteText("Archive/keep.csv", "do not overwrite");
            manager.WriteText("Inbox/new.csv", "new content");

            List<string[]> report = manager.CopyFilesBatch(new[] { "Inbox/keep.csv", "Inbox/new.csv" }, "Archive");

            Assert.Equal(new[] { "源路径", "目标路径", "状态", "SHA256" }, report[0]);
            Assert.Equal("跳过：目标已存在", report[1][2]);
            Assert.Equal("已复制", report[2][2]);
            Assert.Equal("do not overwrite", manager.ReadText("Archive/keep.csv"));
            Assert.Equal("original target", manager.ReadText("Inbox/keep.csv"));
            Assert.Equal("new content", manager.ReadText("Archive/new.csv"));
            Assert.Equal(manager.GetSha256("Archive/new.csv"), report[2][3]);
            Assert.DoesNotContain(manager.ListFiles("Archive"), path => path.Contains("batch-copy", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CopyFilesBatch_StagesAllFilesBeforePublishingAndLeavesNoPartialCopiesOnFailure()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.WriteText("Inbox/first.csv", "first");
            manager.WriteText("Inbox/locked.csv", "locked");
            using var locked = new FileStream(Path.Combine(root, "Inbox", "locked.csv"), FileMode.Open, FileAccess.Read, FileShare.None);

            Assert.Throws<IOException>(() => manager.CopyFilesBatch(new[] { "Inbox/first.csv", "Inbox/locked.csv" }, "Archive"));

            Assert.False(manager.FileExists("Archive/first.csv"));
            Assert.False(manager.FileExists("Archive/locked.csv"));
            Assert.Empty(Directory.GetDirectories(Path.Combine(root, "Archive"), ".batch-copy-*"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MoveFilesBatch_ReportsConflictsAndMovesEligibleFiles()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.CreateDirectory("Archive");
            manager.WriteText("Inbox/keep.csv", "original source");
            manager.WriteText("Archive/keep.csv", "do not overwrite");
            manager.WriteText("Inbox/move.csv", "move content");

            List<string[]> report = manager.MoveFilesBatch(new[] { "Inbox/keep.csv", "Inbox/move.csv" }, "Archive");

            Assert.Equal(new[] { "源路径", "目标路径", "状态", "SHA256" }, report[0]);
            Assert.Equal("跳过：目标已存在", report[1][2]);
            Assert.Equal("已移动", report[2][2]);
            Assert.Equal("original source", manager.ReadText("Inbox/keep.csv"));
            Assert.Equal("do not overwrite", manager.ReadText("Archive/keep.csv"));
            Assert.False(manager.FileExists("Inbox/move.csv"));
            Assert.Equal("move content", manager.ReadText("Archive/move.csv"));
            Assert.Equal(manager.GetSha256("Archive/move.csv"), report[2][3]);
            Assert.DoesNotContain(Directory.GetDirectories(root), path => Path.GetFileName(path).StartsWith(".batch-move-", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MoveFilesBatch_WhenStagingFailsRestoresAlreadyStagedSources()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.WriteText("Inbox/first.csv", "first");
            manager.WriteText("Inbox/locked.csv", "locked");
            using var locked = new FileStream(Path.Combine(root, "Inbox", "locked.csv"), FileMode.Open, FileAccess.Read, FileShare.None);

            Assert.Throws<IOException>(() => manager.MoveFilesBatch(new[] { "Inbox/first.csv", "Inbox/locked.csv" }, "Archive"));

            Assert.True(manager.FileExists("Inbox/first.csv"));
            Assert.Equal("first", manager.ReadText("Inbox/first.csv"));
            Assert.True(manager.FileExists("Inbox/locked.csv"));
            Assert.Empty(Directory.GetDirectories(root, ".batch-move-*"));
            Assert.False(manager.FileExists("Archive/first.csv"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Paths_RejectAbsoluteAndRootEscapingPathsAndProtectRootDirectory()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);

            Assert.Throws<ArgumentException>(() => manager.ReadText(Path.GetFullPath(Path.Combine(root, "file.txt"))));
            Assert.Throws<ArgumentException>(() => manager.WriteText(Path.Combine("..", "outside.txt"), "blocked"));
            Assert.Throws<ArgumentException>(() => manager.DeleteDirectory(".", recursive: true));
            Assert.Throws<ArgumentException>(() => manager.BaseDirectory = " ");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ZipOperations_RoundTripWithinRootAndRejectOverwriteByDefault()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Source/nested");
            manager.WriteText("Source/nested/中文.txt", "压缩内容");
            manager.CreateZipFromDirectory("Source", "Archives/source.zip");

            Assert.Throws<IOException>(() => manager.CreateZipFromDirectory("Source", "Archives/source.zip"));
            manager.ExtractZip("Archives/source.zip", "Restored");

            Assert.Equal("压缩内容", manager.ReadText("Restored/nested/中文.txt"));
            Assert.Throws<IOException>(() => manager.ExtractZip("Archives/source.zip", "Restored"));
            Assert.Throws<ArgumentException>(() => manager.CreateZipFromDirectory("Source", "Source/archive.zip"));
            Assert.Throws<ArgumentException>(() => manager.ExtractZip("Archives/source.zip", "."));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifiedFileBackup_ValidatesManifestAndRestoresOnlyToANewDirectory()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox/nested");
            manager.CreateDirectory("Inbox/empty");
            manager.WriteText("Inbox/demo.txt", "backup content");
            manager.WriteText("Inbox/nested/中文.txt", "nested content");
            manager.CreateVerifiedBackup("Inbox", "Archive/Inbox.verified.zip");

            List<string[]> verification = manager.VerifyFileBackup("Archive/Inbox.verified.zip");
            Assert.Equal(new[] { "文件路径", "大小字节", "SHA256", "状态" }, verification[0]);
            Assert.Equal(2, verification.Count - 1);
            Assert.All(verification.Skip(1), row => Assert.Equal("校验通过", row[3]));
            Assert.Throws<IOException>(() => manager.CreateVerifiedBackup("Inbox", "Archive/Inbox.verified.zip"));

            List<string[]> restoration = manager.RestoreFileBackup("Archive/Inbox.verified.zip", "BackupRestored");

            Assert.Equal("backup content", manager.ReadText("BackupRestored/demo.txt"));
            Assert.Equal("nested content", manager.ReadText("BackupRestored/nested/中文.txt"));
            Assert.True(manager.DirectoryExists("BackupRestored/empty"));
            Assert.Equal("backup content", manager.ReadText("Inbox/demo.txt"));
            Assert.Equal("已校验并恢复", Assert.Single(restoration, row => row[0] == Path.Combine("nested", "中文.txt"))[3]);
            Assert.Throws<IOException>(() => manager.RestoreFileBackup("Archive/Inbox.verified.zip", "BackupRestored"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifiedFileBackup_RejectsTamperedContentAndUnsafePathsWithoutPublishingRestore()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.CreateDirectory("Inbox");
            manager.WriteText("Inbox/data.txt", "original");
            manager.CreateVerifiedBackup("Inbox", "backup.zip");

            using (var fileStream = new FileStream(Path.Combine(root, "backup.zip"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Update))
            {
                archive.GetEntry("data.txt")!.Delete();
                using StreamWriter writer = new(archive.CreateEntry("data.txt").Open());
                writer.Write("tampered");
            }

            Assert.Throws<InvalidDataException>(() => manager.VerifyFileBackup("backup.zip"));
            Assert.Throws<InvalidDataException>(() => manager.RestoreFileBackup("backup.zip", "Restored"));
            Assert.False(manager.DirectoryExists("Restored"));

            string maliciousPath = Path.Combine(root, "unsafe.zip");
            using (var fileStream = new FileStream(maliciousPath, FileMode.CreateNew))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            using (StreamWriter writer = new(archive.CreateEntry("../escaped.txt").Open()))
                writer.Write("outside");
            Assert.Throws<InvalidDataException>(() => manager.VerifyFileBackup("unsafe.zip"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ExtractZip_RejectsEntriesThatEscapeSandboxAndCleansStagingDirectory()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            string archivePath = Path.Combine(root, "malicious.zip");
            using (var fileStream = new FileStream(archivePath, FileMode.CreateNew))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            using (StreamWriter writer = new(archive.CreateEntry("../escaped.txt").Open()))
                writer.Write("outside");

            var manager = new FileManagerComponent(root);

            Assert.Throws<IOException>(() => manager.ExtractZip("malicious.zip", "Extracted"));
            Assert.False(File.Exists(Path.Combine(root, "escaped.txt")));
            Assert.False(Directory.Exists(Path.Combine(root, "Extracted")));
            Assert.Empty(Directory.GetDirectories(root, ".Extracted.extracting-*"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void BinaryOperations_ReadWriteAndHashOnlyFilesWithinRoot()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            byte[] content = { 0, 1, 0x7F, 0x80, 0xFF };
            manager.WriteBytes("payload.bin", content);

            Assert.Equal(content, manager.ReadBytes("payload.bin"));
            Assert.Equal("0150A92BB1212CD00516B65FDE0704614760000963874FCBB11EAA734EE87809",
                manager.GetSha256("payload.bin"));
            Assert.Throws<ArgumentException>(() => manager.WriteBytes("../outside.bin", content));
            Assert.Throws<FileNotFoundException>(() => manager.GetSha256("missing.bin"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CsvOperations_RoundTripQuotedCommasQuotesAndMultilineFields()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            object?[][] rows =
            {
                new object?[] { "编号", "备注" },
                new object?[] { 7, "第一行,\n第二行含有\"引号\"" },
                new object?[] { "", "末尾空字段" },
            };

            manager.WriteCsv("records.csv", rows);

            Assert.Equal("编号,备注\r\n7,\"第一行,\n第二行含有\"\"引号\"\"\"\r\n,末尾空字段\r\n", manager.ReadText("records.csv"));
            Assert.Equal(rows.Length, manager.ReadCsv("records.csv").Count);
            Assert.Equal(new[] { "编号", "备注" }, manager.ReadCsv("records.csv")[0]);
            Assert.Equal(new[] { "7", "第一行,\n第二行含有\"引号\"" }, manager.ReadCsv("records.csv")[1]);
            Assert.Equal(new[] { "", "末尾空字段" }, manager.ReadCsv("records.csv")[2]);
            Assert.Throws<ArgumentException>(() => manager.WriteCsv("../outside.csv", rows));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CsvReaderBounded_EnforcesRowAndColumnLimits()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteCsv("bounded.csv", new[] { new[] { "Name" }, new[] { "one" }, new[] { "two" } });

            Assert.Equal(3, manager.ReadCsvBounded("bounded.csv", 2).Count);
            Assert.Throws<InvalidDataException>(() => manager.ReadCsvBounded("bounded.csv", 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.ReadCsvBounded("bounded.csv", 0));
            manager.WriteCsv("wide.csv", new[] { Enumerable.Range(0, 257).Select(index => index.ToString()).ToArray() });
            Assert.Throws<InvalidDataException>(() => manager.ReadCsvBounded("wide.csv", 1));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CsvReader_RejectsMalformedQuotesWithoutReturningPartialRows()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("malformed.csv", "ok,value\n\"broken,value");

            Assert.Throws<FormatException>(() => manager.ReadCsv("malformed.csv"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void IniOperations_ReadCaseInsensitiveKeysAndUpdateValuesWithoutDroppingComments()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("settings.ini", "; app preferences\n[App]\nName = demo\nTheme=light\n[Other]\nEnabled=true\n");

            Assert.Equal("demo", manager.ReadIniValue("settings.ini", "app", "name"));
            Assert.Equal("fallback", manager.ReadIniValue("settings.ini", "App", "missing", "fallback"));
            manager.WriteIniValue("settings.ini", "APP", "Theme", "dark");
            manager.WriteIniValue("settings.ini", "App", "Language", "zh-CN");
            manager.WriteIniValue("settings.ini", "NewSection", "Enabled", "false");

            string updated = manager.ReadText("settings.ini");
            Assert.Contains("; app preferences", updated);
            Assert.Equal("dark", manager.ReadIniValue("settings.ini", "App", "Theme"));
            Assert.Equal("zh-CN", manager.ReadIniValue("settings.ini", "App", "Language"));
            Assert.Equal("true", manager.ReadIniValue("settings.ini", "Other", "Enabled"));
            Assert.Equal("false", manager.ReadIniValue("settings.ini", "NewSection", "Enabled"));
            Assert.Throws<ArgumentException>(() => manager.WriteIniValue("../outside.ini", "App", "Key", "value"));
            Assert.Throws<ArgumentException>(() => manager.WriteIniValue("settings.ini", "App", "Key", "one\ntwo"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void JsonOperations_ReadAndUpdateTopLevelValuesWithoutDroppingOtherProperties()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("settings.json", "{\"theme\":\"light\",\"enabled\":true,\"nested\":{\"level\":3}}");

            Assert.Equal("light", manager.ReadJsonValue("settings.json", "theme"));
            Assert.Equal("true", manager.ReadJsonValue("settings.json", "enabled"));
            Assert.Equal("{\"level\":3}", manager.ReadJsonValue("settings.json", "nested"));
            Assert.Equal("fallback", manager.ReadJsonValue("settings.json", "missing", "fallback"));
            manager.WriteJsonValue("settings.json", "theme", "dark");
            manager.WriteJsonValue("settings.json", "language", "zh-CN");

            Assert.Equal("dark", manager.ReadJsonValue("settings.json", "theme"));
            Assert.Equal("true", manager.ReadJsonValue("settings.json", "enabled"));
            Assert.Equal("{\"level\":3}", manager.ReadJsonValue("settings.json", "nested"));
            Assert.Equal("zh-CN", manager.ReadJsonValue("settings.json", "language"));
            Assert.Throws<ArgumentException>(() => manager.WriteJsonValue("../outside.json", "key", "value"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void JsonReaderRejectsMalformedAndNonObjectDocuments()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("malformed.json", "{bad json}");
            Assert.Throws<FormatException>(() => manager.ReadJsonValue("malformed.json", "key"));

            manager.WriteText("array.json", "[1,2,3]");
            Assert.Throws<FormatException>(() => manager.ReadJsonValue("array.json", "key"));
            Assert.Throws<FileNotFoundException>(() => manager.ReadJsonValue("missing.json", "key"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void XmlOperations_UpdateRootElementsAndPreserveUnrelatedNodes()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("settings.xml", "<Settings><Theme>light</Theme><Other>keep</Other></Settings>");

            Assert.Equal("light", manager.ReadXmlElementValue("settings.xml", "Theme"));
            Assert.Equal("fallback", manager.ReadXmlElementValue("settings.xml", "Missing", "fallback"));
            manager.WriteXmlElementValue("settings.xml", "Theme", "深色 & 夜间");
            manager.WriteXmlElementValue("settings.xml", "Language", "zh-CN");

            Assert.Equal("深色 & 夜间", manager.ReadXmlElementValue("settings.xml", "Theme"));
            Assert.Equal("keep", manager.ReadXmlElementValue("settings.xml", "Other"));
            Assert.Equal("zh-CN", manager.ReadXmlElementValue("settings.xml", "Language"));
            Assert.Throws<ArgumentException>(() => manager.WriteXmlElementValue("../outside.xml", "Key", "value"));
            Assert.Throws<ArgumentException>(() => manager.WriteXmlElementValue("settings.xml", "bad name", "value"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void XmlReader_RejectsMalformedDocumentsAndDtdDeclarations()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("malformed.xml", "<Settings><Key></Settings>");
            Assert.Throws<FormatException>(() => manager.ReadXmlElementValue("malformed.xml", "Key"));

            manager.WriteText("external.xml", "<!DOCTYPE Settings [<!ENTITY x SYSTEM 'file:///not-accessible'>]><Settings><Key>&x;</Key></Settings>");
            Assert.Throws<FormatException>(() => manager.ReadXmlElementValue("external.xml", "Key"));
            Assert.Throws<FileNotFoundException>(() => manager.ReadXmlElementValue("missing.xml", "Key"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void IniReader_RejectsMalformedLinesAndMissingFiles()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);
            manager.WriteText("malformed.ini", "[App]\\nnot-a-key-value-line");

            Assert.Throws<FormatException>(() => manager.ReadIniValue("malformed.ini", "App", "Name"));
            Assert.Throws<FileNotFoundException>(() => manager.ReadIniValue("missing.ini", "App", "Name"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void InvalidEncodingAndMissingFilesSurfaceIoErrors()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            var manager = new FileManagerComponent(root);

            Assert.Throws<ArgumentException>(() => manager.WriteText("file.txt", "text", " "));
            Assert.Throws<ArgumentException>(() => manager.ReadText("file.txt", "not-an-encoding"));
            Assert.Throws<FileNotFoundException>(() => manager.GetFileLength("missing.txt"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string root = Path.Combine(Path.GetTempPath(), "epl-file-manager-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
