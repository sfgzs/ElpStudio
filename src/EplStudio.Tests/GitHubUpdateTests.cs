using System.Net;
using System.Net.Http;
using System.Text;
using EplStudio.Update;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 软件自更新链路：URL 解析、GitHub Releases JSON 解析、版本比较、资产筛选、
/// SHA256 校验与安装脚本内容，均不依赖真实网络。
/// </summary>
public sealed class GitHubUpdateTests
{
    private const string ReleaseJson = """
    {
      "tag_name": "v1.2.3",
      "name": "EplStudio 1.2.3",
      "body": "修复更新检查",
      "published_at": "2026-12-08T10:00:00Z",
      "html_url": "https://github.com/acme/EplStudio/releases/tag/v1.2.3",
      "prerelease": false,
      "assets": [
        { "name": "EplStudio-1.2.3-win-x64.zip", "size": 2048,
          "browser_download_url": "https://github.com/acme/EplStudio/releases/download/v1.2.3/EplStudio-1.2.3-win-x64.zip",
          "digest": "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
          "content_type": "application/zip" },
        { "name": "EplStudio-symbols.zip", "size": 10,
          "browser_download_url": "https://example.com/symbols.zip", "content_type": "application/zip" }
      ]
    }
    """;

    [Fact]
    public void Github源解析出Latest接口且占位配置被拒绝()
    {
        var options = new UpdateOptions
        {
            GitHub = new GitHubSource { Owner = "acme", Repo = "EplStudio" },
        };
        string? url = UpdateRules.ResolveLatestUrl(options, out string? error);
        Assert.Equal("https://api.github.com/repos/acme/EplStudio/releases/latest", url);
        Assert.Null(error);

        var placeholder = new UpdateOptions
        {
            GitHub = new GitHubSource { Owner = "your-github-name", Repo = "EplStudio" },
        };
        Assert.Null(UpdateRules.ResolveLatestUrl(placeholder, out error));
        Assert.Contains("owner/repo", error);
    }

    [Fact]
    public void 解析Release对象与数组并过滤无效项()
    {
        IReadOnlyList<UpdateRelease> releases = UpdateRules.ParseReleases(ReleaseJson);
        Assert.Single(releases);
        UpdateRelease release = releases[0];
        Assert.Equal("v1.2.3", release.TagName);
        Assert.Equal(2, release.Assets.Count);
        Assert.Equal("修复更新检查", release.Body);

        string array = $"[{ReleaseJson},{{\"name\":\"no tag\"}}]";
        Assert.Single(UpdateRules.ParseReleases(array));

        Assert.Throws<UpdateSourceException>(() => UpdateRules.ParseReleases("{}"));
    }

    [Fact]
    public void 版本解析与比较覆盖v前缀与预发布后缀()
    {
        Assert.Equal(new Version(1, 2, 3), UpdateRules.ParseVersion("v1.2.3"));
        Assert.Equal(new Version(1, 2, 0), UpdateRules.ParseVersion("1.2.0-beta"));
        Assert.Null(UpdateRules.ParseVersion("not-a-version"));
        Assert.True(UpdateRules.IsNewer(new Version(1, 2, 3), new Version(1, 2, 2)));
        Assert.False(UpdateRules.IsNewer(new Version(1, 2, 2), new Version(1, 2, 3)));
        Assert.False(UpdateRules.IsNewer(null, new Version(1, 2, 2)));
    }

    [Fact]
    public void 资产筛选跳过符号包且优先前缀匹配()
    {
        UpdateRelease release = UpdateRules.ParseReleases(ReleaseJson)[0];
        UpdateAsset? package = UpdateRules.SelectPackage(release, "EplStudio");
        Assert.NotNull(package);
        Assert.Equal("EplStudio-1.2.3-win-x64.zip", package!.Name);
        Assert.DoesNotContain("symbols", package.Name, StringComparison.OrdinalIgnoreCase);

        Assert.Null(UpdateRules.SelectPackage(new UpdateRelease("v1", "", "", DateTimeOffset.MinValue, "", false,
            new[] { new UpdateAsset("x.exe", 1, "https://x", "", "") }), null));
    }

