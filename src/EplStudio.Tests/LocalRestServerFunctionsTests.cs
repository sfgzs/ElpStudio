using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

// 阶段 44：网络回环用例已全部使用临时端口；同一 collection 串行执行，消除并行偶发超时。
[Collection("network-loopback")]
public sealed class LocalRestServerFunctionsTests
{
    [Fact]
    public async Task LocalRestServer_HandlesStatusEchoValidationAndNotFoundOnLoopback()
    {
        int port = GetAvailablePort();
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        LocalRestServerFunctions.Start(port);
        try
        {
            Assert.Throws<TimeoutException>(() => LocalRestServerFunctions.HandleOneRequest(100));
            Task<string> statusLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            HttpResponseMessage status = await client.GetAsync($"http://127.0.0.1:{port}/api/status");
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);
            Assert.Contains("\"status\":\"ready\"", await status.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.StartsWith("GET /api/status → 200", await statusLog.WaitAsync(TimeSpan.FromSeconds(4)), StringComparison.Ordinal);

            Task<string> echoLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            using var requestBody = new StringContent("{\"device\":\"demo\"}", Encoding.UTF8, "application/json");
            HttpResponseMessage echo = await client.PostAsync($"http://127.0.0.1:{port}/api/echo", requestBody);
            Assert.Equal(HttpStatusCode.OK, echo.StatusCode);
            using JsonDocument echoDocument = JsonDocument.Parse(await echo.Content.ReadAsStringAsync());
            Assert.Equal("{\"device\":\"demo\"}", echoDocument.RootElement.GetProperty("echo").GetString());
            Assert.StartsWith("POST /api/echo → 200", await echoLog.WaitAsync(TimeSpan.FromSeconds(4)), StringComparison.Ordinal);

            Task<string> emptyBodyLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            using var emptyBody = new StringContent(string.Empty, Encoding.UTF8, "application/json");
            HttpResponseMessage invalidBody = await client.PostAsync($"http://127.0.0.1:{port}/api/echo", emptyBody);
            Assert.Equal(HttpStatusCode.BadRequest, invalidBody.StatusCode);
            await emptyBodyLog.WaitAsync(TimeSpan.FromSeconds(4));

            Task<string> wrongMethodLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            HttpResponseMessage wrongMethod = await client.GetAsync($"http://127.0.0.1:{port}/api/echo");
            Assert.Equal(HttpStatusCode.MethodNotAllowed, wrongMethod.StatusCode);
            await wrongMethodLog.WaitAsync(TimeSpan.FromSeconds(4));

            Task<string> missingLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            HttpResponseMessage missing = await client.GetAsync($"http://127.0.0.1:{port}/missing");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal("{\"error\":\"not_found\"}", await missing.Content.ReadAsStringAsync());
            await missingLog.WaitAsync(TimeSpan.FromSeconds(4));
        }
        finally
        {
            LocalRestServerFunctions.Stop();
        }
    }

