using NetworkDebugWorkbench;
using Xunit;

namespace EplStudio.Tests;

public sealed class NetworkDebugWorkbenchTests
{
    [Fact]
    public void EncodePayload_HandlesUtf8TextAndHexSeparators()
    {
        Assert.Equal("EPL → C#"u8.ToArray(), NetworkProtocolRules.EncodePayload("EPL → C#", "TEXT"));
        Assert.Equal(new byte[] { 0x01, 0xAB, 0x0F },
            NetworkProtocolRules.EncodePayload("01:ab-0f", "HEX"));
        Assert.Equal(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF },
            NetworkProtocolRules.EncodePayload("DE AD BE EF", "HEX"));
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("GG")]
    [InlineData("0x12")]
    public void EncodePayload_RejectsMalformedHex(string payload)
    {
        Assert.Throws<FormatException>(() => NetworkProtocolRules.EncodePayload(payload, "HEX"));
    }

    [Fact]
    public void FormatBytes_UsesSpaceSeparatedUppercaseHex()
    {
        Assert.Equal("(空)", NetworkProtocolRules.FormatBytes([]));
        Assert.Equal("01 AB 0F", NetworkProtocolRules.FormatBytes([0x01, 0xAB, 0x0F]));
    }

    [Fact]
    public void FrameHeader_RoundTripsBigEndianLength()
    {
        byte[] header = NetworkProtocolRules.BuildFrameHeader(258);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x01, 0x02 }, header);
        Assert.Equal(258, NetworkProtocolRules.ParseFrameLength(header));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65_537)]
    public void ParseFrameLength_RejectsOutOfRange(int length)
    {
        byte[] header = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, length);

        Assert.Throws<InvalidDataException>(() => NetworkProtocolRules.ParseFrameLength(header));
    }

    [Fact]
    public void ValidateSession_AcceptsLoopbackAndRejectsUnsafeTargets()
    {
        NetworkProtocolRules.ValidateSession("TCP", "127.0.0.1", 19095, 3000, "TEXT", "hello");
        NetworkProtocolRules.ValidateSession("UDP", "127.0.0.1", 19095, 3000, "HEX", "01AB");

        Assert.Throws<InvalidDataException>(() =>
            NetworkProtocolRules.ValidateSession("TCP", "localhost", 19095, 3000, "TEXT", "x"));
        Assert.Throws<InvalidDataException>(() =>
            NetworkProtocolRules.ValidateSession("TCP", "::1", 19095, 3000, "TEXT", "x"));
        Assert.Throws<InvalidDataException>(() =>
            NetworkProtocolRules.ValidateSession("TCP", "127.0.0.1", 0, 3000, "TEXT", "x"));
        Assert.Throws<InvalidDataException>(() =>
            NetworkProtocolRules.ValidateSession("TCP", "127.0.0.1", 19095, 50, "TEXT", "x"));
        Assert.Throws<InvalidDataException>(() =>
            NetworkProtocolRules.ValidateSession("TCP", "127.0.0.1", 19095, 3000, "RAW", "x"));
    }
}
