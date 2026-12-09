using System.Text.Json;
using MailKit.Net.Pop3;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace EplStudio.Runtime.Communication;

public static class MailFunctions
{
    private const int MaximumMessagesPerRead = 50;
    private const int MaximumMessageBytes = 10 * 1024 * 1024;
    private const long MaximumAttachmentBytes = 20L * 1024 * 1024;

    public static string SendSmtpEmail(
        string host,
        int port,
        string username,
        string password,
        string fromAddress,
        string toAddresses,
        string subject,
        string body,
        string securityMode = "StartTls",
        int timeoutMs = 30000,
        string attachmentPaths = "")
    {
        ValidateConnection(host, port, username, password, timeoutMs);
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(RequireValue(fromAddress, nameof(fromAddress))));
        AddMailboxes(message.To, toAddresses, nameof(toAddresses));
        message.Subject = subject ?? string.Empty;

        var bodyBuilder = new BodyBuilder { TextBody = body ?? string.Empty };
        long attachmentBytes = 0;
        foreach (string path in (attachmentPaths ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string fullPath = Path.GetFullPath(path);
            var file = new FileInfo(fullPath);
            if (!file.Exists) throw new FileNotFoundException("邮件附件不存在。", fullPath);
            attachmentBytes += file.Length;
            if (attachmentBytes > MaximumAttachmentBytes)
                throw new InvalidDataException("邮件附件总大小不能超过 20 MiB。");
            bodyBuilder.Attachments.Add(fullPath);
        }
        message.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient();
        client.Timeout = timeoutMs;
        client.Connect(host.Trim(), port, ParseSecurityMode(securityMode));
        client.Authenticate(username, password);
        string response = client.Send(message);
        client.Disconnect(true);
        return response;
    }

    public static string ReadPop3Inbox(
        string host,
        int port,
        string username,
        string password,
        int maximumMessages = 10,
        string securityMode = "StartTls",
        int timeoutMs = 30000)
    {
        ValidateConnection(host, port, username, password, timeoutMs);
        if (maximumMessages is < 1 or > MaximumMessagesPerRead)
            throw new ArgumentOutOfRangeException(nameof(maximumMessages), $"每次最多读取 {MaximumMessagesPerRead} 封邮件。");

        using var client = new Pop3Client();
        client.Timeout = timeoutMs;
        client.Connect(host.Trim(), port, ParseSecurityMode(securityMode));
        client.Authenticate(username, password);
        int count = client.Count;
        int firstIndex = Math.Max(0, count - maximumMessages);
        var messages = new List<Pop3MessageSummary>(count - firstIndex);
        for (int index = firstIndex; index < count; index++)
        {
            int size = client.GetMessageSize(index);
            if (size > MaximumMessageBytes)
                throw new InvalidDataException($"第 {index + 1} 封邮件超过 10 MiB 限制，未下载该邮件。");
            MimeMessage message = client.GetMessage(index);
            string preview = message.TextBody ?? message.HtmlBody ?? string.Empty;
            preview = preview.Length <= 4096 ? preview : preview[..4096];
            messages.Add(new Pop3MessageSummary(
                index + 1,
                client.GetMessageUid(index),
                string.Join(", ", message.From.Select(address => address.ToString())),
                message.Subject ?? string.Empty,
                message.Date,
                preview));
        }
        client.Disconnect(true);
        return JsonSerializer.Serialize(messages, new JsonSerializerOptions { WriteIndented = true });
    }

    private static void ValidateConnection(string host, int port, string username, string password, int timeoutMs)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Contains('/') || host.Contains('\\') || host.Contains('@') ||
            Uri.CheckHostName(host.Trim()) == UriHostNameType.Unknown)
            throw new ArgumentException("邮件服务器必须是有效的主机名或 IP 地址。", nameof(host));
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port), "邮件服务器端口必须在 1 到 65535 之间。");
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("邮件账号不能为空。", nameof(username));
        if (password is null) throw new ArgumentNullException(nameof(password));
        if (timeoutMs is < 100 or > 120000) throw new ArgumentOutOfRangeException(nameof(timeoutMs), "邮件超时必须在 100 到 120000 毫秒之间。");
    }

    private static string RequireValue(string value, string parameterName) =>
        !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("邮件地址不能为空。", parameterName);

    private static void AddMailboxes(InternetAddressList recipients, string addresses, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(addresses)) throw new ArgumentException("收件人地址不能为空。", parameterName);
        foreach (string address in addresses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            recipients.Add(MailboxAddress.Parse(address));
        if (recipients.Count == 0) throw new ArgumentException("至少需要一个收件人地址。", parameterName);
    }

    private static SecureSocketOptions ParseSecurityMode(string mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
            throw new ArgumentException("TLS 模式不能为空。", nameof(mode));

        return mode.Trim().ToLowerInvariant() switch
        {
            "starttls" or "显式tls" => SecureSocketOptions.StartTls,
            "starttlswhenavailable" or "可选starttls" => SecureSocketOptions.StartTlsWhenAvailable,
            "ssl" or "sslonconnect" or "隐式tls" => SecureSocketOptions.SslOnConnect,
            "none" or "无加密" => SecureSocketOptions.None,
            _ => throw new ArgumentException("TLS 模式必须为 StartTls、StartTlsWhenAvailable、SslOnConnect 或 None。", nameof(mode)),
        };
    }

    private sealed record Pop3MessageSummary(int Index, string Uid, string From, string Subject, DateTimeOffset Date, string Preview);
}