    [Fact]
    public async Task LocalRestServer_ValidatesJsonAndAppliesBoundedFaultModes()
    {
        int port = GetAvailablePort();
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        LocalRestServerFunctions.Start(port);
        try
        {
            Task<string> validLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            using var validBody = new StringContent("{\"temperature\":23.5}", Encoding.UTF8, "application/json");
            HttpResponseMessage valid = await client.PostAsync($"http://127.0.0.1:{port}/api/validate", validBody);
            Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
            Assert.Contains("\"valid\":true", await valid.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            await validLog.WaitAsync(TimeSpan.FromSeconds(4));

            Task<string> invalidLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            using var invalidBody = new StringContent("{broken", Encoding.UTF8, "application/json");
            HttpResponseMessage invalid = await client.PostAsync($"http://127.0.0.1:{port}/api/echo", invalidBody);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Contains("invalid_json", await invalid.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            await invalidLog.WaitAsync(TimeSpan.FromSeconds(4));

            LocalRestServerFunctions.ConfigureFault("delay", 150);
            Task<string> delayLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            HttpResponseMessage delayed = await client.GetAsync($"http://127.0.0.1:{port}/api/status");
            watch.Stop();
            Assert.Equal(HttpStatusCode.OK, delayed.StatusCode);
            Assert.True(watch.ElapsedMilliseconds >= 100);
            await delayLog.WaitAsync(TimeSpan.FromSeconds(4));

            LocalRestServerFunctions.ConfigureFault("failure", 0);
            Task<string> failureLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            HttpResponseMessage failure = await client.GetAsync($"http://127.0.0.1:{port}/api/status");
            Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
            await failureLog.WaitAsync(TimeSpan.FromSeconds(4));

            LocalRestServerFunctions.ConfigureFault("disconnect", 0);
            Task<string> disconnectLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetAsync($"http://127.0.0.1:{port}/api/status"));
            Assert.Contains("模拟断开", await disconnectLog.WaitAsync(TimeSpan.FromSeconds(4)), StringComparison.Ordinal);

            Assert.Throws<ArgumentOutOfRangeException>(() => LocalRestServerFunctions.ConfigureFault("delay", 5001));
            Assert.Throws<ArgumentException>(() => LocalRestServerFunctions.ConfigureFault("unknown", 0));
            LocalRestServerFunctions.ClearFault();
        }
        finally
        {
            LocalRestServerFunctions.Stop();
        }
    }

    [Fact]
    public async Task LoopbackTls_GeneratedCertificateFailsDefaultValidationButPlainLoopbackWorks()
    {
        int tlsPort = GetAvailablePort();
        int plainPort = GetAvailablePort();
        LocalRestServerFunctions.StartTlsTestServer(tlsPort);
        LocalRestServerFunctions.Start(plainPort);
        using var plainClient = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        try
        {
            Task<string> plainLog = Task.Run(() => LocalRestServerFunctions.HandleOneRequest(3000));
            HttpResponseMessage plain = await plainClient.GetAsync($"http://127.0.0.1:{plainPort}/api/status");
            await plainLog.WaitAsync(TimeSpan.FromSeconds(4));
            Assert.Equal(HttpStatusCode.OK, plain.StatusCode);

            using var tlsClient = new TcpClient();
            await tlsClient.ConnectAsync(IPAddress.Loopback, tlsPort);
            using var ssl = new SslStream(tlsClient.GetStream(), false);
            await Assert.ThrowsAsync<AuthenticationException>(() =>
                ssl.AuthenticateAsClientAsync("127.0.0.1"));
        }
        finally
        {
            LocalRestServerFunctions.StopTlsTestServer();
            LocalRestServerFunctions.Stop();
        }
    }

    [Theory]
    [InlineData("delimiter", 4, 3, 0)]
    [InlineData("fixed", 4, 2, 2)]
    [InlineData("length-prefix", 4, 3, 0)]
    public void LoopbackTcpFraming_ReconstructsMultipleFramesWithoutOutboundConnections(
        string mode, int fixedWidth, int expectedFrames, int expectedResidual)
    {
        string result = LocalRestServerFunctions.RunLoopbackFraming(mode, fixedWidth);
        Assert.Contains("本机 TCP 回环", result, StringComparison.Ordinal);
        Assert.Contains($"完整帧={expectedFrames}", result, StringComparison.Ordinal);
        Assert.Contains($"半帧残余={expectedResidual} 字节", result, StringComparison.Ordinal);
    }

    [Fact]
    public void LoopbackTcpFraming_BoundsModeAndFixedWidth()
    {
        Assert.Throws<ArgumentException>(() => LocalRestServerFunctions.RunLoopbackFraming("unknown", 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalRestServerFunctions.RunLoopbackFraming("fixed", 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalRestServerFunctions.RunLoopbackFraming("fixed", 0));
    }

    [Fact]
    public void LoopbackTls_PortsAndFaultBoundsAreProtected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalRestServerFunctions.StartTlsTestServer(80));
        int port = GetAvailablePort();
        LocalRestServerFunctions.Start(port);
        try
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LocalRestServerFunctions.ConfigureFault("delay", 5001));
            Assert.Throws<ArgumentException>(() => LocalRestServerFunctions.ConfigureFault("unknown", 0));
        }
        finally
        {
            LocalRestServerFunctions.Stop();
        }
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
