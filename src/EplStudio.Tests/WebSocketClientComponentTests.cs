using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口；同一 collection 串行执行，消除并行偶发超时。
[Collection("network-loopback")]
public sealed class WebSocketClientComponentTests
{
    [Fact]
    public async Task ClientComponent_ReusesConnectionForUtf8TextExchangeAndDisconnectsCleanly()
    {
        using HttpListener listener = StartListener(out string url);
        Task server = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(5));
            using WebSocket socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            Assert.Equal("第一条", await ReceiveTextAsync(socket));
            await socket.SendAsync(Encoding.UTF8.GetBytes("响应一"), WebSocketMessageType.Text, true, CancellationToken.None);
            Assert.Equal("第二条", await ReceiveTextAsync(socket));
            await socket.SendAsync(Encoding.UTF8.GetBytes("响应二"), WebSocketMessageType.Text, true, CancellationToken.None);
            WebSocketReceiveResult close = await socket.ReceiveAsync(new byte[64], CancellationToken.None);
            Assert.Equal(WebSocketMessageType.Close, close.MessageType);
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None);
        });

        using var client = new WebSocketClientComponent { Url = url, TimeoutMs = 3000 };
        client.Connect();
        Assert.True(client.IsConnected);
        client.SendText("第一条");
        Assert.Equal("响应一", client.ReceiveText());
        client.SendText("第二条");
        Assert.Equal("响应二", client.ReceiveText());
        client.Disconnect();
        Assert.False(client.IsConnected);
        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ClientComponent_ReceiveTextHonorsConfiguredTimeout()
    {
        using HttpListener listener = StartListener(out string url);
        Task server = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            using WebSocket socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await Task.Delay(1500);
        });

        using var client = new WebSocketClientComponent { Url = url, TimeoutMs = 5000 };
        client.Connect();
        client.TimeoutMs = 600;
        Assert.Throws<TimeoutException>(() => client.ReceiveText());
        client.Disconnect();
        await server.WaitAsync(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public void ClientComponent_RejectsBadUrlTimeoutAndOversizedMessages()
    {
        using var client = new WebSocketClientComponent { Url = "https://localhost/", TimeoutMs = 99 };
        Assert.Throws<ArgumentException>(() => client.Connect());
        client.Url = "ws://localhost/";
        Assert.Throws<ArgumentOutOfRangeException>(() => client.Connect());
        client.TimeoutMs = 1000;
        Assert.Throws<ArgumentOutOfRangeException>(() => client.SendText(new string('x', WebSocketClientComponent.MaximumMessageBytes + 1)));
        Assert.Throws<InvalidOperationException>(() => client.ReceiveText());
    }

    private static HttpListener StartListener(out string url)
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        url = $"ws://127.0.0.1:{port}/client/";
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
            if (result.MessageType == WebSocketMessageType.Close) return string.Empty;
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.ToArray());
        }
    }
}
