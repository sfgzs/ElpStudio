using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace EplStudio.App;

internal static class LearningSampleStore
{
    public static bool IsPackagedSampleAvailable(string packagedSamplesDirectory, string sampleDirectory)
    {
        if (string.IsNullOrWhiteSpace(sampleDirectory) || sampleDirectory is "." or ".." ||
            !string.Equals(Path.GetFileName(sampleDirectory), sampleDirectory, StringComparison.Ordinal))
            return false;

        return File.Exists(Path.Combine(packagedSamplesDirectory, sampleDirectory, "project.json"));
    }

    /// <summary>
    /// 依次尝试可写根目录安装教学案例（文档目录 → 本地应用数据 → 应用目录下的 UserSamples）。
    /// 某个根目录拒绝访问时回退到下一个；版本冲突等真实错误不会回退。
    /// </summary>
    public static string GetWritableSamplePath(
        IReadOnlyList<string> userSamplesDirectories,
        string packagedSamplesDirectory,
        string sampleDirectory)
    {
        if (userSamplesDirectories is null || userSamplesDirectories.Count == 0)
            throw new ArgumentException("至少需要一个可写的教学案例根目录。", nameof(userSamplesDirectories));

        var failures = new List<string>();
        Exception? lastError = null;
        foreach (string root in userSamplesDirectories)
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            try
            {
                return GetWritableSamplePath(packagedSamplesDirectory, root, sampleDirectory);
            }
            catch (UnauthorizedAccessException exception)
            {
                failures.Add($"{root}（拒绝访问）");
                lastError = exception;
            }
            catch (IOException exception)
            {
                failures.Add($"{root}（{exception.Message}）");
                lastError = exception;
            }
        }

