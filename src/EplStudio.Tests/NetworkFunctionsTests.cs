using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口（TcpListener 端口 0）；
// 同一 collection 使并行模式下这些回环用例串行执行，消除历史偶发超时。
[Collection("network-loopback")]
public sealed class NetworkFunctionsTests
{
    [Fact]
    public async Task UdpText_RoundTripsUtf8PayloadOnLoopback()
    {
        int port = GetAvailablePort();
        Task<string> receive = Task.Run(() => NetworkFunctions.UdpReceiveText(port, 3000));
        await Task.Delay(100);

        NetworkFunctions.UdpSendText("127.0.0.1", port, "你好，UDP");

        Assert.Equal("你好，UDP", await receive.WaitAsync(TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public async Task UdpHex_RoundTripsOpaqueDatagramOnLoopback()
    {
        int port = GetAvailablePort();
        Task<string> receive = Task.Run(() => NetworkFunctions.UdpReceiveHex("127.0.0.1", port, 3000));
        await Task.Delay(100);

        NetworkFunctions.UdpSendHex("127.0.0.1", port, "00 ff:41-7e");

        Assert.Equal("00 FF 41 7E", await receive.WaitAsync(TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public async Task UdpRawBytes_RoundTripsOpaqueDatagramOnLoopback()
    {
        int port = GetAvailablePort();
        Task<byte[]> receive = Task.Run(() => NetworkFunctions.UdpReceiveBytes("127.0.0.1", port, 3000));
        await Task.Delay(100);
        byte[] expected = [0x00, 0xFF, 0x41, 0x7E];

        NetworkFunctions.UdpSendBytes("127.0.0.1", port, expected);

        Assert.Equal(expected, await receive.WaitAsync(TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public void UdpLoopbackText_ReturnsSentUtf8Datagram()
    {
        int port = GetAvailablePort();

        Assert.Equal("本机 UDP 回环", NetworkFunctions.UdpLoopbackText(port, "本机 UDP 回环", 1000));
    }

    [Fact]
    public void UdpLoopbackHex_ReturnsSentOpaqueDatagram()
    {
        int port = GetAvailablePort();

        Assert.Equal("00 FF 41 7E", NetworkFunctions.UdpLoopbackHex(port, "00 ff:41-7e", 1000));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("GG")]
    [InlineData("0xAA")]
    public void ParseHexBytes_RejectsMalformedInput(string hex)
    {
        Assert.Throws<FormatException>(() => NetworkFunctions.ParseHexBytes(hex));
    }

    [Fact]
    public void UdpHexReceive_RejectsWildcardAndRemoteBindAddresses()
    {
        int port = GetAvailablePort();

        Assert.Throws<ArgumentException>(() => NetworkFunctions.UdpReceiveHex("0.0.0.0", port, 100));
        Assert.Throws<ArgumentException>(() => NetworkFunctions.UdpReceiveHex("192.0.2.1", port, 100));
    }

    [Fact]
    public void UdpReceiveText_ThrowsTimeoutExceptionWhenNoDatagramArrives()
    {
        int port = GetAvailablePort();

        Assert.Throws<TimeoutException>(() => NetworkFunctions.UdpReceiveText(port, 100));
    }

    [Fact]
    public async Task HttpGetText_ReturnsResponseBody()
    {
        using var listener = StartHttpListener(out string url);
        Task responder = RespondOnceAsync(listener, "GET", "", "收到 GET");

        Assert.Equal("收到 GET", NetworkFunctions.HttpGetText(url, 3000));
        await responder.WaitAsync(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task HttpGetText_EnforcesCallerTimeoutWhenPeerStalls()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task peer = Task.Run(async () =>
        {
            using TcpClient connection = await listener.AcceptTcpClientAsync();
            await Task.Delay(300);
        });

        Assert.Throws<TimeoutException>(() => NetworkFunctions.HttpGetText($"http://127.0.0.1:{port}/", 100));
        await peer.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task HttpPostText_SendsUtf8BodyAndReturnsResponse()
    {
        using var listener = StartHttpListener(out string url);
        Task responder = RespondOnceAsync(listener, "POST", "请求：你好", "收到 POST");

        Assert.Equal("收到 POST", NetworkFunctions.HttpPostText(url, "请求：你好", "text/plain", 3000));
        await responder.WaitAsync(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task HttpRequestText_SendsCustomMethodHeadersAndUtf8Body()
    {
        using var listener = StartHttpListener(out string url);
        Task<string> responder = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
            string body = await reader.ReadToEndAsync();
            Assert.Equal("PATCH", context.Request.HttpMethod);
            Assert.Equal("demo", context.Request.Headers["X-Api-Key"]);
            Assert.StartsWith("application/json", context.Request.ContentType, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("{\"status\":\"就绪\"}", body);
            byte[] response = Encoding.UTF8.GetBytes("accepted");
            context.Response.ContentLength64 = response.Length;
            await context.Response.OutputStream.WriteAsync(response);
            context.Response.Close();
            return body;
        });

        Assert.Equal("accepted", NetworkFunctions.HttpRequestText(
            "PATCH", url, "{\"status\":\"就绪\"}", "X-Api-Key: demo", "application/json", 3000));
        Assert.Equal("{\"status\":\"就绪\"}", await responder.WaitAsync(TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public async Task HttpDownloadFile_WritesResponseAndReturnsFullDestinationPath()
    {
        using var listener = StartHttpListener(out string url);
        const string payload = "binary payload — 下载完成";
        Task responder = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            byte[] response = Encoding.UTF8.GetBytes(payload);
            context.Response.ContentLength64 = response.Length;
            await context.Response.OutputStream.WriteAsync(response);
            context.Response.Close();
        });
        string directory = Path.Combine(Path.GetTempPath(), "EplStudioNetworkTests", Guid.NewGuid().ToString("N"));
        string destination = Path.Combine(directory, "download.txt");
        try
        {
            Assert.Equal(Path.GetFullPath(destination), NetworkFunctions.HttpDownloadFile(url, destination, 3000));
            Assert.Equal(payload, await File.ReadAllTextAsync(destination));
            await responder.WaitAsync(TimeSpan.FromSeconds(4));
        }
        finally
        {
            if (File.Exists(destination)) File.Delete(destination);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    [Fact]
    public void ResolveHostName_ResolvesLocalhostWithoutExternalNetwork()
    {
        string addresses = NetworkFunctions.ResolveHostName("localhost");

        Assert.Contains(Environment.NewLine, addresses);
        Assert.Contains(addresses.Split(Environment.NewLine), address => address is "127.0.0.1" or "::1");
    }

    [Theory]
    [InlineData("file:///tmp/not-http")]
    [InlineData("invalid-url")]
    public void HttpGetText_RejectsNonHttpUrls(string url)
    {
        Assert.Throws<ArgumentException>(() => NetworkFunctions.HttpGetText(url));
    }

    private static HttpListener StartHttpListener(out string url)
    {
        int port = GetAvailablePort();
        url = $"http://127.0.0.1:{port}/";
        var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();
        return listener;
    }

    private static async Task RespondOnceAsync(HttpListener listener, string expectedMethod, string expectedBody, string responseBody)
    {
        HttpListenerContext context = await listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
        using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
        string body = await reader.ReadToEndAsync();
        Assert.Equal(expectedMethod, context.Request.HttpMethod);
        Assert.Equal(expectedBody, body);
        byte[] response = Encoding.UTF8.GetBytes(responseBody);
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.ContentLength64 = response.Length;
        await context.Response.OutputStream.WriteAsync(response);
        context.Response.Close();
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
