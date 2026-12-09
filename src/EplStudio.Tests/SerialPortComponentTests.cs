using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class SerialPortComponentTests
{
    [Fact]
    public void Open_RejectsInvalidSettingsBeforeOpeningAnyDevice()
    {
        using var serialPort = new SerialPortComponent { PortName = " ", BaudRate = 9600 };

        ArgumentException exception = Assert.Throws<ArgumentException>(serialPort.Open);

        Assert.Contains("串口名称不能为空", exception.Message, StringComparison.Ordinal);
        Assert.False(serialPort.IsOpen);
    }

    [Fact]
    public void Open_RejectsUnsupportedBaudRateAndRtsHandshakeConflict()
    {
        using var unsupportedBaudRate = new SerialPortComponent { BaudRate = 0 };
        using var rtsConflict = new SerialPortComponent
        {
            Handshake = "RequestToSend",
            RtsEnable = true,
        };

        Assert.Throws<ArgumentOutOfRangeException>(unsupportedBaudRate.Open);
        ArgumentException exception = Assert.Throws<ArgumentException>(rtsConflict.Open);
        Assert.Contains("不能同时手动启用 RTS", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SendHex_RejectsMalformedBytesBeforeCheckingPortState()
    {
        using var serialPort = new SerialPortComponent();

        Assert.Throws<FormatException>(() => serialPort.SendHex("0"));
        Assert.Throws<FormatException>(() => serialPort.SendHex("GG"));
        Assert.Throws<FormatException>(() => serialPort.SendHex("   "));
    }

    [Fact]
    public void ReadAndWriteMethods_ExplicitlyRequireAnOpenPort()
    {
        using var serialPort = new SerialPortComponent();

        Assert.False(serialPort.IsOpen);
        Assert.Throws<InvalidOperationException>(() => serialPort.WriteLine("hello"));
        Assert.Throws<InvalidOperationException>(() => serialPort.ReadExistingText());
        Assert.Throws<InvalidOperationException>(() => serialPort.ReceiveHex());
        Assert.Throws<InvalidOperationException>(() => _ = serialPort.BytesToRead);
    }

    [Fact]
    public void CloseAndDispose_AreSafeToCallMoreThanOnce()
    {
        var serialPort = new SerialPortComponent();

        serialPort.Close();
        serialPort.Dispose();
        serialPort.Dispose();

        Assert.False(serialPort.IsOpen);
        Assert.Throws<ObjectDisposedException>(serialPort.Open);
    }
}
