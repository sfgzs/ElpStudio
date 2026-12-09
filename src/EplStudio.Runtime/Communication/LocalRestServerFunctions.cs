using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace EplStudio.Runtime.Communication;

public static class LocalRestServerFunctions
{
    private static readonly object Sync = new();
    private static LocalRestServerComponent? _server;
    private static LocalTlsTestServerComponent? _tlsServer;

    public static void Start(int port)
    {
        lock (Sync)
        {
            if (_server is not null)
                throw new InvalidOperationException("本机 REST 服务已经启动；请先停止现有服务。");

            var server = new LocalRestServerComponent(port);
            server.Start();
            _server = server;
        }
    }

    public static string HandleOneRequest(int timeoutMs = 10000)
    {
        LocalRestServerComponent server;
        lock (Sync)
        {
            server = _server ?? throw new InvalidOperationException("本机 REST 服务尚未启动。");
        }
        return server.HandleOneRequest(timeoutMs);
    }

    public static void Stop()
    {
        LocalRestServerComponent? server;
        lock (Sync)
        {
            server = _server;
            _server = null;
        }
        server?.Dispose();
    }

    public static void ConfigureFault(string mode, int delayMs = 0)
    {
        LocalRestServerComponent server;
        lock (Sync)
        {
            server = _server ?? throw new InvalidOperationException("本机 REST 服务尚未启动。");
        }
        server.ConfigureFault(mode, delayMs);
    }

    public static void ClearFault() => ConfigureFault("none", 0);

    public static void StartTlsTestServer(int port)
    {
        lock (Sync)
        {
            if (_tlsServer is not null)
                throw new InvalidOperationException("本机 TLS 测试服务已经启动；请先停止现有服务。");
            var server = new LocalTlsTestServerComponent(port);
            server.Start();
            _tlsServer = server;
        }
    }

    public static void StopTlsTestServer()
    {
        LocalTlsTestServerComponent? server;
        lock (Sync)
        {
            server = _tlsServer;
            _tlsServer = null;
        }
        server?.Dispose();
    }

    public static string RunLoopbackFraming(string mode, int fixedWidth = 4)
    {
        if (fixedWidth is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(fixedWidth), "定长帧宽度必须在 1 到 64 字节之间。");
        string normalized = mode.Trim().ToLowerInvariant();
        if (normalized is not ("delimiter" or "fixed" or "length-prefix" or "长度前缀"))
            throw new ArgumentException("分帧模式仅允许 delimiter、fixed 或 length-prefix。");

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        byte[] firstChunk;
        byte[] secondChunk;
        int maximumFrames;

        if (normalized == "delimiter")
        {
            firstChunk = Encoding.UTF8.GetBytes("TEMP=23.5|");
            secondChunk = Encoding.UTF8.GetBytes("PRESS=1.2|STATE=RUN|");
            maximumFrames = 32;
        }
        else if (normalized == "fixed")
        {
            byte[] payload = Encoding.UTF8.GetBytes("ABCD" + "EFGH" + "IJ");
            firstChunk = payload.Take(Math.Min(payload.Length, fixedWidth * 2)).ToArray();
            secondChunk = payload.Skip(firstChunk.Length).ToArray();
            maximumFrames = 32;
        }
        else
        {
            firstChunk = BuildLengthPrefixedFrames(new[] { "AB", "CDEF", "G" });
            secondChunk = Array.Empty<byte>();
            maximumFrames = 32;
        }

        Task<(List<string> Frames, int ResidualBytes, int TotalBytes)> receiveTask = Task.Run(() =>
            ReceiveLoopbackFrames(listener, normalized, fixedWidth, maximumFrames));

        using (var client = new TcpClient(AddressFamily.InterNetwork))
        {
            client.Connect(IPAddress.Loopback, port);
            client.ReceiveTimeout = 3000;
            client.SendTimeout = 3000;
            using NetworkStream stream = client.GetStream();
            stream.Write(firstChunk, 0, firstChunk.Length);
            stream.Flush();
            if (secondChunk.Length > 0)
            {
                Thread.Sleep(25);
                stream.Write(secondChunk, 0, secondChunk.Length);
                stream.Flush();
            }
            stream.ReadTimeout = 3000;
        }

        (List<string> Frames, int ResidualBytes, int TotalBytes) result =
            receiveTask.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();

        string frames = result.Frames.Count == 0 ? "(none)" : string.Join(" | ", result.Frames.Select(frame => "[" + frame + "]"));
        return $"本机 TCP 回环；分帧={normalized}；发送字节={result.TotalBytes}；完整帧={result.Frames.Count}；帧={frames}；半帧残余={result.ResidualBytes} 字节";
    }

