using ModbusTcpLoopback;
using Xunit;

namespace EplStudio.Tests;

public sealed class ModbusTcpLoopbackTests
{
    [Fact]
    public void RequestRoundTrip_PreservesBigEndianFields()
    {
        byte[] adu = ModbusProtocolRules.BuildReadRequest(0x1234, 7, 2, 3);

        Assert.Equal(new byte[] { 0x12, 0x34, 0, 0, 0, 6, 7, 3, 0, 2, 0, 3 }, adu);
        ModbusRequest request = ModbusProtocolRules.ParseRequest(adu);
        Assert.Equal(0x1234, request.TransactionId);
        Assert.Equal(7, request.UnitId);
        Assert.Equal(2, request.StartAddress);
        Assert.Equal(3, request.Quantity);
    }

    [Fact]
    public void ResponseRoundTrip_HandlesValuesAndExceptions()
    {
        byte[] normal = ModbusProtocolRules.BuildReadResponse(9, 1, [101, 202]);
        ModbusResponse parsed = ModbusProtocolRules.ParseResponse(normal);
        Assert.False(parsed.IsException);
        Assert.Equal(new ushort[] { 101, 202 }, parsed.Registers);

        byte[] exception = ModbusProtocolRules.BuildExceptionResponse(
            9, 1, ModbusProtocolRules.ReadHoldingRegisters, ModbusProtocolRules.IllegalDataAddress);
        ModbusResponse parsedException = ModbusProtocolRules.ParseResponse(exception);
        Assert.True(parsedException.IsException);
        Assert.Equal(ModbusProtocolRules.IllegalDataAddress, parsedException.ExceptionCode);
    }

    [Theory]
    [InlineData(0x03, 0, 1, 0)]
    [InlineData(0x06, 0, 1, 1)]
    [InlineData(0x03, 7, 3, 2)]
    [InlineData(0x03, 0, 0, 3)]
    [InlineData(0x03, 0, 126, 3)]
    public void ValidateRead_MapsIllegalRequestsToExceptionCodes(
        byte function, ushort start, ushort quantity, byte expected)
    {
        var request = new ModbusRequest(1, 1, function, start, quantity);

        Assert.Equal(expected, ModbusProtocolRules.ValidateRead(request));
    }

    [Fact]
    public void ParseRequest_RejectsUnexpectedProtocolOrLength()
    {
        byte[] badProtocol = ModbusProtocolRules.BuildReadRequest(1, 1, 0, 1);
        badProtocol[3] = 1;
        Assert.Throws<InvalidDataException>(() => ModbusProtocolRules.ParseRequest(badProtocol));

        byte[] badLength = ModbusProtocolRules.BuildReadRequest(1, 1, 0, 1);
        badLength[5] = 7;
        Assert.Throws<InvalidDataException>(() => ModbusProtocolRules.ParseRequest(badLength));
    }

    [Fact]
    public async Task LoopbackClient_SucceedsAndReportsExceptionsAndTimeout()
    {
        using var server = new ModbusLoopbackServer();
        server.Start();
        try
        {
            ModbusResponse ok = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                server.Port, 1, 1, 0, 3, TimeSpan.FromSeconds(2));
            Assert.False(ok.IsException);
            Assert.Equal(new ushort[] { 101, 202, 303 }, ok.Registers);

            ModbusResponse badAddress = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                server.Port, 2, 1, 7, 3, TimeSpan.FromSeconds(2));
            Assert.Equal(ModbusProtocolRules.IllegalDataAddress, badAddress.ExceptionCode);

            ModbusResponse badFunction = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                server.Port, 3, 1, 0, 1, TimeSpan.FromSeconds(2), overrideFunction: 0x06);
            Assert.Equal(ModbusProtocolRules.IllegalFunction, badFunction.ExceptionCode);

            server.DropNextResponse = true;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                ModbusLoopbackClient.ReadHoldingRegistersAsync(
                    server.Port, 4, 1, 0, 1, TimeSpan.FromMilliseconds(200)));
        }
        finally
        {
            await server.StopAsync();
        }
    }
}
