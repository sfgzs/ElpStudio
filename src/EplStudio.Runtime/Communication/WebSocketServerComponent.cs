using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;

namespace EplStudio.Runtime.Communication;

public sealed class WebSocketServerComponent : IDisposable
{
    public const int MaximumMessageBytes = 1024 * 1024;
    private const int ReceiveBufferBytes = 8192;

    private readonly object _sync = new();
    private readonly ConcurrentQueue<WebSocket> _pendingClients = new();
    private readonly SemaphoreSlim _clientAvailable = new(0);
    private HttpListener? _listener;
    private CancellationTokenSource? _acceptCancellation;
    private WebSocket? _activeClient;
    private bool _everStarted;
    private bool _disposed;

    public string BindAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 19094;
    public int TimeoutMs { get; set; } = 5000;
    public bool IsRunning
    {
        get { lock (_sync) return _listener?.IsListening == true; }
    }
    public bool IsClientConnected
    {
        get { lock (_sync) return _activeClient?.State == WebSocketState.Open; }
    }
    public string LocalEndpoint
    {
        get { lock (_sync) return _listener is null ? string.Empty : $"{BindAddress}:{Port}"; }
    }

    public void Start()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_listener is not null) throw new InvalidOperationException("WebSocket 服务端已经启动。");
            ValidateConfiguration();

            var listener = new HttpListener();
            listener.Prefixes.Add($"http://{BindAddress.Trim()}:{Port}/");
            listener.Start();
            _listener = listener;
            _everStarted = true;
            _acceptCancellation?.Dispose();
            _acceptCancellation = new CancellationTokenSource();
            _ = AcceptClientsAsync(listener, _acceptCancellation.Token);
        }
    }

    public bool WaitForClient()
    {
        CancellationToken cancellationToken;
        int timeoutMs;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (!_everStarted)
                throw new InvalidOperationException("WebSocket 服务端尚未启动，请先调用 Start()。");
            if (_listener is null || _acceptCancellation is null)
                return false;
            cancellationToken = _acceptCancellation.Token;
            timeoutMs = TimeoutMs;
        }

        bool available;
        try
        {
            available = _clientAvailable.WaitAsync(timeoutMs, cancellationToken).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        if (!available) return false;

        lock (_sync)
        {
            if (_disposed || _listener is null || !_pendingClients.TryDequeue(out WebSocket? client)) return false;
            DisconnectActiveClient();
            _activeClient = client;
            return true;
        }
    }

    public void SendText(string message)
    {
        byte[] payload = Encoding.UTF8.GetBytes(message ?? string.Empty);
        if (payload.Length > MaximumMessageBytes)
            throw new ArgumentOutOfRangeException(nameof(message), "WebSocket 文本消息不能超过 1 MiB。");

        WebSocket client;
        lock (_sync)
        {
            ThrowIfDisposed();
            client = GetConnectedClient();
        }
        using var timeout = new CancellationTokenSource(TimeoutMs);
        try
        {
            client.SendAsync(payload.AsMemory(), WebSocketMessageType.Text, endOfMessage: true, timeout.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"WebSocket 服务端发送超过 {TimeoutMs} 毫秒超时限制。", exception);
        }
    }

    public string ReceiveText()
    {
        WebSocket client;
        lock (_sync)
        {
            ThrowIfDisposed();
            client = GetConnectedClient();
        }
        using var timeout = new CancellationTokenSource(TimeoutMs);
        using var message = new MemoryStream();
        byte[] buffer = new byte[ReceiveBufferBytes];
        try
        {
            WebSocketMessageType? messageType = null;
            while (true)
            {
                ValueWebSocketReceiveResult result = client.ReceiveAsync(buffer.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult();
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new WebSocketException("WebSocket 客户端已关闭连接。");
                if (messageType is not null && messageType != result.MessageType)
                    throw new WebSocketException("WebSocket 消息类型不一致。");
                messageType = result.MessageType;
                if (messageType != WebSocketMessageType.Text)
                    throw new InvalidDataException("WebSocket 收到了二进制帧；当前组件只支持文本消息。");
                if (message.Length + result.Count > MaximumMessageBytes)
                    throw new InvalidDataException("WebSocket 文本消息超过 1 MiB 安全限制。");
                message.Write(buffer, 0, result.Count);
                if (result.EndOfMessage) break;
            }
            return Encoding.UTF8.GetString(message.GetBuffer(), 0, checked((int)message.Length));
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"WebSocket 服务端接收超过 {TimeoutMs} 毫秒超时限制。", exception);
        }
    }

    public void DisconnectClient()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectActiveClient();
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
            _acceptCancellation?.Dispose();
            _acceptCancellation = null;
            _disposed = true;
            _clientAvailable.Dispose();
        }
    }

    private async Task AcceptClientsAsync(HttpListener listener, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                HttpListenerContext context = await listener.GetContextAsync().ConfigureAwait(false);
                if (!context.Request.IsWebSocketRequest)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                    context.Response.Close();
                    continue;
                }

                HttpListenerWebSocketContext accepted = await context.AcceptWebSocketAsync(null).ConfigureAwait(false);
                WebSocket client = accepted.WebSocket;
                lock (_sync)
                {
                    if (cancellationToken.IsCancellationRequested || !ReferenceEquals(_listener, listener))
                    {
                        client.Abort();
                        client.Dispose();
                        return;
                    }
                    _pendingClients.Enqueue(client);
                    _clientAvailable.Release();
                }
            }
        }
        catch (HttpListenerException) when (cancellationToken.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { }
        catch (InvalidOperationException) when (cancellationToken.IsCancellationRequested) { }
    }

    private void ValidateConfiguration()
    {
        if (string.IsNullOrWhiteSpace(BindAddress) || !IPAddress.TryParse(BindAddress.Trim(), out IPAddress? address) || address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("WebSocket 服务端绑定地址必须是有效的 IPv4 地址；默认仅绑定 127.0.0.1。", nameof(BindAddress));
        if (Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port), "WebSocket 服务端端口必须在 1 到 65535 之间。");
        if (TimeoutMs is < 100 or > 120000) throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "WebSocket 超时必须在 100 到 120000 毫秒之间。");
    }

    private WebSocket GetConnectedClient() => _activeClient?.State == WebSocketState.Open
        ? _activeClient
        : throw new InvalidOperationException("尚无已接受的 WebSocket 客户端，请先调用 WaitForClient()。");

    private void DisconnectActiveClient()
    {
        WebSocket? client = _activeClient;
        _activeClient = null;
        if (client is null) return;
        try
        {
            if (client.State == WebSocketState.Open)
            {
                using var timeout = new CancellationTokenSource(Math.Clamp(TimeoutMs, 100, 120000));
                client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "server disconnect", timeout.Token).GetAwaiter().GetResult();
            }
        }
        catch (OperationCanceledException)
        {
            client.Abort();
        }
        catch (WebSocketException)
        {
            client.Abort();
        }
        catch (ObjectDisposedException)
        {
            client.Abort();
        }
        finally
        {
            client.Dispose();
        }
    }

    private void StopCore()
    {
        _acceptCancellation?.Cancel();
        DisconnectActiveClient();
        _listener?.Stop();
        _listener?.Close();
        _listener = null;
        while (_pendingClients.TryDequeue(out WebSocket? pending))
        {
            pending.Abort();
            pending.Dispose();
        }
        while (_clientAvailable.Wait(0)) { }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