        throw new IOException(
            $"无法在可写位置创建教学案例副本，已尝试：{string.Join("、", failures)}。"
            + "请检查“文档”目录权限，或从桌面 / 资源管理器直接启动 EplStudio 后再试。",
            lastError);
    }

    public static string GetWritableSamplePath(string packagedSamplesDirectory, string userSamplesDirectory, string sampleDirectory)
    {
        if (string.IsNullOrWhiteSpace(sampleDirectory) || sampleDirectory is "." or ".." ||
            !string.Equals(Path.GetFileName(sampleDirectory), sampleDirectory, StringComparison.Ordinal))
            throw new ArgumentException("教学案例名称必须是有效的目录名。", nameof(sampleDirectory));

        string packagedPath = Path.Combine(packagedSamplesDirectory, sampleDirectory);
        EplProject packagedProject = ProjectManifestStore.Read(Path.Combine(packagedPath, "project.json"));
        if (!Regex.IsMatch(packagedProject.Version, "\\A[0-9A-Za-z][0-9A-Za-z.-]{0,63}\\z", RegexOptions.CultureInvariant))
            throw new InvalidDataException($"教学案例版本号无效：{packagedProject.Version}");

        Directory.CreateDirectory(userSamplesDirectory);
        CleanStaleInstallDirectories(userSamplesDirectory);

        string plainDirectory = Path.Combine(userSamplesDirectory, sampleDirectory);
        string versionedDirectory = Path.Combine(userSamplesDirectory, $"{sampleDirectory}-v{packagedProject.Version}");

        if (Directory.Exists(plainDirectory) && TryReadProject(plainDirectory, out EplProject? plainProject)
            && string.Equals(plainProject.Version, packagedProject.Version, StringComparison.Ordinal))
            return plainDirectory;

        if (Directory.Exists(versionedDirectory) && TryReadProject(versionedDirectory, out EplProject? versionedProject)
            && string.Equals(versionedProject.Version, packagedProject.Version, StringComparison.Ordinal))
            return versionedDirectory;

        // 目标目录存在但版本不同或缺少 project.json（上次安装中断等）：整体移开保留，不覆盖用户文件。
        string destinationPath = Directory.Exists(plainDirectory) ? versionedDirectory : plainDirectory;
        if (Directory.Exists(destinationPath))
            MoveAside(destinationPath);

        string stagingPath = Path.Combine(userSamplesDirectory, $".{Path.GetFileName(destinationPath)}.installing-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingPath);
        try
        {
            foreach (string sourceFile in Directory.EnumerateFiles(packagedPath, "*", SearchOption.AllDirectories))
            {
                string relativePath = Path.GetRelativePath(packagedPath, sourceFile);
                string destinationFile = Path.Combine(stagingPath, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
                File.Copy(sourceFile, destinationFile);
            }

            MoveWithRetry(stagingPath, destinationPath);
        }
        finally
        {
            // 清理失败不得掩盖原始异常（例如杀毒软件短暂锁文件）。
            TryDeleteDirectory(stagingPath);
        }

        return destinationPath;
    }

    public static string ResolveUserSamplePath(string packagedSamplesDirectory, string userSamplesDirectory, string projectOrDirectoryPath)
    {
        string fullPath = Path.GetFullPath(projectOrDirectoryPath);
        string candidateDirectory = File.Exists(fullPath) &&
            Path.GetFileName(fullPath).Equals("project.json", StringComparison.OrdinalIgnoreCase)
                ? Path.GetDirectoryName(fullPath)!
                : fullPath;
        string userSamplesPath = Path.GetFullPath(userSamplesDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? candidateParent = Path.GetDirectoryName(candidateDirectory);
        if (!string.Equals(candidateParent, userSamplesPath, StringComparison.OrdinalIgnoreCase))
            return projectOrDirectoryPath;

        string sampleDirectory = Path.GetFileName(candidateDirectory);
        if (!File.Exists(Path.Combine(candidateDirectory, "project.json")) ||
            !Directory.Exists(Path.Combine(packagedSamplesDirectory, sampleDirectory)))
            return projectOrDirectoryPath;

        return GetWritableSamplePath(packagedSamplesDirectory, userSamplesDirectory, sampleDirectory);
    }

    private static bool TryReadProject(string directory, out EplProject project)
    {
        string projectPath = Path.Combine(directory, "project.json");
        if (!File.Exists(projectPath))
        {
            project = null!;
            return false;
        }

        try
        {
            project = ProjectManifestStore.Read(projectPath);
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or System.Text.Json.JsonException or IOException)
        {
            project = null!;
            return false;
        }
    }

    /// <summary>把冲突 / 损坏的目标目录整体移开保留，避免覆盖用户文件。</summary>
    private static void MoveAside(string destinationPath)
    {
        string asidePath = destinationPath + ".damaged-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.Move(destinationPath, asidePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException(
                $"案例目标目录已存在且无法安全替换，已停止以免覆盖用户文件：{destinationPath}", exception);
        }
    }

    private static void MoveWithRetry(string sourcePath, string destinationPath)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(sourcePath, destinationPath);
                return;
            }
            catch (IOException) when (attempt < 3)
            {
                Thread.Sleep(100);
            }
            catch (UnauthorizedAccessException) when (attempt < 3)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static void CleanStaleInstallDirectories(string userSamplesDirectory)
    {
        try
        {
            foreach (string directory in Directory.EnumerateDirectories(userSamplesDirectory, ".*.installing-*"))
            {
                DirectoryInfo info = new(directory);
                // 只清理 1 分钟前的残留，避免误删并发安装中的目录。
                if (DateTime.UtcNow - info.LastWriteTimeUtc < TimeSpan.FromMinutes(1)) continue;
                TryDeleteDirectory(directory);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 清理是尽力而为，不影响主流程。
        }
    }

    private static void TryDeleteDirectory(string directory)
    {
        if (!Directory.Exists(directory)) return;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                ClearReadOnly(directory);
                Directory.Delete(directory, recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (attempt == 3) return;
                Thread.Sleep(100);
            }
        }
    }

    private static void ClearReadOnly(string directory)
    {
        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            FileAttributes attributes = File.GetAttributes(file);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
        }
    }
}
