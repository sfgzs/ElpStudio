using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EplStudio.Runtime.Communication;

public static class FtpFunctions
{
    private const long MaximumTransferBytes = 100L * 1024 * 1024;
    private const int MaximumDirectoryListingCharacters = 10 * 1024 * 1024;

    public static string ListDirectory(string host, int port, string username, string password, string remoteDirectory = "/", bool useTls = false, int timeoutMs = 30000)
    {
        FtpWebRequest request = CreateRequest(host, port, username, password, remoteDirectory, WebRequestMethods.Ftp.ListDirectory, useTls, timeoutMs);
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        using Stream stream = response.GetResponseStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var listing = new StringBuilder();
        char[] buffer = new char[8192];
        while (true)
        {
            int read = reader.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            if (listing.Length + read > MaximumDirectoryListingCharacters)
                throw new InvalidDataException("FTP 目录清单超过 10 MiB 安全限制。");
            listing.Append(buffer, 0, read);
        }
        return listing.ToString();
    }

    public static string DownloadFile(string host, int port, string username, string password, string remotePath, string localPath, bool useTls = false, int timeoutMs = 30000)
    {
        if (string.IsNullOrWhiteSpace(localPath)) throw new ArgumentException("本地下载路径不能为空。", nameof(localPath));
        string destinationPath = Path.GetFullPath(localPath);
        string directory = Path.GetDirectoryName(destinationPath)
            ?? throw new ArgumentException("本地下载路径必须包含目录。", nameof(localPath));
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.download");
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.DownloadFile, useTls, timeoutMs);
        try
        {
            using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
            using Stream input = response.GetResponseStream();
            byte[] buffer = new byte[81920];
            long totalBytes = 0;
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                while (true)
                {
                    int read = input.Read(buffer, 0, buffer.Length);
                    if (read == 0) break;
                    totalBytes += read;
                    if (totalBytes > MaximumTransferBytes)
                        throw new InvalidDataException("FTP 下载文件超过 100 MiB 安全限制。");
                    output.Write(buffer, 0, read);
                }
                output.Flush();
            }
            File.Move(temporaryPath, destinationPath, overwrite: true);
            return destinationPath;
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public static string ResumeDownloadFile(string host, int port, string username, string password, string remotePath, string localPath, bool useTls = false, int timeoutMs = 30000)
    {
        ValidatePort(port);
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "FTP 超时必须在 100 到 120000 毫秒之间。");
        if (string.IsNullOrWhiteSpace(localPath)) throw new ArgumentException("本地下载路径不能为空。", nameof(localPath));

        Uri remoteUri = BuildUri(host, port, remotePath);
        string destinationPath = Path.GetFullPath(localPath);
        string directory = Path.GetDirectoryName(destinationPath)
            ?? throw new ArgumentException("本地下载路径必须包含目录。", nameof(localPath));
        Directory.CreateDirectory(directory);
        string partialPath = destinationPath + ".partial";
        string metadataPath = partialPath + ".json";
        string metadataTemporaryPath = metadataPath + ".tmp";
        string identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{remoteUri.AbsoluteUri}\n{username}\n{useTls}")));

        long remoteSize = GetRemoteFileSize(host, port, username, password, remotePath, useTls, timeoutMs);
        DateTimeOffset remoteModified = GetRemoteFileModified(host, port, username, password, remotePath, useTls, timeoutMs);
        if (remoteSize < 0)
            throw new InvalidDataException("FTP 服务端没有返回有效文件大小，无法安全续传。");
        if (remoteSize > MaximumTransferBytes)
            throw new InvalidDataException("FTP 下载文件超过 100 MiB 安全限制。");

        FtpResumeMetadata? metadata = LoadResumeMetadata(metadataPath);
        long offset = 0;
        if (File.Exists(partialPath))
        {
            if (metadata is null || metadata.Identity != identity || metadata.RemoteSize != remoteSize || metadata.RemoteModified != remoteModified)
            {
                File.Delete(partialPath);
                if (File.Exists(metadataPath)) File.Delete(metadataPath);
            }
            else
            {
                offset = new FileInfo(partialPath).Length;
                if (offset > remoteSize || offset > MaximumTransferBytes)
                    throw new InvalidDataException("FTP 部分下载文件长度与服务器不一致；请删除 .partial 文件后重试。");
                if (offset == remoteSize)
                {
                    File.Move(partialPath, destinationPath, overwrite: true);
                    File.Delete(metadataPath);
                    return destinationPath;
                }
            }
        }
        else if (File.Exists(metadataPath))
        {
            File.Delete(metadataPath);
        }

