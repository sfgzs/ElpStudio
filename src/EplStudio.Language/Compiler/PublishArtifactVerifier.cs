using System.Security.Cryptography;

namespace EplStudio.Language.Compiler;

public sealed class PublishArtifactVerifier
{
    public sealed record VerificationResult(bool IsValid, IReadOnlyList<string> Errors, IReadOnlyList<string> Sha256Manifest);

    public VerificationResult VerifyDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"发布目录不存在：{directory}");

        var errors = new List<string>();
        var manifest = new List<string>();
        string fullDirectory = Path.GetFullPath(directory);

        string[] executables = Directory.EnumerateFiles(fullDirectory, "*.exe", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (executables.Length == 0)
            errors.Add("缺少可执行入口 (*.exe)。");

        bool licenseFound = Directory.Exists(Path.Combine(fullDirectory, "ThirdPartyLicenses")) &&
            Directory.EnumerateFiles(Path.Combine(fullDirectory, "ThirdPartyLicenses"), "*", SearchOption.AllDirectories).Any();
        licenseFound |= new[] { "LICENSE", "LICENSE.txt", "LICENSE.md" }
            .Select(name => Path.Combine(fullDirectory, name))
            .Any(File.Exists);
        if (!licenseFound)
            errors.Add("缺少 ThirdPartyLicenses 下的许可证文件或根目录 LICENSE 文件。");

        foreach (string file in Directory.EnumerateFiles(fullDirectory, "*", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                     .Take(10000))
        {
            if (File.GetAttributes(file).HasFlag(FileAttributes.Directory)) continue;
            string relativePath = Path.GetRelativePath(fullDirectory, file).Replace(Path.DirectorySeparatorChar, '/');
            using FileStream stream = File.OpenRead(file);
            string hash = Convert.ToHexString(SHA256.HashData(stream));
            manifest.Add($"{hash}  {relativePath}");
        }

        if (manifest.Count == 0)
            errors.Add("发布目录中没有可校验文件。");

        return new VerificationResult(errors.Count == 0, errors, manifest);
    }

    public string WriteSha256Manifest(string directory, string outputPath)
    {
        VerificationResult result = VerifyDirectory(directory);
        if (!result.IsValid)
            throw new InvalidDataException("发布产物校验失败：" + string.Join("；", result.Errors));

        string fullOutputPath = Path.GetFullPath(outputPath);
        if (!fullOutputPath.StartsWith(Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("SHA-256 清单必须写入发布目录内。");
        if (File.Exists(fullOutputPath))
            throw new IOException("SHA-256 清单已存在，拒绝覆盖。");
        Directory.CreateDirectory(Path.GetDirectoryName(fullOutputPath)!);

        string content = string.Join(Environment.NewLine, result.Sha256Manifest) + Environment.NewLine;
        File.WriteAllText(fullOutputPath, content, new System.Text.UTF8Encoding(false));
        return fullOutputPath;
    }
}
