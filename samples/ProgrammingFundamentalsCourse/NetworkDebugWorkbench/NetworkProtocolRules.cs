#nullable enable annotations
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetworkDebugWorkbench;

/// <summary>从窗口代码抽出的纯协议规则，便于不启动 WPF 窗口做回归测试。</summary>
public static class NetworkProtocolRules
{
    public const int MaximumTcpFrameLength = 64 * 1024;
    public const int MaximumUdpDatagramLength = 65_507;

    public static byte[] EncodePayload(string payload, string format)
    {
        if (format == "TEXT") return Encoding.UTF8.GetBytes(payload);
        if (format != "HEX") throw new FormatException("载荷格式必须是 TEXT 或 HEX。");

        string hex = payload.Replace(" ", "", StringComparison.Ordinal)
            .Replace(",", "", StringComparison.Ordinal)
            .Replace(":", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal);
        if (hex.Any(character => !Uri.IsHexDigit(character)))
            throw new FormatException("HEX 载荷只能包含十六进制数字及空格、逗号、冒号或连字符。");
        if (hex.Length % 2 != 0)
            throw new FormatException("HEX 载荷必须包含偶数个十六进制数字。");
        return Convert.FromHexString(hex);
    }

    public static string FormatBytes(byte[] bytes)
    {
        if (bytes.Length == 0) return "(空)";
        string hex = Convert.ToHexString(bytes);
        return string.Join(" ", Enumerable.Range(0, bytes.Length).Select(index => hex.Substring(index * 2, 2)));
    }

    public static byte[] BuildFrameHeader(int payloadLength)
    {
        ValidateFrameLength(payloadLength);
        byte[] header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(header, payloadLength);
        return header;
    }

    public static int ParseFrameLength(ReadOnlySpan<byte> header)
    {
        if (header.Length != sizeof(int))
            throw new InvalidDataException("TCP 帧头必须是 4 字节。");
        int frameLength = BinaryPrimitives.ReadInt32BigEndian(header);
        ValidateFrameLength(frameLength);
        return frameLength;
    }

    public static void ValidateSession(string protocol, string address, int port, int timeoutMs, string format, string payload)
    {
        if (protocol is not ("TCP" or "UDP"))
            throw new InvalidDataException("会话传输类型必须是 TCP 或 UDP。");
        if (format is not ("TEXT" or "HEX"))
            throw new InvalidDataException("会话载荷格式必须是 TEXT 或 HEX。");
        if (!IPAddress.TryParse(address, out IPAddress? parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            throw new InvalidDataException("会话地址必须是有效的 IPv4 地址。");
        if (port is < 1 or > 65535)
            throw new InvalidDataException("会话端口必须在 1 到 65535 之间。");
        if (timeoutMs is < 100 or > 120_000)
            throw new InvalidDataException("会话超时必须在 100 到 120000 毫秒之间。");

        byte[] bytes = EncodePayload(payload, format);
        int maximumLength = protocol == "TCP" ? MaximumTcpFrameLength : MaximumUdpDatagramLength;
        if (bytes.Length > maximumLength)
            throw new InvalidDataException($"会话载荷超过 {maximumLength} 字节上限。");
    }

    private static void ValidateFrameLength(int length)
    {
        if (length is < 0 or > MaximumTcpFrameLength)
            throw new InvalidDataException($"TCP 帧长度 {length} 超过允许范围 0 到 {MaximumTcpFrameLength}。");
    }
}
