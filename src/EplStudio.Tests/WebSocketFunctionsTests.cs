using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口；同一 collection 串行执行，消除并行偶发超时。
[Collection("network-loopback")]
public sealed class WebSocketFunctionsTests
{
    [Fact]
    public async Task RequestText_RoundTripsUtf8AndFragmentedResponseOnLoopback()
    {
        using HttpListener listener = StartListener(out string url);
        Task server = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            using WebSocket socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            string request = await ReceiveTextAsync(socket);
            Assert.Equal("你好，WebSocket", request);
            byte[] response = Encoding.UTF8.GetBytes("收到：你好，WebSocket");
            await socket.SendAsync(response.AsMemory(0, 5), WebSocketMessageType.Text, endOfMessage: false, CancellationToken.None);
            await socket.SendAsync(response.AsMemory(5), WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
            WebSocketReceiveResult close = await socket.ReceiveAsync(new byte[64], CancellationToken.None);
            Assert.Equal(WebSocketMessageType.Close, close.MessageType);
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        });

        Assert.Equal("收到：你好，WebSocket", WebSocketFunctions.RequestText(url, "你好，WebSocket", 3000));
        await server.WaitAsync(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task RequestText_ThrowsTimeoutWhenServerDoesNotRespond()
    {
        using HttpListener listener = StartListener(out string url);
        Task server = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(3));
            using WebSocket socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await Task.Delay(1000);
        });

        Assert.Throws<TimeoutException>(() => WebSocketFunctions.RequestText(url, "request", 600));
        await server.WaitAsync(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void RequestText_RejectsInvalidUrlTimeoutAndOversizedMessagesBeforeConnecting()
    {
        Assert.Throws<ArgumentException>(() => WebSocketFunctions.RequestText("https://localhost/", "message"));
        Assert.Throws<ArgumentOutOfRangeException>(() => WebSocketFunctions.RequestText("ws://localhost/", "message", 99));
        Assert.Throws<ArgumentOutOfRangeException>(() => WebSocketFunctions.RequestText("ws://localhost/", new string('a', 1024 * 1024 + 1)));
    }

    private static HttpListener StartListener(out string url)
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        url = $"ws://127.0.0.1:{port}/echo/";
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        return listener;
    }

    private static async Task<string> ReceiveTextAsync(WebSocket socket)
    {
        using var message = new MemoryStream();
        byte[] buffer = new byte[1024];
        while (true)
        {
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, CancellationToken.None);
            if (result.MessageType != WebSocketMessageType.Text)
                throw new InvalidDataException("Expected a text WebSocket frame.");
            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.ToArray());
        }
    }
}
