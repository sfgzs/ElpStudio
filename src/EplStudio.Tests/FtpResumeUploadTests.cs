using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class FtpResumeUploadTests
{
    [Fact]
    public void ResumeUpload_ContinuesAtRemoteSizeAndRenamesOnlyAfterVerification()
    {
        using var server = new LocalFtpServer(truncateFirstUpload: true);
        string workingDirectory = Path.Combine(Path.GetTempPath(), "EplStudio-FtpResumeUpload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workingDirectory);
        string localPath = Path.Combine(workingDirectory, "payload.bin");
        byte[] payload = Enumerable.Range(0, 256 * 1024).Select(index => (byte)(index % 251)).ToArray();
        File.WriteAllBytes(localPath, payload);

        try
        {
            Assert.Throws<IOException>(() => FtpFunctions.ResumeUploadFile("127.0.0.1", server.Port, "user", "secret", localPath, "/published.bin", timeoutMs: 5000));
            string resumeMetadata = File.ReadAllText(localPath + ".ftp-upload.json");
            Assert.DoesNotContain("secret", resumeMetadata, StringComparison.Ordinal);
            Assert.False(server.ContainsFile("/published.bin"));

            File.WriteAllText(localPath, "changed-source");
            Assert.Throws<InvalidDataException>(() => FtpFunctions.ResumeUploadFile("127.0.0.1", server.Port, "user", "secret", localPath, "/published.bin", timeoutMs: 5000));
            File.WriteAllBytes(localPath, payload);
            Assert.True(File.Exists(localPath + ".ftp-upload.json"));
            Assert.True(FtpFunctions.ResumeUploadFile("127.0.0.1", server.Port, "user", "secret", localPath, "/published.bin", timeoutMs: 5000));

            Assert.Equal(payload, server.GetFile("/published.bin"));
            Assert.Contains(server.Commands, command => command.StartsWith("REST ", StringComparison.Ordinal) && command != "REST 0");
            Assert.Contains(server.Commands, command => command == "RNTO /published.bin");
            Assert.False(File.Exists(localPath + ".ftp-upload.json"));
        }
        finally
        {
            Directory.Delete(workingDirectory, recursive: true);
        }
    }

    private sealed class LocalFtpServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cancellation = new();
        private readonly ConcurrentDictionary<string, byte[]> _files = new(StringComparer.Ordinal);
        private readonly object _commandsLock = new();
        private readonly List<string> _commands = [];
        private readonly Task _serveTask;
        private int _truncateFirstUpload;

        public LocalFtpServer(bool truncateFirstUpload)
        {
            _truncateFirstUpload = truncateFirstUpload ? 1 : 0;
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _serveTask = Task.Run(ServeAsync);
        }

        public int Port { get; }

        public IReadOnlyList<string> Commands
        {
            get
            {
                lock (_commandsLock) return _commands.ToArray();
            }
        }

        public bool ContainsFile(string path) => _files.ContainsKey(path);

        public byte[] GetFile(string path) => _files[path];

        private async Task ServeAsync()
        {
            while (!_cancellation.IsCancellationRequested)
            {
                TcpClient control;
                try
                {
                    control = await _listener.AcceptTcpClientAsync(_cancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                _ = Task.Run(() => HandleControlAsync(control, _cancellation.Token));
            }
        }

        private async Task HandleControlAsync(TcpClient control, CancellationToken cancellationToken)
        {
            using (control)
            using (var reader = new StreamReader(control.GetStream(), Encoding.ASCII, leaveOpen: true))
            using (var writer = new StreamWriter(control.GetStream(), Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true })
            {
                await writer.WriteLineAsync("220 Local test FTP ready");
                TcpListener? dataListener = null;
                long restartOffset = 0;
                string? renameFrom = null;
                while (!cancellationToken.IsCancellationRequested)
                {
                    string? line;
                    try
                    {
                        line = await reader.ReadLineAsync(cancellationToken);
                    }
                    catch (IOException)
                    {
                        return;
                    }
                    if (line is null) return;

                    lock (_commandsLock) _commands.Add(line);
                    int separator = line.IndexOf(' ');
                    string command = (separator < 0 ? line : line[..separator]).ToUpperInvariant();
                    string argument = separator < 0 ? string.Empty : Uri.UnescapeDataString(line[(separator + 1)..]);
                    switch (command)
                    {
                        case "USER":
                            await writer.WriteLineAsync("331 Password required");
                            break;
                        case "PASS":
                            await writer.WriteLineAsync("230 Logged in");
                            break;
                        case "TYPE":
                        case "OPTS":
                        case "NOOP":
                            await writer.WriteLineAsync("200 OK");
                            break;
                        case "SYST":
                            await writer.WriteLineAsync("215 UNIX Type: L8");
                            break;
                        case "PWD":
                            await writer.WriteLineAsync("257 \"/\"");
                            break;
                        case "CWD":
                            await writer.WriteLineAsync("250 Directory changed");
                            break;
                        case "SIZE":
                            if (_files.TryGetValue(argument, out byte[]? content))
                                await writer.WriteLineAsync($"213 {content.Length}");
                            else
                                await writer.WriteLineAsync("550 File unavailable");
                            break;
                        case "PASV":
                            dataListener?.Stop();
                            dataListener = new TcpListener(IPAddress.Loopback, 0);
                            dataListener.Start();
                            int dataPort = ((IPEndPoint)dataListener.LocalEndpoint).Port;
                            await writer.WriteLineAsync($"227 Entering Passive Mode (127,0,0,1,{dataPort / 256},{dataPort % 256})");
                            break;
                        case "REST":
                            restartOffset = long.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
                            await writer.WriteLineAsync("350 Restart position accepted");
                            break;
                        case "STOR":
                            await writer.WriteLineAsync("150 Opening data connection");
                            if (dataListener is null) throw new InvalidOperationException("PASV was not requested before STOR.");
                            using (dataListener)
                            using (TcpClient data = await dataListener.AcceptTcpClientAsync(cancellationToken))
                            using (var input = data.GetStream())
                            using (var received = new MemoryStream())
                            {
                                await input.CopyToAsync(received, cancellationToken);
                                byte[] newBytes = received.ToArray();
                                if (Interlocked.Exchange(ref _truncateFirstUpload, 0) == 1)
                                {
                                    Array.Resize(ref newBytes, newBytes.Length / 2);
                                    _files[argument] = newBytes;
                                }
                                else if (restartOffset > 0 && _files.TryGetValue(argument, out byte[]? previous))
                                {
                                    byte[] combined = new byte[checked((int)restartOffset) + newBytes.Length];
                                    Array.Copy(previous, combined, Math.Min(previous.Length, checked((int)restartOffset)));
                                    Array.Copy(newBytes, 0, combined, checked((int)restartOffset), newBytes.Length);
                                    _files[argument] = combined;
                                }
                                else
                                {
                                    _files[argument] = newBytes;
                                }
                            }
                            dataListener = null;
                            restartOffset = 0;
                            await writer.WriteLineAsync("226 Transfer complete");
                            break;
                        case "RNFR":
                            renameFrom = argument;
                            await writer.WriteLineAsync("350 Ready for destination name");
                            break;
                        case "RNTO":
                            if (renameFrom is null || !_files.TryRemove(renameFrom, out byte[]? renamedContent))
                            {
                                await writer.WriteLineAsync("550 Source file unavailable");
                            }
                            else
                            {
                                _files[argument] = renamedContent;
                                renameFrom = null;
                                await writer.WriteLineAsync("250 Rename successful");
                            }
                            break;
                        case "QUIT":
                            await writer.WriteLineAsync("221 Goodbye");
                            return;
                        default:
                            await writer.WriteLineAsync("200 OK");
                            break;
                    }
                }
            }
        }

        public void Dispose()
        {
            _cancellation.Cancel();
            _listener.Stop();
            _serveTask.Wait(TimeSpan.FromSeconds(2));
            _cancellation.Dispose();
        }
    }
}
