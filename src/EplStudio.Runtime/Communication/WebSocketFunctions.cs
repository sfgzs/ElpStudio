using System.Net.WebSockets;
using System.Text;

namespace EplStudio.Runtime.Communication;

public static class WebSocketFunctions
{
    private const int MaximumMessageBytes = 1024 * 1024;
    private const int ReceiveBufferBytes = 8192;

    public static string RequestText(string url, string message, int timeoutMs = 10000) =>
        RequestTextAsync(url, message, timeoutMs).GetAwaiter().GetResult();

    private static async Task<string> RequestTextAsync(string url, string message, int timeoutMs)
    {
        Uri endpoint = ValidateUrl(url);
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "WebSocket 超时必须在 100 到 120000 毫秒之间。");

        byte[] payload = Encoding.UTF8.GetBytes(message ?? string.Empty);
        if (payload.Length > MaximumMessageBytes)
            throw new ArgumentOutOfRangeException(nameof(message), "WebSocket 文本消息不能超过 1 MiB。");

        using var client = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(timeoutMs);
        try
        {
            await client.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
            await client.SendAsync(payload.AsMemory(), WebSocketMessageType.Text, endOfMessage: true, timeout.Token).ConfigureAwait(false);

            using var response = new MemoryStream();
            byte[] buffer = new byte[ReceiveBufferBytes];
            WebSocketMessageType? responseType = null;
            while (true)
            {
                ValueWebSocketReceiveResult result = await client.ReceiveAsync(buffer.AsMemory(), timeout.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new WebSocketException("WebSocket 服务端在返回文本响应前关闭了连接。");
                if (responseType is not null && responseType != result.MessageType)
                    throw new WebSocketException("WebSocket 响应消息类型不一致。");
                responseType = result.MessageType;
                if (responseType != WebSocketMessageType.Text)
                    throw new InvalidDataException("WebSocket 服务端返回了二进制消息；当前命令只支持文本响应。");
                if (response.Length + result.Count > MaximumMessageBytes)
                    throw new InvalidDataException("WebSocket 文本响应超过 1 MiB 安全限制。");

                response.Write(buffer, 0, result.Count);
                if (result.EndOfMessage) break;
            }

            if (client.State == WebSocketState.Open)
                await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "request completed", timeout.Token).ConfigureAwait(false);
            return Encoding.UTF8.GetString(response.GetBuffer(), 0, checked((int)response.Length));
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"WebSocket 请求超过 {timeoutMs} 毫秒超时限制。", exception);
        }
    }

    private static Uri ValidateUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme is not ("ws" or "wss"))
            throw new ArgumentException("WebSocket 地址必须是有效的 ws:// 或 wss:// URL。", nameof(url));
        return endpoint;
    }
}
