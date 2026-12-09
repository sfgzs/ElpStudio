using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class HttpResumeDownloadTests
{
    [Fact]
    public async Task HttpResumeDownload_ResumesPartialFileWithRangeAndIfRange()
    {
        using TcpListener listener = StartListener(out string url);
        byte[] payload = Encoding.UTF8.GetBytes("first-part|second-part|完成");
        int resumeOffset = payload.Length / 2;
        const string etag = "\"stable-v1\"";
        Task server = Task.Run(async () =>
        {
            using (TcpClient initial = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
            {
                NetworkStream stream = initial.GetStream();
                string headers = await ReadRequestHeadersAsync(stream);
                Assert.DoesNotContain("\r\nRange:", headers, StringComparison.OrdinalIgnoreCase);
                byte[] responseHeaders = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nETag: {etag}\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(responseHeaders);
                await stream.WriteAsync(payload.AsMemory(0, resumeOffset));
                await stream.FlushAsync();
            }

            using (TcpClient resume = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
            {
                NetworkStream stream = resume.GetStream();
                string headers = await ReadRequestHeadersAsync(stream);
                Assert.Contains($"\r\nRange: bytes={resumeOffset}-\r\n", headers, StringComparison.OrdinalIgnoreCase);
                Assert.Contains($"\r\nIf-Range: {etag}\r\n", headers, StringComparison.OrdinalIgnoreCase);
                byte[] remaining = payload[resumeOffset..];
                byte[] responseHeaders = Encoding.ASCII.GetBytes($"HTTP/1.1 206 Partial Content\r\nETag: {etag}\r\nContent-Range: bytes {resumeOffset}-{payload.Length - 1}/{payload.Length}\r\nContent-Length: {remaining.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(responseHeaders);
                await stream.WriteAsync(remaining);
                await stream.FlushAsync();
            }
        });

        string directory = Path.Combine(Path.GetTempPath(), "EplStudioResumeTests", Guid.NewGuid().ToString("N"));
        string destination = Path.Combine(directory, "payload.bin");
        try
        {
            Exception? firstFailure = Record.Exception(() => NetworkFunctions.HttpResumeDownloadFile(url, destination, 3000));
            Assert.NotNull(firstFailure);
            Assert.True(File.Exists(destination + ".partial"));
            Assert.Equal(resumeOffset, new FileInfo(destination + ".partial").Length);

            Assert.Equal(Path.GetFullPath(destination), NetworkFunctions.HttpResumeDownloadFile(url, destination, 3000));
            Assert.Equal(payload, await File.ReadAllBytesAsync(destination));
            Assert.False(File.Exists(destination + ".partial"));
            Assert.False(File.Exists(destination + ".partial.json"));
            await server.WaitAsync(TimeSpan.FromSeconds(6));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task HttpResumeDownload_RestartsWhenServerIgnoresRange()
    {
        using TcpListener listener = StartListener(out string url);
        const string etag = "\"restart-v1\"";
        byte[] payload = Encoding.UTF8.GetBytes("fresh complete response");
        int resumeOffset = 7;
        Task server = Task.Run(async () =>
        {
            using (TcpClient initial = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
            {
                NetworkStream stream = initial.GetStream();
                await ReadRequestHeadersAsync(stream);
                byte[] responseHeaders = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nETag: {etag}\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(responseHeaders);
                await stream.WriteAsync(Encoding.ASCII.GetBytes("partial"));
                await stream.FlushAsync();
            }

            using (TcpClient retry = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
            {
                NetworkStream stream = retry.GetStream();
                string headers = await ReadRequestHeadersAsync(stream);
                Assert.Contains($"\r\nRange: bytes={resumeOffset}-\r\n", headers, StringComparison.OrdinalIgnoreCase);
                byte[] responseHeaders = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nETag: {etag}\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(responseHeaders);
                await stream.WriteAsync(payload);
                await stream.FlushAsync();
            }
        });

        string directory = Path.Combine(Path.GetTempPath(), "EplStudioResumeTests", Guid.NewGuid().ToString("N"));
        string destination = Path.Combine(directory, "payload.bin");
        try
        {
            Assert.NotNull(Record.Exception(() => NetworkFunctions.HttpResumeDownloadFile(url, destination, 3000)));
            Assert.Equal(Path.GetFullPath(destination), NetworkFunctions.HttpResumeDownloadFile(url, destination, 3000));
            Assert.Equal(payload, await File.ReadAllBytesAsync(destination));
            await server.WaitAsync(TimeSpan.FromSeconds(6));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void HttpResumeDownload_RejectsInvalidUrlAndTimeout()
    {
        Assert.Throws<ArgumentException>(() => NetworkFunctions.HttpResumeDownloadFile("file:///local", "out.bin"));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkFunctions.HttpResumeDownloadFile("http://127.0.0.1/", "out.bin", 99));
    }

    private static TcpListener StartListener(out string url)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        url = $"http://127.0.0.1:{port}/";
        return listener;
    }

    private static async Task<string> ReadRequestHeadersAsync(NetworkStream stream)
    {
        using var headers = new MemoryStream();
        byte[] oneByte = new byte[1];
        while (headers.Length < 16 * 1024)
        {
            int read = await stream.ReadAsync(oneByte);
            if (read == 0) throw new IOException("HTTP 客户端在请求头完整到达前关闭了连接。");
            headers.WriteByte(oneByte[0]);
            if (headers.Length >= 4)
            {
                byte[] current = headers.GetBuffer();
                int length = checked((int)headers.Length);
                if (current[length - 4] == '\r' && current[length - 3] == '\n' && current[length - 2] == '\r' && current[length - 1] == '\n')
                    return Encoding.ASCII.GetString(current, 0, length);
            }
        }
        throw new InvalidDataException("HTTP 请求头超过测试安全上限。");
    }
}
