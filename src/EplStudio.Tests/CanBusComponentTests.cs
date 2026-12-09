using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class CanBusComponentTests
{
    [Theory]
    [InlineData("PCAN_USBBUS1")]
    [InlineData("pcAN_pciBUS8")]
    [InlineData("PCAN_LANBUS32")]
    public void Channel_AcceptsSupportedPcanIdentifiers(string channel)
    {
        using var component = new CanBusComponent { Channel = channel };

        Assert.Equal(channel.ToUpperInvariant(), component.Channel);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(125)]
    [InlineData(500)]
    [InlineData(1000)]
    public void Bitrate_AcceptsSupportedClassicalCanRates(int bitrate)
    {
        using var component = new CanBusComponent { BitrateKbps = bitrate };

        Assert.Equal(bitrate, component.BitrateKbps);
    }

    [Fact]
    public void SendFrame_RejectsStandardIdsOutsideElevenBitRangeBeforeOpeningHardware()
    {
        using var component = new CanBusComponent { AllowTransmit = true };

        Assert.Throws<ArgumentOutOfRangeException>(() => component.SendFrame(0x800, "00"));
    }

    [Fact]
    public void SendFrame_RejectsPayloadLongerThanEightBytesBeforeOpeningHardware()
    {
        using var component = new CanBusComponent { AllowTransmit = true };

        Assert.Throws<ArgumentOutOfRangeException>(() => component.SendFrame(0x123, "00 01 02 03 04 05 06 07 08"));
    }

    [Fact]
    public void SendFrame_RejectsOddLengthHexBeforeOpeningHardware()
    {
        using var component = new CanBusComponent { AllowTransmit = true };

        Assert.Throws<FormatException>(() => component.SendFrame(0x123, "ABC"));
    }

    [Fact]
    public void SendFrame_RequiresExplicitTransmitPermissionBeforeOpeningHardware()
    {
        using var component = new CanBusComponent();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => component.SendFrame(0x123, "01 02"));

        Assert.Contains("默认关闭", exception.Message);
        component.AllowTransmit = true;
        InvalidOperationException closedChannel = Assert.Throws<InvalidOperationException>(() => component.SendFrame(0x123, "01 02"));
        Assert.Contains("尚未打开", closedChannel.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120001)]
    public void ReadTimeout_RejectsValuesOutsideSupportedRange(int timeout)
    {
        using var component = new CanBusComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => component.ReadTimeoutMs = timeout);
    }

    [Fact]
    public void Channel_RejectsUnsupportedPcanIdentifier()
    {
        using var component = new CanBusComponent();

        Assert.Throws<ArgumentException>(() => component.Channel = "invalid");
    }
}
