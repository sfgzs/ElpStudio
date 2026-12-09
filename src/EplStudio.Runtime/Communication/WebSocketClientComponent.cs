using System.Net.WebSockets;
using System.Text;

namespace EplStudio.Runtime.Communication;

public sealed class WebSocketClientComponent : IDisposable
{
    public const int MaximumMessageBytes = 1024 * 1024;
    private const int ReceiveBufferBytes = 8192;

    private readonly object _sync = new();
    private ClientWebSocket? _client;
    private bool _disposed;

    public string Url { get; set; } = "ws://127.0.0.1:19093/";
    public int TimeoutMs { get; set; } = 5000;
    public bool IsConnected
    {
        get
        {
            lock (_sync) return _client?.State == WebSocketState.Open;
        }
    }

    public void Connect()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            ValidateConfiguration();
            if (_client?.State == WebSocketState.Open)
                throw new InvalidOperationException("WebSocket 客户端已经连接。");
            DisconnectCore();

            var client = new ClientWebSocket();
            using var timeout = new CancellationTokenSource(TimeoutMs);
            try
            {
                client.ConnectAsync(new Uri(Url.Trim()), timeout.Token).GetAwaiter().GetResult();
                _client = client;
            }
            catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
            {
                client.Dispose();
                throw new TimeoutException($"WebSocket 连接超过 {TimeoutMs} 毫秒超时限制。", exception);
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }
    }

    public void SendText(string message)
    {
        byte[] payload = Encoding.UTF8.GetBytes(message ?? string.Empty);
        if (payload.Length > MaximumMessageBytes)
            throw new ArgumentOutOfRangeException(nameof(message), "WebSocket 文本消息不能超过 1 MiB。");

        lock (_sync)
        {
            ThrowIfDisposed();
            ClientWebSocket client = GetConnectedClient();
            using var timeout = new CancellationTokenSource(TimeoutMs);
            try
            {
                client.SendAsync(payload.AsMemory(), WebSocketMessageType.Text, endOfMessage: true, timeout.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"WebSocket 发送超过 {TimeoutMs} 毫秒超时限制。", exception);
            }
        }
    }

    public string ReceiveText()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            ClientWebSocket client = GetConnectedClient();
            using var timeout = new CancellationTokenSource(TimeoutMs);
            using var response = new MemoryStream();
            byte[] buffer = new byte[ReceiveBufferBytes];
            try
            {
                WebSocketMessageType? messageType = null;
                while (true)
                {
                    ValueWebSocketReceiveResult result = client.ReceiveAsync(buffer.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult();
                    if (result.MessageType == WebSocketMessageType.Close)
                        throw new WebSocketException("WebSocket 服务端已关闭连接。");
                    if (messageType is not null && messageType != result.MessageType)
                        throw new WebSocketException("WebSocket 消息类型不一致。");
                    messageType = result.MessageType;
                    if (messageType != WebSocketMessageType.Text)
                        throw new InvalidDataException("WebSocket 收到了二进制帧；当前组件只支持文本消息。");
                    if (response.Length + result.Count > MaximumMessageBytes)
                        throw new InvalidDataException("WebSocket 文本消息超过 1 MiB 安全限制。");
                    response.Write(buffer, 0, result.Count);
                    if (result.EndOfMessage) break;
                }
                return Encoding.UTF8.GetString(response.GetBuffer(), 0, checked((int)response.Length));
            }
            catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"WebSocket 接收超过 {TimeoutMs} 毫秒超时限制。", exception);
            }
        }
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
            _disposed = true;
        }
    }

    private void ValidateConfiguration()
    {
        if (!Uri.TryCreate(Url?.Trim(), UriKind.Absolute, out Uri? endpoint) || endpoint.Scheme is not ("ws" or "wss"))
            throw new ArgumentException("WebSocket 地址必须是有效的 ws:// 或 wss:// URL。", nameof(Url));
        if (TimeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "WebSocket 超时必须在 100 到 120000 毫秒之间。");
    }

    private ClientWebSocket GetConnectedClient() => _client?.State == WebSocketState.Open
        ? _client
        : throw new InvalidOperationException("WebSocket 客户端尚未连接，请先调用 Connect()。");

    private void DisconnectCore()
    {
        ClientWebSocket? client = _client;
        _client = null;
        if (client is null) return;
        try
        {
            if (client.State == WebSocketState.Open)
            {
                using var timeout = new CancellationTokenSource(Math.Clamp(TimeoutMs, 100, 120000));
                client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client disconnect", timeout.Token).GetAwaiter().GetResult();
            }
        }
        catch (OperationCanceledException exception)
        {
            client.Abort();
            if (!_disposed) throw new TimeoutException("发送 WebSocket 关闭帧超时。", exception);
        }
        finally
        {
            client.Dispose();
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
