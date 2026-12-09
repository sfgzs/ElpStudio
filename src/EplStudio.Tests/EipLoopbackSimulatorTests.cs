using System.Net;
using EplStudio.Runtime.Communication;
using EplStudio.Tests.TestDoubles;
using Xunit;

namespace EplStudio.Tests;

public sealed class EipLoopbackSimulatorTests
{
    [Fact]
    public void RuntimeClientReadsWritesAndVerifiesLoopbackTag()
    {
        using var simulator = new EipLoopbackSimulator(0);
        using var client = new CipTagComponent
        {
            RemoteAddress = simulator.LocalEndpoint.Address.ToString(),
            Port = simulator.LocalEndpoint.Port,
        };

        Assert.Equal(IPAddress.Loopback, simulator.LocalEndpoint.Address);
        client.Connect();
        Assert.Equal((short)42, client.ReadInt16Tag("A"));
        Assert.Equal((short)42, simulator.ReadInt16Tag("A"));
        Assert.Throws<InvalidOperationException>(() => client.WriteInt16Tag("A", 123));

        client.AllowWrites = true;
        client.WriteInt16Tag("A", 123);

        Assert.Equal((short)123, client.ReadInt16Tag("A"));
        Assert.Equal((short)123, simulator.ReadInt16Tag("A"));

        client.Port = 44819;
        Assert.False(client.AllowWrites);
        Assert.Throws<InvalidOperationException>(() => client.EnableLoopbackSimulatorWrites());
        client.Disconnect();
    }

    [Fact]
    public void BoolWriteAdaptsToIntTagTypeAndReadsBackTrueAndFalse()
    {
        using var simulator = new EipLoopbackSimulator(0);
        using var client = new CipTagClient(simulator.LocalEndpoint) { AllowWrites = true };

        client.WriteBoolTag("A", true);

        Assert.Equal((short)1, client.ReadInt16Tag("A"));
        Assert.True(client.ReadBoolTag("A"));
        Assert.Equal((short)1, simulator.ReadInt16Tag("A"));

        client.WriteBoolTag("A", false);

        Assert.Equal((short)0, client.ReadInt16Tag("A"));
        Assert.False(client.ReadBoolTag("A"));
        Assert.Equal((short)0, simulator.ReadInt16Tag("A"));
    }

    [Fact]
    public void TeachingSimulatorTargetDoesNotFailWithDefaultWritesDisabledError()
    {
        using var client = new CipTagComponent { RemoteAddress = "127.0.0.1", Port = 44818 };

        Exception? error = Record.Exception(() => client.WriteInt16Tag(string.Empty, 1));

        Assert.NotNull(error);
        Assert.DoesNotContain("写入操作默认已禁用", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LoopbackWriteEnableRejectsOtherPortsAndRemoteAddresses()
    {
        using var wrongPort = new CipTagComponent { RemoteAddress = "127.0.0.1", Port = 44819 };
        using var remote = new CipTagComponent { RemoteAddress = "192.0.2.1", Port = 44818 };

        Assert.Throws<InvalidOperationException>(() => wrongPort.EnableLoopbackSimulatorWrites());
        Assert.Throws<InvalidOperationException>(() => remote.EnableLoopbackSimulatorWrites());
        Assert.False(wrongPort.AllowWrites);
        Assert.False(remote.AllowWrites);
    }

    [Fact]
    public void SimulatorSupportsTypedAndRawSampleTags()
    {
        using var simulator = new EipLoopbackSimulator(0);
        using var client = new CipTagClient(simulator.LocalEndpoint);

        Assert.True(client.ReadBoolTag("Run"));
        Assert.Equal((sbyte)7, client.ReadSInt8Tag("SIntValue"));
        Assert.Equal(123456, client.ReadInt32Tag("Total"));
        Assert.Equal(12.5f, client.ReadSingleTag("Temperature"));

        Assert.Equal((short)2, client.ReadInt16Tag("SampleArray[1]"));
        Assert.Equal((short)321, client.ReadInt16Tag("Program:MainProgram.Counter"));
        Assert.Equal((short)22, client.ReadInt16Tag("C[0,1]"));
        CipTagClient.TagValue value = client.ReadTag("SampleArray", 3);
        Assert.Equal(CipTagClient.IntType, value.Type);
        Assert.Equal(new byte[] { 1, 0, 2, 0, 3, 0 }, value.Data);
    }
}