    private static byte[] BuildLengthPrefixedFrames(string[] frames)
    {
        using var output = new MemoryStream();
        foreach (string frame in frames)
        {
            byte[] payload = Encoding.UTF8.GetBytes(frame);
            if (payload.Length is < 1 or > 65535)
                throw new ArgumentException("长度前缀演练帧必须在 1 到 65535 字节之间。");
            output.WriteByte((byte)(payload.Length >> 8));
            output.WriteByte((byte)(payload.Length & 0xff));
            output.Write(payload, 0, payload.Length);
        }
        return output.ToArray();
    }

    private static (List<string> Frames, int ResidualBytes, int TotalBytes) ReceiveLoopbackFrames(
        TcpListener listener, string mode, int fixedWidth, int maximumFrames)
    {
        using TcpClient client = listener.AcceptTcpClient();
        client.ReceiveTimeout = 3000;
        using NetworkStream stream = client.GetStream();
        var accumulator = new MemoryStream();
        byte[] buffer = new byte[7];
        var frames = new List<string>();
        int totalBytes = 0;

        while (true)
        {
            int read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0) break;
            accumulator.Write(buffer, 0, read);
            totalBytes += read;

            byte[] available = accumulator.ToArray();
            if (mode == "delimiter")
            {
                int start = 0;
                while (frames.Count < maximumFrames)
                {
                    int delimiter = Array.IndexOf(available, (byte)'|', start);
                    if (delimiter < 0) break;
                    int length = delimiter - start;
                    if (length > 0) frames.Add(Encoding.UTF8.GetString(available, start, length));
                    start = delimiter + 1;
                }
                if (start > 0)
                {
                    accumulator.SetLength(0);
                    accumulator.Write(available, start, available.Length - start);
                }
            }
            else if (mode == "fixed")
            {
                while (accumulator.Length >= fixedWidth && frames.Count < maximumFrames)
                {
                    byte[] snapshot = accumulator.ToArray();
                    frames.Add(Encoding.UTF8.GetString(snapshot, 0, fixedWidth));
                    accumulator.SetLength(0);
                    accumulator.Write(snapshot, fixedWidth, snapshot.Length - fixedWidth);
                }
            }
            else
            {
                while (accumulator.Length >= 2 && frames.Count < maximumFrames)
                {
                    byte[] snapshot = accumulator.ToArray();
                    int length = (snapshot[0] << 8) | snapshot[1];
                    if (length is < 1 or > 65535 || length + 2 > snapshot.Length) break;
                    frames.Add(Encoding.UTF8.GetString(snapshot, 2, length));
                    accumulator.SetLength(0);
                    accumulator.Write(snapshot, length + 2, snapshot.Length - length - 2);
                }
            }
        }

        return (frames, (int)accumulator.Length, totalBytes);
    }
}

internal sealed class LocalRestServerComponent : IDisposable
{
    private const int MaximumRequestBytes = 1024 * 1024;
    private readonly object _sync = new();
    private readonly int _port;
    private HttpListener? _listener;
    private Task<HttpListenerContext>? _pendingContext;
    private bool _handlingRequest;
    private bool _disposed;
    private string _faultMode = "none";
    private int _faultDelayMs;

