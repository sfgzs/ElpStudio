using System.Globalization;
using System.Text.Json;

namespace EplStudio.Runtime.Database;

public sealed record DatabaseConnectionProfile
{
    public string Provider { get; init; } = "";
    public string Host { get; init; } = "";
    public int Port { get; init; }
    public string DatabaseName { get; init; } = "";
    public string UserName { get; init; } = "";
    public string SecretFilePath { get; init; } = "";
    public bool UseTls { get; init; }
    public int TimeoutMs { get; init; } = 10000;

    public static DatabaseConnectionProfile Validate(
        string provider,
        string host,
        int port,
        string databaseName,
        string userName,
        string secretFilePath,
        bool useTls,
        int timeoutMs)
    {
        string normalizedProvider = provider.Trim().ToUpperInvariant();
        if (normalizedProvider is not ("MYSQL" or "SQLSERVER" or "ACCESS" or "SQLITE"))
            throw new ArgumentException("数据库供应商必须是 SQLite、MySQL、SQLServer 或 Access。", nameof(provider));

        if (normalizedProvider == "SQLITE")
            throw new NotSupportedException("SQLite 继续使用 SqliteDataSource 参数化 API，不通过远程连接配置加载。");

        if (normalizedProvider != "ACCESS" && (string.IsNullOrWhiteSpace(host) || host.Length > 255))
            throw new ArgumentException("数据库主机不能为空且不能超过 255 个字符。", nameof(host));
        if (host.Length > 255)
            throw new ArgumentException("数据库主机不能超过 255 个字符。", nameof(host));
        if (normalizedProvider == "ACCESS")
        {
            if (port != 0)
                throw new ArgumentException("Access 不使用网络端口。", nameof(port));
        }
        else if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "数据库端口必须在 1 到 65535 之间。");
        }
        if (string.IsNullOrWhiteSpace(databaseName) || databaseName.Length > 255)
            throw new ArgumentException("数据库名称不能为空且不能超过 255 个字符。", nameof(databaseName));
        if (normalizedProvider != "ACCESS" && (string.IsNullOrWhiteSpace(userName) || userName.Length > 255))
            throw new ArgumentException("数据库用户名不能为空且不能超过 255 个字符。", nameof(userName));
        if (userName.Length > 255)
            throw new ArgumentException("数据库用户名不能超过 255 个字符。", nameof(userName));
        if (string.IsNullOrWhiteSpace(secretFilePath) || secretFilePath.Length > 1024)
            throw new ArgumentException("凭据保护文件路径不能为空且不能超过 1024 个字符。", nameof(secretFilePath));
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "数据库连接超时必须在 100 到 120000 毫秒之间。");
        if (normalizedProvider == "ACCESS" && useTls)
            throw new ArgumentException("Access 本地文件连接不支持 TLS 参数。", nameof(useTls));
        if (normalizedProvider == "MYSQL" || normalizedProvider == "SQLSERVER")
        {
            if (!File.Exists(secretFilePath))
                throw new FileNotFoundException("受保护凭据文件不存在；不会读取或记录凭据内容。", secretFilePath);
            var secretFile = new FileInfo(secretFilePath);
            if (secretFile.Length is < 1 or > 65536)
                throw new InvalidDataException("受保护凭据文件必须是 1 到 64 KiB 的普通文件。");
        }


        return new DatabaseConnectionProfile
        {
            Provider = normalizedProvider,
            Host = host.Trim(),
            Port = port,
            DatabaseName = databaseName.Trim(),
            UserName = userName.Trim(),
            SecretFilePath = Path.GetFullPath(secretFilePath),
            UseTls = useTls,
            TimeoutMs = timeoutMs,
        };
    }

    public string ToRedactedJson()
    {
        var redacted = new
        {
            Provider,
            Host,
            Port,
            DatabaseName,
            UserName,
            SecretFilePath,
            UseTls,
            TimeoutMs,
            Secret = "[PROTECTED]",
        };
        return JsonSerializer.Serialize(redacted, new JsonSerializerOptions { WriteIndented = false });
    }
}
