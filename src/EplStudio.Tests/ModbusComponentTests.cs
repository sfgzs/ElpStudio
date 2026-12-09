using System.Net;
using System.Net.Sockets;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class ModbusComponentTests
{
    [Fact]
    public void ConfigurationAndWriteSafetyAreValidatedBeforeNetworkAccess()
    {
        using var component = new ModbusComponent();

        Assert.Equal("Client", component.ConnectionMode);
        Assert.Equal("TCP", component.TransportType);
        Assert.Equal(502, component.Port);
        Assert.Equal((byte)1, component.UnitId);
        Assert.False(component.AllowWrites);
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Port = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => component.UnitId = 248);
        Assert.Throws<ArgumentException>(() => component.TransportType = "ASCII");
        Assert.Throws<ArgumentOutOfRangeException>(() => component.ReadHoldingRegisters(0, 126));
        Assert.Throws<InvalidOperationException>(() => component.WriteSingleRegister(0, 123));

        component.AllowWrites = true;
        Assert.Throws<InvalidOperationException>(() => component.WriteSingleRegister(0, 123));
    }

    [Theory]
    [InlineData("TCP")]
    [InlineData("UDP")]
    public void MasterAndServerExchangeAllFourDataAreas(string transport)
    {
        int port = GetAvailablePort(transport);
        using var server = new ModbusComponent
        {
            ConnectionMode = "Server",
            TransportType = transport,
            RemoteAddress = "127.0.0.1",
            Port = port,
            UnitId = 7,
        };
        server.SetCoil(0, true);
        server.SetDiscreteInput(1, true);
        server.SetHoldingRegister(2, 1234);
        server.SetInputRegister(3, 5678);

        using var client = new ModbusComponent
        {
            TransportType = transport,
            RemoteAddress = "127.0.0.1",
            Port = port,
            UnitId = 7,
            TimeoutMs = 1000,
        };

        server.Open();
        client.Open();
        Assert.True(server.IsOpen);
        Assert.True(client.IsOpen);
        Assert.True(client.ReadCoil(0));
        Assert.True(client.ReadDiscreteInput(1));
        Assert.Equal((ushort)1234, client.ReadHoldingRegister(2));
        Assert.Equal((ushort)5678, client.ReadInputRegister(3));

        client.AllowWrites = true;
        client.WriteSingleRegister(2, 4321);
        client.WriteSingleCoil(0, false);
        client.WriteMultipleRegisters(4, "11, 12, 13");
        client.WriteMultipleCoils(2, "1, 0, true");
        Assert.Equal((ushort)4321, server.GetHoldingRegister(2));
        Assert.Equal((ushort)11, server.GetHoldingRegister(4));
        Assert.Equal((ushort)12, server.GetHoldingRegister(5));
        Assert.Equal((ushort)13, server.GetHoldingRegister(6));
        Assert.False(server.GetCoil(0));
        Assert.True(server.GetCoil(2));
        Assert.False(server.GetCoil(3));
        Assert.True(server.GetCoil(4));

        client.Close();
        server.Close();
        Assert.False(client.IsOpen);
        Assert.False(server.IsOpen);
    }

    [Fact]
    public void ServerConfigurationAndDataMapWorkWithoutOpeningHardware()
    {
        using var component = new ModbusComponent
        {
            ConnectionMode = "Server",
            TransportType = "RTU",
            SerialPortName = "COM10",
            BaudRate = 19200,
            DataBits = 8,
            Parity = "Even",
            StopBits = "Two",
        };

        component.SetHoldingRegister(10, 55);
        component.SetInputRegister(11, 77);
        component.SetCoil(12, true);
        component.SetDiscreteInput(13, true);

        Assert.Equal((ushort)55, component.GetHoldingRegister(10));
        Assert.Equal((ushort)77, component.GetInputRegister(11));
        Assert.True(component.GetCoil(12));
        Assert.True(component.GetDiscreteInput(13));
    }

    private static int GetAvailablePort(string transport)
    {
        if (transport == "TCP")
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        using var udpClient = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udpClient.Client.LocalEndPoint!).Port;
    }
}
