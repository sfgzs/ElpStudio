#nullable enable annotations
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace ModbusTcpLoopback;

public static class ModbusLoopbackClient
{
    public static async Task<ModbusResponse> ReadHoldingRegistersAsync(
        int port,
        ushort transactionId,
        byte unitId,
        ushort startAddress,
        ushort quantity,
        TimeSpan timeout,
        byte? overrideFunction = null,
        CancellationToken cancellationToken = default)
    {
        using var client = new TcpClient();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        await client.ConnectAsync(IPAddress.Loopback, port, timeoutSource.Token);
        await using NetworkStream stream = client.GetStream();

        byte[] request = ModbusProtocolRules.BuildReadRequest(transactionId, unitId, startAddress, quantity);
        if (overrideFunction.HasValue)
            request[7] = overrideFunction.Value;
        await stream.WriteAsync(request, timeoutSource.Token);

        byte[] header = await ModbusStreamIO.ReadExactAsync(stream, 7, timeoutSource.Token);
        ushort length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
        byte[] rest = await ModbusStreamIO.ReadExactAsync(stream, length - 1, timeoutSource.Token);
        return ModbusProtocolRules.ParseResponse(header.Concat(rest).ToArray());
    }
}
