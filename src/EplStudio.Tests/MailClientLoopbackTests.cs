using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class MailClientLoopbackTests
{
    [Fact]
    public async Task SendSmtpEmail_AuthenticatesAndSubmitsMessageToLoopbackServer()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task<string> server = Task.Run(async () =>
        {
            using TcpClient connection = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
            NetworkStream stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 localhost SMTP ready");
            var message = new StringBuilder();
            bool readingData = false;
            while (true)
            {
                string? line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(line);
                if (readingData)
                {
                    if (line == ".")
                    {
                        readingData = false;
                        await writer.WriteLineAsync("250 2.0.0 accepted");
                        continue;
                    }
                    message.AppendLine(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line);
                    continue;
                }

                string command = line!;
                if (command.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase) || command.StartsWith("HELO ", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("250-localhost");
                    await writer.WriteLineAsync("250-AUTH PLAIN LOGIN");
                    await writer.WriteLineAsync("250 SIZE 10485760");
                }
                else if (command.StartsWith("AUTH PLAIN", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("235 2.7.0 authenticated");
                }
                else if (command.Equals("AUTH LOGIN", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("334 VXNlcm5hbWU6");
                    await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    await writer.WriteLineAsync("334 UGFzc3dvcmQ6");
                    await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    await writer.WriteLineAsync("235 2.7.0 authenticated");
                }
                else if (command.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase) || command.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("250 2.1.0 OK");
                }
                else if (command.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    readingData = true;
                    await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                }
                else if (command.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("221 2.0.0 bye");
                    return message.ToString();
                }
                else
                {
                    await writer.WriteLineAsync("250 2.0.0 OK");
                }
            }
        });

        string status = MailFunctions.SendSmtpEmail("127.0.0.1", port, "test-user", "test-password",
            "sender@example.test", "receiver@example.test", "loopback subject", "loopback body", "None", 5000);
        string sentMessage = await server.WaitAsync(TimeSpan.FromSeconds(6));

        Assert.Contains("accepted", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Subject: loopback subject", sentMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("loopback body", sentMessage, StringComparison.Ordinal);
        Assert.Contains("To: receiver@example.test", sentMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadPop3Inbox_ReturnsMessageSummaryWithoutDeletingMessage()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string message = "From: sender@example.test\r\nTo: receiver@example.test\r\nSubject: loopback inbox\r\nDate: Tue, 02 Dec 2025 08:00:00 +0000\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=utf-8\r\n\r\nhello from POP3\r\n";
        int messageSize = Encoding.UTF8.GetByteCount(message);
        Task<string[]> server = Task.Run(async () =>
        {
            using TcpClient connection = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
            NetworkStream stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
            var commands = new List<string>();
            await writer.WriteLineAsync("+OK localhost POP3 ready");
            while (true)
            {
                string? line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(line);
                string command = line!;
                commands.Add(command);
                string[] parts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0].ToUpperInvariant())
                {
                    case "CAPA":
                        await writer.WriteLineAsync("+OK capabilities");
                        await writer.WriteLineAsync("USER");
                        await writer.WriteLineAsync("UIDL");
                        await writer.WriteLineAsync("TOP");
                        await writer.WriteLineAsync(".");
                        break;
                    case "USER":
                    case "PASS":
                        await writer.WriteLineAsync("+OK accepted");
                        break;
                    case "STAT":
                        await writer.WriteLineAsync($"+OK 1 {messageSize}");
                        break;
                    case "LIST":
                        await writer.WriteLineAsync(parts.Length == 1 ? $"+OK 1 messages ({messageSize} octets)" : $"+OK 1 {messageSize}");
                        if (parts.Length == 1)
                        {
                            await writer.WriteLineAsync($"1 {messageSize}");
                            await writer.WriteLineAsync(".");
                        }
                        break;
                    case "UIDL":
                        await writer.WriteLineAsync(parts.Length == 1 ? "+OK unique-id listing follows" : "+OK 1 loopback-uid");
                        if (parts.Length == 1)
                        {
                            await writer.WriteLineAsync("1 loopback-uid");
                            await writer.WriteLineAsync(".");
                        }
                        break;
                    case "RETR":
                        await writer.WriteLineAsync($"+OK {messageSize} octets");
                        foreach (string messageLine in message.TrimEnd('\r', '\n').Split("\r\n"))
                            await writer.WriteLineAsync(messageLine.StartsWith(".", StringComparison.Ordinal) ? "." + messageLine : messageLine);
                        await writer.WriteLineAsync(".");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("+OK bye");
                        return commands.ToArray();
                    default:
                        await writer.WriteLineAsync("-ERR unsupported command");
                        break;
                }
            }
        });

        string json = MailFunctions.ReadPop3Inbox("127.0.0.1", port, "test-user", "test-password", 5, "None", 5000);
        string[] observedCommands = await server.WaitAsync(TimeSpan.FromSeconds(6));
        using JsonDocument result = JsonDocument.Parse(json);
        JsonElement summary = Assert.Single(result.RootElement.EnumerateArray());

        Assert.Equal("loopback-uid", summary.GetProperty("Uid").GetString());
        Assert.Equal("loopback inbox", summary.GetProperty("Subject").GetString());
        Assert.Contains("hello from POP3", summary.GetProperty("Preview").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(observedCommands, command => command.StartsWith("DELE", StringComparison.OrdinalIgnoreCase));
    }
}
