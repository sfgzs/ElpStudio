using System.Net;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口；同一 collection 串行执行，消除并行偶发超时。
[Collection("network-loopback")]
public sealed class HttpProxyFunctionsTests
{
    [Fact]
    public async Task HttpProxyRequestAndDownload_SendRequestsThroughConfiguredLoopbackProxy()
    {
        using HttpListener proxy = StartProxy(out string proxyUrl);
        Task proxyRequests = Task.Run(async () =>
        {
            HttpListenerContext requestContext = await proxy.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            Assert.Equal("POST", requestContext.Request.HttpMethod);
            Assert.Contains("http://destination.invalid/api", requestContext.Request.RawUrl, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("demo", requestContext.Request.Headers["X-Proxy-Test"]);
            using (var reader = new StreamReader(requestContext.Request.InputStream, requestContext.Request.ContentEncoding))
                Assert.Equal("请求内容", await reader.ReadToEndAsync());
            await WriteResponseAsync(requestContext, "代理响应");

            HttpListenerContext downloadContext = await proxy.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(4));
            Assert.Equal("GET", downloadContext.Request.HttpMethod);
            Assert.Contains("http://destination.invalid/file.bin", downloadContext.Request.RawUrl, StringComparison.OrdinalIgnoreCase);
            await WriteResponseAsync(downloadContext, "代理下载内容");
        });

        Assert.Equal("代理响应", NetworkFunctions.HttpProxyRequestText(
            "POST", "http://destination.invalid/api", proxyUrl, "请求内容", "X-Proxy-Test: demo", "text/plain", 3000));

        string directory = Path.Combine(Path.GetTempPath(), "EplStudioProxyTests", Guid.NewGuid().ToString("N"));
        string destination = Path.Combine(directory, "download.bin");
        try
        {
            Assert.Equal(Path.GetFullPath(destination), NetworkFunctions.HttpProxyDownloadFile(
                "http://destination.invalid/file.bin", destination, proxyUrl, 3000));
            Assert.Equal("代理下载内容", await File.ReadAllTextAsync(destination));
            await proxyRequests.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            if (File.Exists(destination)) File.Delete(destination);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    [Theory]
    [InlineData("file://localhost/proxy")]
    [InlineData("http://user:password@127.0.0.1:8888")]
    public void HttpProxyRequest_RejectsUnsupportedOrCredentialBearingProxyUrl(string proxyUrl)
    {
        Assert.Throws<ArgumentException>(() => NetworkFunctions.HttpProxyRequestText("GET", "http://destination.invalid/", proxyUrl));
    }

    private static HttpListener StartProxy(out string proxyUrl)
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        proxyUrl = $"http://127.0.0.1:{port}/";
        var proxy = new HttpListener();
        proxy.Prefixes.Add(proxyUrl);
        proxy.Start();
        return proxy;
    }

    private static async Task WriteResponseAsync(HttpListenerContext context, string body)
    {
        byte[] response = Encoding.UTF8.GetBytes(body);
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.ContentLength64 = response.Length;
        await context.Response.OutputStream.WriteAsync(response);
        context.Response.Close();
    }
}
