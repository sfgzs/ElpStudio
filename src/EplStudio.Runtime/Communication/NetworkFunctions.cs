using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

namespace EplStudio.Runtime.Communication;

public static class NetworkFunctions
{
    private static readonly HttpClient HttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    public static string HttpGetText(string url, int timeoutMs = 10000)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ValidateHttpUrl(url));
        return SendHttpRequest(request, timeoutMs);
    }

    public static string HttpPostText(string url, string body, string contentType = "text/plain", int timeoutMs = 10000)
    {
        Uri target = ValidateHttpUrl(url);
        if (!MediaTypeHeaderValue.TryParse(contentType, out MediaTypeHeaderValue? mediaType) || string.IsNullOrWhiteSpace(mediaType.MediaType))
            throw new ArgumentException("HTTP Content-Type 无效。", nameof(contentType));

        using var request = new HttpRequestMessage(HttpMethod.Post, target)
        {
            Content = new StringContent(body ?? string.Empty, Encoding.UTF8, mediaType.MediaType),
        };
        return SendHttpRequest(request, timeoutMs);
    }

    public static string HttpRequestText(string method, string url, string body = "", string headers = "", string contentType = "application/json", int timeoutMs = 10000)
    {
        using HttpRequestMessage request = CreateHttpRequest(method, url, body, headers, contentType);
        return SendHttpRequest(request, timeoutMs);
    }

    public static string HttpProxyRequestText(string method, string url, string proxyUrl, string body = "", string headers = "", string contentType = "application/json", int timeoutMs = 10000)
    {
        using HttpRequestMessage request = CreateHttpRequest(method, url, body, headers, contentType);
        return SendHttpRequest(request, timeoutMs, proxyUrl);
    }

    public static string HttpDownloadFile(string url, string destinationPath, int timeoutMs = 30000) =>
        HttpDownloadFileCore(url, destinationPath, timeoutMs, null);

    public static string HttpProxyDownloadFile(string url, string destinationPath, string proxyUrl, int timeoutMs = 30000) =>
        HttpDownloadFileCore(url, destinationPath, timeoutMs, proxyUrl);

    public static string HttpResumeDownloadFile(string url, string destinationPath, int timeoutMs = 30000) =>
        HttpResumeDownloadFileCore(url, destinationPath, null, timeoutMs);

    public static string HttpProxyResumeDownloadFile(string url, string destinationPath, string proxyUrl, int timeoutMs = 30000) =>
        HttpResumeDownloadFileCore(url, destinationPath, proxyUrl, timeoutMs);

    private static string HttpDownloadFileCore(string url, string destinationPath, int timeoutMs, string? proxyUrl)
    {
        ValidateTimeout(timeoutMs);
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("下载目标路径不能为空。", nameof(destinationPath));
        string fullPath = Path.GetFullPath(destinationPath);
        string directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("下载目标路径必须包含目录。", nameof(destinationPath));
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.download");
        using var request = new HttpRequestMessage(HttpMethod.Get, ValidateHttpUrl(url));
        using var cancellation = new CancellationTokenSource(timeoutMs);
        try
        {
            using HttpClient? proxyClient = CreateProxyHttpClient(proxyUrl);
            HttpClient client = proxyClient ?? HttpClient;
            using HttpResponseMessage response = client.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token);
            response.EnsureSuccessStatusCode();
            const long maximumDownloadBytes = 100L * 1024 * 1024;
            if (response.Content.Headers.ContentLength is long length && length > maximumDownloadBytes)
                throw new InvalidDataException("HTTP 下载文件超过 100 MiB 安全限制。");
            using Stream input = response.Content.ReadAsStream(cancellation.Token);
            byte[] buffer = new byte[81920];
            long totalBytes = 0;
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                while (true)
                {
                    int read = input.ReadAsync(buffer.AsMemory(), cancellation.Token).GetAwaiter().GetResult();
                    if (read == 0) break;
                    totalBytes += read;
                    if (totalBytes > maximumDownloadBytes)
                        throw new InvalidDataException("HTTP 下载文件超过 100 MiB 安全限制。");
                    output.Write(buffer, 0, read);
                }
                output.Flush();
            }
            File.Move(temporaryPath, fullPath, overwrite: true);
            return fullPath;
        }
        catch (OperationCanceledException ex) when (cancellation.IsCancellationRequested)
        {
            throw new TimeoutException($"HTTP 下载超过 {timeoutMs} 毫秒超时限制。", ex);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static string HttpResumeDownloadFileCore(string url, string destinationPath, string? proxyUrl, int timeoutMs)
    {
        ValidateTimeout(timeoutMs);
        Uri target = ValidateHttpUrl(url);
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("下载目标路径不能为空。", nameof(destinationPath));
        string fullPath = Path.GetFullPath(destinationPath);
        string directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("下载目标路径必须包含目录。", nameof(destinationPath));
        Directory.CreateDirectory(directory);
        string partialPath = fullPath + ".partial";
        string metadataPath = partialPath + ".json";
        string metadataTemporaryPath = metadataPath + ".tmp";

        string urlHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(target.AbsoluteUri)));
        HttpDownloadResumeMetadata? metadata = LoadResumeMetadata(metadataPath);
        long offset = 0;
        if (File.Exists(partialPath))
        {
            if (metadata is null || !string.Equals(metadata.UrlHash, urlHash, StringComparison.Ordinal) ||
                string.IsNullOrEmpty(metadata.ETag) && metadata.LastModified is null)
            {
                File.Delete(partialPath);
                if (File.Exists(metadataPath)) File.Delete(metadataPath);
                metadata = null;
            }
            else
            {
                offset = new FileInfo(partialPath).Length;
                if (offset > MaximumDownloadBytes)
                    throw new InvalidDataException("HTTP 部分下载文件超过 100 MiB 安全限制。");
                if (metadata.TotalLength == offset)
                {
                    File.Move(partialPath, fullPath, overwrite: true);
                    File.Delete(metadataPath);
                    return fullPath;
                }
                if (metadata.TotalLength is long totalLength && offset > totalLength)
                    throw new InvalidDataException("HTTP 部分下载文件长度超过服务器声明的总长度；请删除 .partial 文件后重试。");
            }
        }
        else if (File.Exists(metadataPath))
        {
            File.Delete(metadataPath);
            metadata = null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, target);
        if (offset > 0 && metadata is not null)
        {
            request.Headers.Range = new RangeHeaderValue(offset, null);
            request.Headers.IfRange = !string.IsNullOrEmpty(metadata.ETag)
                ? new RangeConditionHeaderValue(EntityTagHeaderValue.Parse(metadata.ETag))
                : new RangeConditionHeaderValue(metadata.LastModified!.Value);
        }

        using var cancellation = new CancellationTokenSource(timeoutMs);
        try
        {
            using HttpClient? proxyClient = CreateProxyHttpClient(proxyUrl);
            HttpClient client = proxyClient ?? HttpClient;
            using HttpResponseMessage response = client.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token);
            bool append = offset > 0 && response.StatusCode == HttpStatusCode.PartialContent;
            if (append)
            {
                ContentRangeHeaderValue? range = response.Content.Headers.ContentRange;
                if (range?.Unit != "bytes" || range.From != offset || range.To is null || range.To < offset)
                    throw new InvalidDataException("HTTP 服务器返回的断点范围与请求偏移不匹配；部分文件已保留，请检查服务器 Range 支持。");
                long expectedRangeBytes = range.To.Value - range.From!.Value + 1;
                if (response.Content.Headers.ContentLength is long rangeContentLength && rangeContentLength != expectedRangeBytes)
                    throw new InvalidDataException("HTTP 断点响应的 Content-Length 与 Content-Range 不一致；部分文件已保留。");
                EnsureResumeValidatorMatches(metadata!, response);
                response.EnsureSuccessStatusCode();
            }
            else
            {
                response.EnsureSuccessStatusCode();
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"HTTP 服务器返回不支持的断点下载状态码：{(int)response.StatusCode}。");
                offset = 0;
            }

            long? totalBytes = append ? response.Content.Headers.ContentRange?.Length : response.Content.Headers.ContentLength;
            if (totalBytes > MaximumDownloadBytes)
                throw new InvalidDataException("HTTP 下载文件超过 100 MiB 安全限制。");
            string? etag = GetStrongETag(response) ?? (append ? metadata?.ETag : null);
            DateTimeOffset? lastModified = response.Content.Headers.LastModified ?? (append ? metadata?.LastModified : null);
            var updatedMetadata = new HttpDownloadResumeMetadata(urlHash, etag, lastModified, totalBytes ?? (append ? metadata?.TotalLength : null));
            SaveResumeMetadata(metadataPath, metadataTemporaryPath, updatedMetadata);

            using Stream input = response.Content.ReadAsStream(cancellation.Token);
            byte[] buffer = new byte[81920];
            long totalWritten = offset;
            using (var output = new FileStream(partialPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
            {
                while (true)
                {
                    int read = input.ReadAsync(buffer.AsMemory(), cancellation.Token).GetAwaiter().GetResult();
                    if (read == 0) break;
                    totalWritten += read;
                    if (totalWritten > MaximumDownloadBytes)
                        throw new InvalidDataException("HTTP 下载文件超过 100 MiB 安全限制。");
                    output.Write(buffer, 0, read);
                }
                output.Flush();
            }

            if (updatedMetadata.TotalLength is long expectedLength && totalWritten != expectedLength)
                throw new IOException($"HTTP 下载未完整：预期 {expectedLength} 字节，实际 {totalWritten} 字节；再次调用可继续下载。");
            File.Move(partialPath, fullPath, overwrite: true);
            if (File.Exists(metadataPath)) File.Delete(metadataPath);
            return fullPath;
        }
        catch (OperationCanceledException ex) when (cancellation.IsCancellationRequested)
        {
            throw new TimeoutException($"HTTP 断点续传下载超过 {timeoutMs} 毫秒超时；已下载部分保留，可再次调用继续。", ex);
        }
        finally
        {
            if (File.Exists(metadataTemporaryPath)) File.Delete(metadataTemporaryPath);
        }
    }

    private const long MaximumDownloadBytes = 100L * 1024 * 1024;

    private sealed record HttpDownloadResumeMetadata(string UrlHash, string? ETag, DateTimeOffset? LastModified, long? TotalLength);

    private static HttpDownloadResumeMetadata? LoadResumeMetadata(string metadataPath)
    {
        if (!File.Exists(metadataPath)) return null;
        try
        {
            return JsonSerializer.Deserialize<HttpDownloadResumeMetadata>(File.ReadAllText(metadataPath))
                ?? throw new InvalidDataException("HTTP 断点续传元数据为空；请删除对应的 .partial 文件和 .partial.json 后重试。");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("HTTP 断点续传元数据损坏；请删除对应的 .partial 文件和 .partial.json 后重试。", exception);
        }
    }

    private static void SaveResumeMetadata(string metadataPath, string temporaryPath, HttpDownloadResumeMetadata metadata)
    {
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(metadata));
        File.Move(temporaryPath, metadataPath, overwrite: true);
    }

    private static string? GetStrongETag(HttpResponseMessage response)
    {
        EntityTagHeaderValue? etag = response.Headers.ETag;
        return etag is { IsWeak: false } ? etag.ToString() : null;
    }

    private static void EnsureResumeValidatorMatches(HttpDownloadResumeMetadata metadata, HttpResponseMessage response)
    {
        string? responseETag = GetStrongETag(response);
        if (!string.IsNullOrEmpty(metadata.ETag) && responseETag is not null && !string.Equals(metadata.ETag, responseETag, StringComparison.Ordinal))
            throw new InvalidDataException("HTTP 服务器实体标识与部分下载文件不一致；为防止文件损坏，已停止续传。");
        DateTimeOffset? responseLastModified = response.Content.Headers.LastModified;
        if (metadata.ETag is null && metadata.LastModified is not null && responseLastModified is not null && metadata.LastModified != responseLastModified)
            throw new InvalidDataException("HTTP 服务器修改时间与部分下载文件不一致；为防止文件损坏，已停止续传。");
    }

    public static string ResolveHostName(string hostName)
    {
        if (string.IsNullOrWhiteSpace(hostName)) throw new ArgumentException("主机名不能为空。", nameof(hostName));
        return string.Join(Environment.NewLine, Dns.GetHostAddresses(hostName.Trim()).Select(address => address.ToString()));
    }

    public static string GetLocalIpAddresses() => string.Join(Environment.NewLine,
        Dns.GetHostAddresses(Dns.GetHostName())
            .Where(address => !IPAddress.IsLoopback(address))
            .Select(address => address.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase));

    public static bool PingHost(string hostName, int timeoutMs = 3000)
    {
        if (string.IsNullOrWhiteSpace(hostName)) throw new ArgumentException("Ping 主机名不能为空。", nameof(hostName));
        ValidateTimeout(timeoutMs);
        using var ping = new System.Net.NetworkInformation.Ping();
        return ping.Send(hostName.Trim(), timeoutMs).Status == System.Net.NetworkInformation.IPStatus.Success;
    }

    public static void UdpSendText(string remoteAddress, int port, string text)
    {
        IPAddress address = ParseAddress(remoteAddress, nameof(remoteAddress));
        ValidatePort(port);
        byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
        if (payload.Length > 65507)
            throw new ArgumentOutOfRangeException(nameof(text), "UDP UTF-8 数据报内容不能超过 65507 字节。");
        using var client = new UdpClient(address.AddressFamily);
        client.Send(payload, new IPEndPoint(address, port));
    }

    public static string UdpReceiveText(int port, int timeoutMs = 5000)
    {
        ValidatePort(port);
        ValidateTimeout(timeoutMs);
        using var client = new UdpClient(new IPEndPoint(IPAddress.Any, port));
        client.Client.ReceiveTimeout = timeoutMs;
        IPEndPoint remote = new(IPAddress.Any, 0);
        try
        {
            byte[] payload = client.Receive(ref remote);
            return Encoding.UTF8.GetString(payload);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
        {
            throw new TimeoutException($"UDP 接收超过 {timeoutMs} 毫秒超时限制。", ex);
        }
    }

    public static string UdpReceiveTextOnAddress(string bindAddress, int port, int timeoutMs = 5000)
    {
        IPAddress address = ParseBindAddress(bindAddress);
        ValidatePort(port);
        ValidateTimeout(timeoutMs);
        using var client = new UdpClient(new IPEndPoint(address, port));
        client.Client.ReceiveTimeout = timeoutMs;
        IPEndPoint remote = new(address, 0);
        try
        {
            byte[] payload = client.Receive(ref remote);
            return Encoding.UTF8.GetString(payload);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
        {
            throw new TimeoutException($"UDP 接收超过 {timeoutMs} 毫秒超时限制。", ex);
        }
    }

    public static void UdpBroadcastText(int port, string text)
    {
        ValidatePort(port);
        byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
        if (payload.Length > 65507)
            throw new ArgumentOutOfRangeException(nameof(text), "UDP UTF-8 数据报内容不能超过 65507 字节。");
        using var client = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        client.Send(payload, new IPEndPoint(IPAddress.Broadcast, port));
    }

    public static void UdpSendHex(string remoteAddress, int port, string hex) =>
        UdpSendBytes(remoteAddress, port, ParseHexBytes(hex));

    public static void UdpSendBytes(string remoteAddress, int port, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        IPAddress address = ParseAddress(remoteAddress, nameof(remoteAddress));
        ValidatePort(port);
        if (payload.Length > 65507)
            throw new ArgumentOutOfRangeException(nameof(payload), "UDP 单个数据报不能超过 65507 字节。");
        using var client = new UdpClient(address.AddressFamily);
        client.Send(payload, new IPEndPoint(address, port));
    }

    public static string UdpReceiveHex(string bindAddress, int port, int timeoutMs = 5000) =>
        FormatHexBytes(UdpReceiveBytes(bindAddress, port, timeoutMs));

    public static string UdpLoopbackText(int port, string text, int timeoutMs = 5000) =>
        Encoding.UTF8.GetString(UdpLoopbackBytes(port, Encoding.UTF8.GetBytes(text ?? string.Empty), timeoutMs));

    public static string UdpLoopbackHex(int port, string hex, int timeoutMs = 5000) =>
        FormatHexBytes(UdpLoopbackBytes(port, ParseHexBytes(hex), timeoutMs));

    private static byte[] UdpLoopbackBytes(int port, byte[] payload, int timeoutMs)
    {
        ValidatePort(port);
        ValidateTimeout(timeoutMs);
        if (payload.Length > 65507)
            throw new ArgumentOutOfRangeException(nameof(payload), "UDP 单个数据报不能超过 65507 字节。");
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        client.Client.ReceiveTimeout = timeoutMs;
        client.Send(payload, new IPEndPoint(IPAddress.Loopback, port));
        IPEndPoint remote = new(IPAddress.Loopback, 0);
        try
        {
            return client.Receive(ref remote);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
        {
            throw new TimeoutException($"UDP 本机回环接收超过 {timeoutMs} 毫秒超时限制。", ex);
        }
    }

    public static byte[] UdpReceiveBytes(string bindAddress, int port, int timeoutMs = 5000)
    {
        IPAddress address = ParseBindAddress(bindAddress);
        ValidatePort(port);
        ValidateTimeout(timeoutMs);
        using var client = new UdpClient(new IPEndPoint(address, port));
        client.Client.ReceiveTimeout = timeoutMs;
        IPEndPoint remote = new(address, 0);
        try
        {
            return client.Receive(ref remote);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
        {
            throw new TimeoutException($"UDP 接收超过 {timeoutMs} 毫秒超时限制。", ex);
        }
    }

    public static byte[] ParseHexBytes(string hex)
    {
        if (hex is null) throw new ArgumentNullException(nameof(hex));
        if (hex.Length > 4 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(hex), "HEX 输入文本超过 4 MiB 安全限制。");
        string compact = new string(hex.Where(character => !char.IsWhiteSpace(character) && character is not (':' or '-' or '_')).ToArray());
        if (compact.Length > 2 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(hex), "HEX 数据超过 1 MiB 安全限制。");
        if (compact.Length % 2 != 0)
            throw new FormatException("HEX 数据必须由成对的十六进制数字组成。");
        byte[] payload = new byte[compact.Length / 2];
        for (int index = 0; index < payload.Length; index++)
        {
            if (!byte.TryParse(compact.AsSpan(index * 2, 2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out payload[index]))
                throw new FormatException($"HEX 数据在第 {index * 2 + 1} 个字符附近包含无效内容。");
        }
        return payload;
    }

    public static string FormatHexBytes(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length > 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(payload), "HEX 格式化数据超过 1 MiB 安全限制。");
        if (payload.Length == 0) return string.Empty;
        const string digits = "0123456789ABCDEF";
        char[] formatted = new char[payload.Length * 3 - 1];
        for (int index = 0; index < payload.Length; index++)
        {
            int position = index * 3;
            formatted[position] = digits[payload[index] >> 4];
            formatted[position + 1] = digits[payload[index] & 0x0F];
            if (index < payload.Length - 1) formatted[position + 2] = ' ';
        }
        return new string(formatted);
    }

    public static string LocalTimestamp() => DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", System.Globalization.CultureInfo.InvariantCulture);

    private static string SendHttpRequest(HttpRequestMessage request, int timeoutMs, string? proxyUrl = null)
    {
        ValidateTimeout(timeoutMs);
        using var cancellation = new CancellationTokenSource(timeoutMs);
        try
        {
            using HttpClient? proxyClient = CreateProxyHttpClient(proxyUrl);
            HttpClient client = proxyClient ?? HttpClient;
            using HttpResponseMessage response = client.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token);
            response.EnsureSuccessStatusCode();
            return response.Content.ReadAsStringAsync(cancellation.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException ex) when (cancellation.IsCancellationRequested)
        {
            throw new TimeoutException($"HTTP 请求超过 {timeoutMs} 毫秒超时限制。", ex);
        }
    }

    private static HttpRequestMessage CreateHttpRequest(string method, string url, string body, string headers, string contentType)
    {
        if (string.IsNullOrWhiteSpace(method)) throw new ArgumentException("HTTP 方法不能为空。", nameof(method));
        HttpMethod httpMethod;
        try
        {
            httpMethod = new HttpMethod(method.Trim());
        }
        catch (FormatException exception)
        {
            throw new ArgumentException($"无效的 HTTP 方法：{method}", nameof(method), exception);
        }

        var request = new HttpRequestMessage(httpMethod, ValidateHttpUrl(url));
        try
        {
            if (!string.IsNullOrEmpty(body) || httpMethod != HttpMethod.Get && httpMethod != HttpMethod.Head)
            {
                if (!MediaTypeHeaderValue.TryParse(contentType, out MediaTypeHeaderValue? mediaType) || string.IsNullOrWhiteSpace(mediaType.MediaType))
                    throw new ArgumentException("HTTP Content-Type 无效。", nameof(contentType));
                request.Content = new StringContent(body ?? string.Empty, Encoding.UTF8, mediaType.MediaType);
            }

            foreach (string line in (headers ?? string.Empty).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int separator = line.IndexOf(':');
                if (separator <= 0) throw new ArgumentException($"HTTP 请求头格式无效：{line}", nameof(headers));
                string name = line[..separator].Trim();
                string value = line[(separator + 1)..].Trim();
                if (name.Length == 0) throw new ArgumentException("HTTP 请求头名称不能为空。", nameof(headers));
                if (request.Content is not null && request.Content.Headers.TryAddWithoutValidation(name, value)) continue;
                request.Headers.Add(name, value);
            }
            return request;
        }
        catch
        {
            request.Dispose();
            throw;
        }
    }

    private static HttpClient? CreateProxyHttpClient(string? proxyUrl)
    {
        if (string.IsNullOrWhiteSpace(proxyUrl)) return null;
        if (!Uri.TryCreate(proxyUrl.Trim(), UriKind.Absolute, out Uri? proxyUri) || proxyUri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(proxyUri.UserInfo))
            throw new ArgumentException("代理地址必须是有效的 http:// 或 https:// URL，且不能在 URL 中嵌入用户名或密码。", nameof(proxyUrl));

        var handler = new SocketsHttpHandler
        {
            Proxy = new WebProxy(proxyUri),
            UseProxy = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        return new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    }

    private static Uri ValidateHttpUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https"))
            throw new ArgumentException("URL 必须是有效的 http:// 或 https:// 地址。", nameof(url));
        return uri;
    }

    private static IPAddress ParseAddress(string address, string parameterName)
    {
        if (IPAddress.TryParse(address, out IPAddress? parsed)) return parsed;
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException("UDP 目标地址不能为空。", parameterName);
        return Dns.GetHostAddresses(address.Trim())
            .FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork)
            ?? throw new ArgumentException($"UDP 目标主机没有可用 IPv4 地址：{address}", parameterName);
    }

    private static IPAddress ParseBindAddress(string address)
    {
        IPAddress parsed = ParseAddress(address, nameof(address));
        if (!IPAddress.IsLoopback(parsed) && !Dns.GetHostAddresses(Dns.GetHostName()).Contains(parsed))
            throw new ArgumentException("UDP 接收只能绑定 loopback 或本机已配置的 IPv4 地址；不支持绑定远程地址。", nameof(address));
        return parsed;
    }

    private static void ValidatePort(int port)
    {
        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "UDP 端口必须在 1 到 65535 之间。");
    }

    private static void ValidateTimeout(int timeoutMs)
    {
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "网络超时必须在 100 到 120000 毫秒之间。");
    }
}