    [Fact]
    public void Digest解析只接受sha256前缀()
    {
        UpdateAsset asset = UpdateRules.ParseReleases(ReleaseJson)[0].Assets[0];
        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            UpdateRules.GetSha256(asset));
        Assert.Null(UpdateRules.GetSha256(asset with { Digest = "md5:abc" }));
    }

    [Fact]
    public async Task 客户端处理404与限流并给出可展示原因()
    {
        var handler = new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.NotFound));
        using var client = new GitHubUpdateClient(new HttpClient(handler));
        await Assert.ThrowsAsync<UpdateSourceException>(() =>
            client.GetReleasesAsync("https://api.github.com/repos/a/b/releases/latest"));

        handler = new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var limited = new GitHubUpdateClient(new HttpClient(handler));
        var error = await Assert.ThrowsAsync<UpdateSourceException>(() =>
            limited.GetReleasesAsync("https://api.github.com/repos/a/b/releases/latest"));
        Assert.Contains("频率", error.Message);
    }

    [Fact]
    public async Task 客户端下载写入临时文件并报告进度()
    {
        byte[] payload = Encoding.UTF8.GetBytes("update-package");
        var handler = new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload),
            };
            response.Content.Headers.ContentLength = payload.Length;
            return response;
        });
        using var client = new GitHubUpdateClient(new HttpClient(handler));
        string directory = Path.Combine(Path.GetTempPath(), "eplstudio-update-test-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "package.zip");
        try
        {
            var progress = new List<double>();
            long size = await client.DownloadAsync(
                new UpdateAsset("package.zip", payload.Length, "https://example.com/package.zip", "", ""),
                path, new Progress<double>(progress.Add));
            Assert.Equal(payload.Length, size);
            Assert.Equal(payload, File.ReadAllBytes(path));
            Assert.NotEmpty(progress);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void 安装脚本包含等待与解压命令且无明文占位符()
    {
        string scriptPath = UpdateInstaller.BuildInstallScript(
            @"C:\temp\package.zip", @"C:\Program Files\EplStudio", "EplStudio.App.exe", 1234);
        string script = File.ReadAllText(scriptPath);
        File.Delete(scriptPath);
        Assert.Contains("tasklist", script);
        Assert.Contains("setlocal enabledelayedexpansion", script);
        Assert.Contains("!WAITED!", script);
        Assert.Contains("Expand-Archive", script);
        Assert.Contains("C:\\Program Files\\EplStudio", script);
        Assert.Contains("EplStudio.App.exe", script);
        Assert.DoesNotContain("your-github-name", script);
    }

    [Fact]
    public void SHA256校验对空摘要放行对错误摘要拒绝()
    {
        string directory = Path.Combine(Path.GetTempPath(), "eplstudio-hash-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "package.bin");
        try
        {
            File.WriteAllText(path, "abc");
            Assert.True(UpdateInstaller.Verify(path, null));
            Assert.True(UpdateInstaller.Verify(path, UpdateInstaller.ComputeSha256(path)));
            Assert.False(UpdateInstaller.Verify(path, new string('0', 64)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task 端到端通过本地Http服务器完成检查下载与校验()
    {
        const string payload = "fake-update-package-content";
        string digest = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        string releaseJson = $$"""
            {"tag_name":"v9.9.9","name":"v9.9.9","body":"端到端","published_at":"2026-12-09T00:00:00Z",
             "html_url":"https://github.com/acme/EplStudio/releases/tag/v9.9.9","prerelease":false,
             "assets":[{"name":"EplStudio-9.9.9-win-x64.zip","size":{{payload.Length}},
             "browser_download_url":"http://127.0.0.1:{PORT}/pkg.zip","digest":"sha256:{{digest}}",
             "content_type":"application/zip"}]}
            """;

        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        releaseJson = releaseJson.Replace("{PORT}", port.ToString());
        byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
        byte[] releaseBytes = Encoding.UTF8.GetBytes(releaseJson);

        var server = Task.Run(async () =>
        {
            for (int i = 0; i < 2; i++)
            {
                using var client = await listener.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                var buffer = new byte[4096];
                await stream.ReadAsync(buffer, CancellationToken.None); // 消费请求头
                bool isPackage = releaseJson.Contains("/pkg.zip") && i == 1;
                byte[] body = isPackage ? payloadBytes : releaseBytes;
                string contentType = isPackage ? "application/zip" : "application/json";
                string header = $"HTTP/1.1 200 OK\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                byte[] headerBytes = Encoding.ASCII.GetBytes(header);
                await stream.WriteAsync(headerBytes, CancellationToken.None);
                await stream.WriteAsync(body, CancellationToken.None);
            }
        });

        string directory = Path.Combine(Path.GetTempPath(), "eplstudio-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var client = new GitHubUpdateClient();
            IReadOnlyList<UpdateRelease> releases = await client.GetReleasesAsync(
                $"http://127.0.0.1:{port}/releases/latest");
            UpdateRelease release = Assert.Single(releases);
            Assert.Equal("v9.9.9", release.TagName);
            UpdateAsset? package = UpdateRules.SelectPackage(release, "EplStudio");
            Assert.NotNull(package);

            string path = Path.Combine(directory, "pkg.zip");
            long size = await client.DownloadAsync(package!, path);
            Assert.Equal(payloadBytes.Length, size);
            Assert.Equal(digest, UpdateInstaller.ComputeSha256(path));
            Assert.True(UpdateInstaller.Verify(path, UpdateRules.GetSha256(package!)));
        }
        finally
        {
            listener.Stop();
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_respond(request));
    }
}