    public LocalRestServerComponent(int port)
    {
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "教学 REST 服务端口必须在 1024 到 65535 之间。");
        _port = port;
    }

    public void Start()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_listener is not null) return;

            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
            if (OperatingSystem.IsWindows())
                listener.TimeoutManager.EntityBody = TimeSpan.FromSeconds(5);
            listener.Start();
            _listener = listener;
        }
    }

    public string HandleOneRequest(int timeoutMs)
    {
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "等待请求超时必须在 100 到 120000 毫秒之间。");

        Task<HttpListenerContext> pending;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            HttpListener listener = _listener ?? throw new InvalidOperationException("本机 REST 服务尚未启动。");
            if (_handlingRequest)
                throw new InvalidOperationException("本机 REST 服务已有请求正在处理。");
            _handlingRequest = true;
            pending = _pendingContext ??= listener.GetContextAsync();
            _ = pending.ContinueWith(
                completed => _ = completed.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        try
        {
            if (Task.WhenAny(pending, Task.Delay(timeoutMs)).GetAwaiter().GetResult() != pending)
                throw new TimeoutException($"等待本机 REST 请求超过 {timeoutMs} 毫秒。");

            HttpListenerContext context = pending.GetAwaiter().GetResult();
            lock (_sync)
            {
                if (ReferenceEquals(_pendingContext, pending)) _pendingContext = null;
            }
            try
            {
                string requestBody = ReadBoundedBody(context.Request);
                string method = context.Request.HttpMethod;
                string path = context.Request.Url?.AbsolutePath ?? "/";
                string faultMode;
                int faultDelayMs;
                lock (_sync)
                {
                    faultMode = _faultMode;
                    faultDelayMs = _faultDelayMs;
                }
                if (faultMode == "delay" && faultDelayMs > 0)
                    Thread.Sleep(faultDelayMs);
                if (faultMode == "disconnect")
                {
                    context.Response.Abort();
                    return $"{method} {path} → 模拟断开（无响应）";
                }
                if (faultMode == "failure")
                {
                    (int Status, string Body) fault = (500, "{\"error\":\"simulated_server_failure\"}");
                    WriteResponse(context.Response, fault.Status, fault.Body);
                    return $"{method} {path} → 500 · 模拟服务失败";
                }
                (int status, string body) = Route(method, path, requestBody);
                byte[] response = Encoding.UTF8.GetBytes(body);
                context.Response.StatusCode = status;
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentLength64 = response.Length;
                context.Response.Headers[HttpResponseHeader.CacheControl] = "no-store";
                context.Response.OutputStream.Write(response, 0, response.Length);
                return $"{method} {path} → {status} · 请求 {Encoding.UTF8.GetByteCount(requestBody)} 字节";
            }
            catch (InvalidDataException exception)
            {
                bool tooLarge = exception.Message.Contains("超过", StringComparison.Ordinal);
                int status = tooLarge ? 413 : 400;
                WriteResponse(context.Response, status, JsonSerializer.Serialize(new { error = exception.Message }));
                return $"{context.Request.HttpMethod} {context.Request.Url?.AbsolutePath} → {status}";
            }
            finally
            {
                context.Response.Close();
            }
        }
        finally
        {
            lock (_sync) _handlingRequest = false;
        }
    }

    public void ConfigureFault(string mode, int delayMs)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            string normalized = mode.Trim().ToLowerInvariant();
            if (normalized is not ("none" or "delay" or "failure" or "disconnect"))
                throw new ArgumentException("故障模式仅允许 none、delay、failure 或 disconnect。");
            if (delayMs is < 0 or > 5000)
                throw new ArgumentOutOfRangeException(nameof(delayMs), "故障延迟必须在 0 到 5000 毫秒之间。");
            _faultMode = normalized;
            _faultDelayMs = normalized == "delay" ? delayMs : 0;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _listener?.Close();
            _listener = null;
        }
    }

    private static (int Status, string Body) Route(string method, string path, string requestBody)
    {
        if (path.Equals("/api/status", StringComparison.OrdinalIgnoreCase))
            return method == "GET"
                ? (200, "{\"status\":\"ready\",\"source\":\"local-demo\"}")
                : (405, "{\"error\":\"method_not_allowed\"}");

        if (path.Equals("/api/echo", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/validate", StringComparison.OrdinalIgnoreCase))
        {
            if (method != "POST") return (405, "{\"error\":\"method_not_allowed\"}");
            if (string.IsNullOrWhiteSpace(requestBody)) return (400, "{\"error\":\"request_body_required\"}");
            try
            {
                using JsonDocument document = JsonDocument.Parse(requestBody);
                string type = document.RootElement.ValueKind switch
                {
                    JsonValueKind.Object => "object",
                    JsonValueKind.Array => "array",
                    JsonValueKind.String => "string",
                    JsonValueKind.Number => "number",
                    JsonValueKind.True or JsonValueKind.False => "boolean",
                    JsonValueKind.Null => "null",
                    _ => "unknown"
                };
                return path.EndsWith("/validate", StringComparison.OrdinalIgnoreCase)
                    ? (200, JsonSerializer.Serialize(new { valid = true, type }))
                    : (200, JsonSerializer.Serialize(new { echo = requestBody }));
            }
            catch (JsonException)
            {
                return (400, "{\"error\":\"invalid_json\"}");
            }
        }

        return (404, "{\"error\":\"not_found\"}");
    }

    private static string ReadBoundedBody(HttpListenerRequest request)
    {
        if (request.ContentLength64 > MaximumRequestBytes)
            throw new InvalidDataException("请求正文超过 1 MiB 限制。");

        using var buffer = new MemoryStream();
        byte[] chunk = new byte[8192];
        int read;
        while ((read = request.InputStream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > MaximumRequestBytes)
                throw new InvalidDataException("请求正文超过 1 MiB 限制。");
            buffer.Write(chunk, 0, read);
        }
        try
        {
            return new UTF8Encoding(false, true).GetString(buffer.ToArray());
        }
        catch (DecoderFallbackException)
        {
            throw new InvalidDataException("请求正文不是有效 UTF-8。");
        }
    }

    private static void WriteResponse(HttpListenerResponse response, int statusCode, string body)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body);
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = bytes.Length;
        response.OutputStream.Write(bytes, 0, bytes.Length);
    }
}