        SaveResumeMetadata(metadataPath, metadataTemporaryPath, new FtpResumeMetadata(identity, remoteSize, remoteModified));
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.DownloadFile, useTls, timeoutMs);
        request.ContentOffset = offset;
        try
        {
            using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
            using Stream input = response.GetResponseStream();
            byte[] buffer = new byte[81920];
            long totalBytes = offset;
            using (var output = new FileStream(partialPath, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
            {
                while (true)
                {
                    int read = input.Read(buffer, 0, buffer.Length);
                    if (read == 0) break;
                    totalBytes += read;
                    if (totalBytes > MaximumTransferBytes)
                        throw new InvalidDataException("FTP 下载文件超过 100 MiB 安全限制。");
                    output.Write(buffer, 0, read);
                }
                output.Flush();
            }

            if (totalBytes != remoteSize)
                throw new IOException($"FTP 下载未完整：服务器文件为 {remoteSize} 字节，已收到 {totalBytes} 字节；再次调用可尝试续传。");
            long verifiedSize = GetRemoteFileSize(host, port, username, password, remotePath, useTls, timeoutMs);
            DateTimeOffset verifiedModified = GetRemoteFileModified(host, port, username, password, remotePath, useTls, timeoutMs);
            if (verifiedSize != remoteSize || verifiedModified != remoteModified)
                throw new IOException("FTP 远程文件在下载期间发生变化；未替换目标文件，重新调用将丢弃旧部分数据并重新下载。");
            File.Move(partialPath, destinationPath, overwrite: true);
            if (File.Exists(metadataPath)) File.Delete(metadataPath);
            return destinationPath;
        }
        finally
        {
            if (File.Exists(metadataTemporaryPath)) File.Delete(metadataTemporaryPath);
        }
    }

    private sealed record FtpResumeMetadata(string Identity, long RemoteSize, DateTimeOffset RemoteModified);
    private sealed record FtpUploadResumeMetadata(string Identity, string TemporaryRemotePath);

    public static bool ResumeUploadFile(string host, int port, string username, string password, string localPath, string remotePath, bool useTls = false, int timeoutMs = 30000)
    {
        ValidatePort(port);
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "FTP 超时必须在 100 到 120000 毫秒之间。");
        if (string.IsNullOrWhiteSpace(localPath)) throw new ArgumentException("本地上传路径不能为空。", nameof(localPath));

        Uri remoteUri = BuildUri(host, port, remotePath);
        string sourcePath = Path.GetFullPath(localPath);
        using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        long sourceSize = source.Length;
        if (sourceSize > MaximumTransferBytes)
            throw new InvalidDataException("FTP 上传文件超过 100 MiB 安全限制。");

        string sourceHash = Convert.ToHexString(SHA256.HashData(source));
        source.Position = 0;
        string identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{remoteUri.AbsoluteUri}\n{username}\n{useTls}\n{sourceSize}\n{sourceHash}")));
        string metadataPath = sourcePath + ".ftp-upload.json";
        string metadataTemporaryPath = metadataPath + ".tmp";
        FtpUploadResumeMetadata? metadata = LoadUploadResumeMetadata(metadataPath);
        bool isNewTransfer = metadata is null;
        if (metadata is not null && metadata.Identity != identity)
            throw new InvalidDataException("FTP 续传信息与当前本地文件或远程目标不一致。为避免覆盖其他任务，请删除本地 .ftp-upload.json 文件后重新上传；旧远端临时文件不会自动删除。");
        if (metadata is not null && !IsExpectedUploadTemporaryPath(remotePath, metadata.TemporaryRemotePath))
            throw new InvalidDataException("FTP 上传续传元数据中的远程临时路径无效；请检查本地 .ftp-upload.json 文件。");

        if (metadata is null)
        {
            string normalizedRemotePath = remotePath.Replace('\\', '/');
            string temporaryRemotePath = normalizedRemotePath + ".eplstudio-" + Guid.NewGuid().ToString("N") + ".partial";
            metadata = new FtpUploadResumeMetadata(identity, temporaryRemotePath);
            SaveUploadResumeMetadata(metadataPath, metadataTemporaryPath, metadata);
        }

        long offset = isNewTransfer ? 0 : GetRemoteFileSize(host, port, username, password, metadata.TemporaryRemotePath, useTls, timeoutMs);
        if (offset < 0 || offset > sourceSize || offset > MaximumTransferBytes)
            throw new InvalidDataException("FTP 远端临时文件长度超出本地源文件；为避免破坏数据，请检查并删除远端临时文件及本地 .ftp-upload.json 后重试。");

        if (offset < sourceSize)
        {
            FtpWebRequest request = CreateRequest(host, port, username, password, metadata.TemporaryRemotePath, WebRequestMethods.Ftp.UploadFile, useTls, timeoutMs);
            request.ContentOffset = offset;
            request.ContentLength = sourceSize - offset;
            source.Position = offset;
            using (Stream output = request.GetRequestStream())
            {
                byte[] buffer = new byte[81920];
                long transferred = offset;
                while (true)
                {
                    int read = source.Read(buffer, 0, buffer.Length);
                    if (read == 0) break;
                    transferred += read;
                    if (transferred > MaximumTransferBytes)
                        throw new InvalidDataException("FTP 上传文件超过 100 MiB 安全限制。");
                    output.Write(buffer, 0, read);
                }
            }
            using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
            if (response.StatusCode is not (FtpStatusCode.ClosingData or FtpStatusCode.FileActionOK))
                throw new IOException($"FTP 服务端未确认临时文件上传完成：{response.StatusDescription}");
        }

        long uploadedSize = GetRemoteFileSize(host, port, username, password, metadata.TemporaryRemotePath, useTls, timeoutMs);
        if (uploadedSize != sourceSize)
            throw new IOException($"FTP 临时文件尚未完整：本地为 {sourceSize} 字节，远端为 {uploadedSize} 字节；再次调用可尝试续传。");

        FtpWebRequest renameRequest = CreateRequest(host, port, username, password, metadata.TemporaryRemotePath, WebRequestMethods.Ftp.Rename, useTls, timeoutMs);
        renameRequest.RenameTo = remotePath.Replace('\\', '/');
        using (FtpWebResponse renameResponse = (FtpWebResponse)renameRequest.GetResponse())
        {
            if (renameResponse.StatusCode != FtpStatusCode.FileActionOK)
                throw new IOException($"FTP 服务端未确认临时文件改名：{renameResponse.StatusDescription}");
        }
        if (File.Exists(metadataPath)) File.Delete(metadataPath);
        return true;
    }

    private static bool IsExpectedUploadTemporaryPath(string remotePath, string temporaryRemotePath)
    {
        string prefix = remotePath.Replace('\\', '/') + ".eplstudio-";
        if (!temporaryRemotePath.StartsWith(prefix, StringComparison.Ordinal) || !temporaryRemotePath.EndsWith(".partial", StringComparison.Ordinal))
            return false;
        string token = temporaryRemotePath[prefix.Length..^".partial".Length];
        return Guid.TryParseExact(token, "N", out _);
    }

    private static FtpUploadResumeMetadata? LoadUploadResumeMetadata(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<FtpUploadResumeMetadata>(File.ReadAllText(path))
                ?? throw new InvalidDataException("FTP 上传续传元数据为空；请删除本地 .ftp-upload.json 后重试。");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("FTP 上传续传元数据损坏；请删除本地 .ftp-upload.json 后重试。", exception);
        }
    }

    private static void SaveUploadResumeMetadata(string path, string temporaryPath, FtpUploadResumeMetadata metadata)
    {
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(metadata));
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static long GetRemoteFileSize(string host, int port, string username, string password, string remotePath, bool useTls, int timeoutMs)
    {
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.GetFileSize, useTls, timeoutMs);
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        return response.ContentLength;
    }

    private static DateTimeOffset GetRemoteFileModified(string host, int port, string username, string password, string remotePath, bool useTls, int timeoutMs)
    {
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.GetDateTimestamp, useTls, timeoutMs);
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        return response.LastModified.ToUniversalTime();
    }

    private static FtpResumeMetadata? LoadResumeMetadata(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<FtpResumeMetadata>(File.ReadAllText(path))
                ?? throw new InvalidDataException("FTP 断点续传元数据为空；请删除对应的 .partial 文件和 .partial.json 后重试。");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("FTP 断点续传元数据损坏；请删除对应的 .partial 文件和 .partial.json 后重试。", exception);
        }
    }

    private static void SaveResumeMetadata(string path, string temporaryPath, FtpResumeMetadata metadata)
    {
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(metadata));
        File.Move(temporaryPath, path, overwrite: true);
    }

    public static bool UploadFile(string host, int port, string username, string password, string localPath, string remotePath, bool useTls = false, int timeoutMs = 30000)
    {
        if (string.IsNullOrWhiteSpace(localPath)) throw new ArgumentException("本地上传路径不能为空。", nameof(localPath));
        string sourcePath = Path.GetFullPath(localPath);
        var sourceInfo = new FileInfo(sourcePath);
        if (!sourceInfo.Exists) throw new FileNotFoundException("FTP 上传源文件不存在。", sourcePath);
        if (sourceInfo.Length > MaximumTransferBytes)
            throw new InvalidDataException("FTP 上传文件超过 100 MiB 安全限制。");

        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.UploadFile, useTls, timeoutMs);
        request.ContentLength = sourceInfo.Length;
        using (Stream output = request.GetRequestStream())
        using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            byte[] buffer = new byte[81920];
            long totalBytes = 0;
            while (true)
            {
                int read = input.Read(buffer, 0, buffer.Length);
                if (read == 0) break;
                totalBytes += read;
                if (totalBytes > MaximumTransferBytes)
                    throw new InvalidDataException("FTP 上传文件超过 100 MiB 安全限制。");
                output.Write(buffer, 0, read);
            }
        }
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        return response.StatusCode is FtpStatusCode.ClosingData or FtpStatusCode.FileActionOK;
    }

    public static bool DeleteFile(string host, int port, string username, string password, string remotePath, bool useTls = false, int timeoutMs = 30000)
    {
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.DeleteFile, useTls, timeoutMs);
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        return response.StatusCode == FtpStatusCode.FileActionOK;
    }

    public static bool CreateDirectory(string host, int port, string username, string password, string remotePath, bool useTls = false, int timeoutMs = 30000)
    {
        FtpWebRequest request = CreateRequest(host, port, username, password, remotePath, WebRequestMethods.Ftp.MakeDirectory, useTls, timeoutMs);
        using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        return response.StatusCode == FtpStatusCode.PathnameCreated;
    }

    private static FtpWebRequest CreateRequest(string host, int port, string username, string password, string remotePath, string method, bool useTls, int timeoutMs)
    {
        ValidatePort(port);
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "FTP 超时必须在 100 到 120000 毫秒之间。");
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("FTP 用户名不能为空。", nameof(username));
        if (password is null) throw new ArgumentNullException(nameof(password));
        Uri uri = BuildUri(host, port, remotePath);
        var request = (FtpWebRequest)WebRequest.Create(uri);
        request.Method = method;
        request.Credentials = new NetworkCredential(username, password);
        request.EnableSsl = useTls;
        request.UsePassive = true;
        request.UseBinary = true;
        request.KeepAlive = false;
        request.Proxy = null;
        request.Timeout = timeoutMs;
        request.ReadWriteTimeout = timeoutMs;
        return request;
    }

    private static Uri BuildUri(string host, int port, string remotePath)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Contains('/') || host.Contains('\\') || host.Contains('@') || host.Contains('\r') || host.Contains('\n') ||
            Uri.CheckHostName(host.Trim()) == UriHostNameType.Unknown)
            throw new ArgumentException("FTP 主机必须是有效的纯主机名或 IP 地址，不得包含路径、凭据或换行符。", nameof(host));
        if (string.IsNullOrWhiteSpace(remotePath) || remotePath.Contains('\r') || remotePath.Contains('\n') || remotePath.Contains('?') || remotePath.Contains('#'))
            throw new ArgumentException("FTP 远程路径不能为空，也不能包含换行符、查询或片段字符。", nameof(remotePath));
        string normalizedPath = remotePath.Replace('\\', '/');
        string escapedPath = string.Join('/', normalizedPath.Split('/').Select(Uri.EscapeDataString));
        return new UriBuilder(Uri.UriSchemeFtp, host.Trim(), port, escapedPath).Uri;
    }

    private static void ValidatePort(int port)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port), "FTP 端口必须在 1 到 65535 之间。");
    }
}
