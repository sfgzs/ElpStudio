using System.Net.Sockets;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口；同一 collection 串行执行，消除并行偶发超时。
[Collection("network-loopback")]
public sealed class WebSocketServerComponentTests
{
    [Fact]
    public async Task ServerComponent_AcceptsClientAndExchangesUtf8Text()
    {
        using var server = new WebSocketServerComponent { BindAddress = "127.0.0.1", Port = GetFreePort(), TimeoutMs = 3000 };
        server.Start();
        using var client = new WebSocketClientComponent
        {
            Url = $"ws://127.0.0.1:{server.Port}/",
            TimeoutMs = 3000,
        };

        Task clientExchange = Task.Run(() =>
        {
            client.Connect();
            client.SendText("你好，服务端");
            Assert.Equal("服务端回复", client.ReceiveText());
            client.Disconnect();
        });

        Assert.True(server.WaitForClient());
        Assert.True(server.IsRunning);
        Assert.True(server.IsClientConnected);
        Assert.Equal("你好，服务端", server.ReceiveText());
        server.SendText("服务端回复");
        await clientExchange.WaitAsync(TimeSpan.FromSeconds(5));

        server.Stop();
        Assert.False(server.IsRunning);
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public void ServerComponent_WaitForClientHonorsTimeoutAndStopUnblocksWait()
    {
        using var server = new WebSocketServerComponent { BindAddress = "127.0.0.1", Port = GetFreePort(), TimeoutMs = 200 };
        server.Start();
        Assert.False(server.WaitForClient());

        Task<bool> waiting = Task.Run(server.WaitForClient);
        Thread.Sleep(50);
        server.Stop();
        Assert.False(waiting.WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult());
    }

    [Fact]
    public void ServerComponent_RejectsInvalidConfigurationAndOversizedMessages()
    {
        using var invalidAddress = new WebSocketServerComponent { BindAddress = "localhost", Port = GetFreePort() };
        Assert.Throws<ArgumentException>(() => invalidAddress.Start());

        using var invalidPort = new WebSocketServerComponent { Port = 0 };
        Assert.Throws<ArgumentOutOfRangeException>(() => invalidPort.Start());

        using var server = new WebSocketServerComponent();
        Assert.Throws<ArgumentOutOfRangeException>(() => server.SendText(new string('x', WebSocketServerComponent.MaximumMessageBytes + 1)));
        Assert.Throws<InvalidOperationException>(() => server.ReceiveText());
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