internal sealed class LocalTlsTestServerComponent : IDisposable
{
    private const int MaximumRequestBytes = 64 * 1024;
    private readonly object _sync = new();
    private readonly TcpListener _listener;
    private readonly X509Certificate2 _certificate;
    private readonly CancellationTokenSource _stop = new();
    private Task? _acceptLoop;

    public LocalTlsTestServerComponent(int port)
    {
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "教学 TLS 服务端口必须在 1024 到 65535 之间。");
        _listener = new TcpListener(IPAddress.Loopback, port);

        using RSA rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=NetworkReliabilityLab loopback test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        var san = new SubjectAlternativeNameBuilder();
        san.AddIpAddress(IPAddress.Loopback);
        san.AddDnsName("localhost");
        request.CertificateExtensions.Add(san.Build());
        using X509Certificate2 generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        _certificate = new X509Certificate2(generated.Export(X509ContentType.Pfx));
    }

    public void Start()
    {
        lock (_sync)
        {
            _listener.Start();
            _acceptLoop = AcceptLoopAsync(_stop.Token);
        }
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient? client = null;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                using (client)
                {
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;
                    using var stream = new SslStream(client.GetStream(), false);
                    await stream.AuthenticateAsServerAsync(
                        new SslServerAuthenticationOptions
                        {
                            ServerCertificate = _certificate,
                            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                            ClientCertificateRequired = false
                        }, cancellationToken).ConfigureAwait(false);
                    await ReadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
                    const string body = "{\"status\":\"tls-loopback-ready\",\"source\":\"generated-self-signed-test-certificate\"}";
                    byte[] responseBody = Encoding.UTF8.GetBytes(body);
                    string response = "HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + responseBody.Length + "\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(response), cancellationToken).ConfigureAwait(false);
                    await stream.WriteAsync(responseBody, cancellationToken).ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (AuthenticationException)
            {
                client?.Dispose();
            }
            catch (IOException)
            {
                client?.Dispose();
            }
        }
    }

    private static async Task ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[4096];
        using var request = new MemoryStream();
        while (request.Length < MaximumRequestBytes)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0) throw new IOException("TLS 客户端提前断开。");
            request.Write(buffer, 0, read);
            if (request.Length >= 4)
            {
                byte[] bytes = request.ToArray();
                for (int i = 3; i < bytes.Length; i++)
                    if (bytes[i - 3] == '\r' && bytes[i - 2] == '\n' && bytes[i - 1] == '\r' && bytes[i] == '\n')
                        return;
            }
        }
        throw new InvalidDataException("TLS 请求超过 64 KiB 限制。");
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _stop.Cancel();
            _listener.Stop();
        }
        try { _acceptLoop?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _stop.Dispose();
        _certificate.Dispose();
    }
}
