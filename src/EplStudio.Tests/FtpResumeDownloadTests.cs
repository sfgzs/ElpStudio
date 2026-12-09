using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class FtpResumeDownloadTests
{
    [Fact]
    public void ResumeDownload_RestartsFromPartialLengthAndPreservesDestinationUntilComplete()
    {
        byte[] payload = Enumerable.Range(0, 256 * 1024).Select(index => (byte)(index % 239)).ToArray();
        using var server = new LocalFtpServer(payload);
        string workingDirectory = Path.Combine(Path.GetTempPath(), "EplStudio-FtpResumeDownload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workingDirectory);
        string destination = Path.Combine(workingDirectory, "payload.bin");
        byte[] oldDestination = Encoding.UTF8.GetBytes("existing destination stays until complete");
        File.WriteAllBytes(destination, oldDestination);

        try
        {
            Assert.Throws<IOException>(() => FtpFunctions.ResumeDownloadFile("127.0.0.1", server.Port, "user", "secret", "/payload.bin", destination, timeoutMs: 5000));

            Assert.Equal(oldDestination, File.ReadAllBytes(destination));
            Assert.True(File.Exists(destination + ".partial"));
            int partialLength = checked((int)new FileInfo(destination + ".partial").Length);
            Assert.InRange(partialLength, 1, payload.Length - 1);

            Assert.Equal(Path.GetFullPath(destination), FtpFunctions.ResumeDownloadFile("127.0.0.1", server.Port, "user", "secret", "/payload.bin", destination, timeoutMs: 5000));

            Assert.Equal(payload, File.ReadAllBytes(destination));
            Assert.False(File.Exists(destination + ".partial"));
            Assert.False(File.Exists(destination + ".partial.json"));
            Assert.Contains(server.Commands, command => command == $"REST {partialLength}");
            Assert.Equal(2, server.Commands.Count(command => command.StartsWith("RETR ", StringComparison.Ordinal)));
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
        private readonly byte[] _payload;
        private readonly object _commandsLock = new();
        private readonly List<string> _commands = [];
        private readonly Task _serveTask;
        private int _truncateFirstDownload = 1;

        public LocalFtpServer(byte[] payload)
        {
            _payload = payload;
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
                _ = HandleControlAsync(control, _cancellation.Token);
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
                while (!cancellationToken.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(cancellationToken);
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
                            await writer.WriteLineAsync($"213 {_payload.Length}");
                            break;
                        case "MDTM":
                            await writer.WriteLineAsync("213 20260101000000");
                            break;
                        case "REST":
                            restartOffset = long.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
                            await writer.WriteLineAsync("350 Restart position accepted");
                            break;
                        case "PASV":
                            dataListener?.Stop();
                            dataListener = new TcpListener(IPAddress.Loopback, 0);
                            dataListener.Start();
                            int dataPort = ((IPEndPoint)dataListener.LocalEndpoint).Port;
                            await writer.WriteLineAsync($"227 Entering Passive Mode (127,0,0,1,{dataPort / 256},{dataPort % 256})");
                            break;
                        case "RETR":
                            if (dataListener is null) throw new InvalidOperationException("PASV was not requested before RETR.");
                            await writer.WriteLineAsync("150 Opening data connection");
                            using (dataListener)
                            using (TcpClient data = await dataListener.AcceptTcpClientAsync(cancellationToken))
                            using (NetworkStream output = data.GetStream())
                            {
                                int offset = checked((int)restartOffset);
                                int byteCount = Interlocked.Exchange(ref _truncateFirstDownload, 0) == 1
                                    ? _payload.Length / 2
                                    : _payload.Length - offset;
                                await output.WriteAsync(_payload.AsMemory(offset, byteCount), cancellationToken);
                                await output.FlushAsync(cancellationToken);
                            }
                            dataListener = null;
                            restartOffset = 0;
                            await writer.WriteLineAsync("226 Transfer complete");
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
