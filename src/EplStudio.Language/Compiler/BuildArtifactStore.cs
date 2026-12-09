namespace EplStudio.Language.Compiler;

public sealed class BuildArtifactStore
{
    private readonly string _rootDirectory;

    public BuildArtifactStore(string? rootDirectory = null)
    {
        _rootDirectory = Path.GetFullPath(rootDirectory ?? Path.Combine(Path.GetTempPath(), "EplStudio", "builds"));
        Directory.CreateDirectory(_rootDirectory);
        if ((File.GetAttributes(_rootDirectory) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"构建临时目录不能是重解析点：{_rootDirectory}");
    }

    public string CreateBuildDirectory()
    {
        string path = Path.Combine(_rootDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            File.WriteAllText(Path.Combine(path, ".eplstudio-build"), "EplStudio compiler workspace");
            return path;
        }
        catch
        {
            Directory.Delete(path, recursive: true);
            throw;
        }
    }

    public bool TryDeleteBuildDirectory(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? parent = Path.GetDirectoryName(fullPath);
        string leafName = Path.GetFileName(fullPath);
        if (!string.Equals(parent, _rootDirectory, StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(leafName, "N", out _) ||
            !Directory.Exists(fullPath))
            return false;

        string markerPath = Path.Combine(fullPath, ".eplstudio-build");
        if (!File.Exists(markerPath)) return false;
        if ((File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0 || ContainsReparsePoint(fullPath))
            return false;

        Directory.Delete(fullPath, recursive: true);
        return true;
    }

    public int CleanupStaleBuildDirectories(TimeSpan minimumAge)
    {
        if (minimumAge < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(minimumAge));
        if (!Directory.Exists(_rootDirectory)) return 0;

        DateTime cutoff = DateTime.UtcNow - minimumAge;
        int deleted = 0;
        foreach (string directory in Directory.EnumerateDirectories(_rootDirectory))
        {
            var info = new DirectoryInfo(directory);
            if (!Guid.TryParseExact(info.Name, "N", out _) || info.LastWriteTimeUtc >= cutoff ||
                !File.Exists(Path.Combine(directory, ".eplstudio-build")))
                continue;
            if (TryDeleteBuildDirectory(directory)) deleted++;
        }
        return deleted;
    }

    private static bool ContainsReparsePoint(string directory)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) return true;
            if (Directory.Exists(entry) && ContainsReparsePoint(entry)) return true;
        }
        return false;
    }
}
