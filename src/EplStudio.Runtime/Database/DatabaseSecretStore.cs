using System.Security.Cryptography;

namespace EplStudio.Runtime.Database;

public static class DatabaseSecretStore
{
    private const int MaximumProtectedCredentialBytes = 65536;

    public static string ReadProtectedText(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("受保护数据库凭据仅支持 Windows CurrentUser DPAPI。");

        string fullPath = Path.GetFullPath(path);
        var file = new FileInfo(fullPath);
        if (!file.Exists)
            throw new FileNotFoundException("受保护数据库凭据文件不存在。", fullPath);
        if (file.Length is < 1 or > MaximumProtectedCredentialBytes)
            throw new InvalidDataException("受保护数据库凭据文件必须是 1 到 64 KiB。");

        string protectedBase64 = File.ReadAllText(fullPath, System.Text.Encoding.UTF8).Trim();
        if (protectedBase64.Length == 0)
            throw new InvalidDataException("受保护数据库凭据文件为空。");
        return CryptoFunctions.UnprotectTextForCurrentWindowsUser(protectedBase64);
    }
}
