using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public class TcpCommunicationTests
{
    [Fact]
    public async Task TcpClientAndServer_ExchangeUtf8LinesAndCanStop()
    {
        int port = GetAvailablePort();
        using var server = new TcpServerComponent { BindAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        using var client = new TcpClientComponent { RemoteAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        server.Start();
        Task<bool> waitingForClient = Task.Run(server.WaitForClient);

        client.Connect();

        Assert.True(await waitingForClient.WaitAsync(TimeSpan.FromSeconds(4)), "服务器应在超时前接受客户端。");
        client.SendLine("你好，服务器");
        Assert.Equal("你好，服务器", server.ReceiveLine());
        server.SendLine("你好，客户端");
        Assert.Equal("你好，客户端", client.ReceiveLine());

        client.Disconnect();
        server.Stop();
        Assert.False(server.IsRunning);
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public async Task TcpClientAndServer_ExchangeExactRawFramesAndCanSwitchToLines()
    {
        int port = GetAvailablePort();
        using var server = new TcpServerComponent { BindAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        using var client = new TcpClientComponent { RemoteAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        server.Start();
        Task<bool> waitingForClient = Task.Run(server.WaitForClient);
        client.Connect();
        Assert.True(await waitingForClient.WaitAsync(TimeSpan.FromSeconds(4)));

        client.SendHex("00:FF-41 7e");
        Assert.Equal("00 FF 41 7E", server.ReceiveHex(4));
        server.SendBytes([0x80, 0x00, 0xFE]);
        Assert.Equal("80 00 FE", client.ReceiveHex(3));
        client.SendLine("切换回文本行");
        Assert.Equal("切换回文本行", server.ReceiveLine());

        client.Disconnect();
        server.Stop();
    }

    [Fact]
    public async Task TcpReceiveBytes_ReportsIncompleteFrameWhenPeerCloses()
    {
        int port = GetAvailablePort();
        using var server = new TcpServerComponent { BindAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        using var client = new TcpClientComponent { RemoteAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        server.Start();
        Task<bool> waitingForClient = Task.Run(server.WaitForClient);
        client.Connect();
        Assert.True(await waitingForClient.WaitAsync(TimeSpan.FromSeconds(4)));
        client.SendBytes([0x01, 0x02]);
        client.Disconnect();

        Assert.Throws<EndOfStreamException>(() => server.ReceiveBytes(3));
        server.Stop();
    }

    [Fact]
    public async Task TcpServer_CanDisconnectOneClientAndAcceptAnother()
    {
        int port = GetAvailablePort();
        using var server = new TcpServerComponent { BindAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        using var client = new TcpClientComponent { RemoteAddress = "127.0.0.1", Port = port, TimeoutMs = 3000 };
        server.Start();
        Assert.Contains(port.ToString(), server.LocalEndpoint, StringComparison.Ordinal);

        Task<bool> firstWait = Task.Run(server.WaitForClient);
        client.Connect();
        Assert.True(await firstWait.WaitAsync(TimeSpan.FromSeconds(4)));
        Assert.True(server.IsClientConnected);
        Assert.True(client.IsConnected);
        Assert.Contains(port.ToString(), client.RemoteEndpoint, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(client.LocalEndpoint));
        Assert.False(string.IsNullOrWhiteSpace(server.ClientRemoteEndpoint));

        server.DisconnectClient();
        Assert.False(server.IsClientConnected);
        await AssertEventuallyAsync(() => !client.IsConnected);
        Assert.True(server.IsRunning, "断开单个客户端后服务器仍应继续监听。");

        Task<bool> secondWait = Task.Run(server.WaitForClient);
        client.Connect();
        Assert.True(await secondWait.WaitAsync(TimeSpan.FromSeconds(4)), "服务器应能接受断开后的新客户端连接。");
        client.SendLine("重连成功");
        Assert.Equal("重连成功", server.ReceiveLine());

        client.Disconnect();
        server.Stop();
    }

    [Fact]
    public async Task TcpServer_StopCancelsWaitForClient()
    {
        int port = GetAvailablePort();
        using var server = new TcpServerComponent { BindAddress = "127.0.0.1", Port = port, TimeoutMs = 10000 };
        server.Start();
        Task<bool> waitingForClient = Task.Run(server.WaitForClient);
        await Task.Delay(50);

        server.Stop();

        Assert.False(await waitingForClient.WaitAsync(TimeSpan.FromSeconds(2)), "停止服务器应结束等待中的接受操作。");
    }

    private static async Task AssertEventuallyAsync(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        Assert.True(condition(), "TCP peer should observe the remote disconnect promptly.");
    }

    private static int GetAvailablePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
