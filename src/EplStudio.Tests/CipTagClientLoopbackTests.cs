using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class CipTagClientLoopbackTests
{
    [Fact]
    public async Task ReadsBoolAndInt16FromLoopbackExplicitMessageServer()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task server = ServeReadRequestsAsync(listener, 2, cipRequest =>
        {
            Assert.Equal(0x4C, cipRequest[0]);
            string requestText = Encoding.ASCII.GetString(cipRequest);
            if (requestText.Contains("Run", StringComparison.Ordinal))
                return new byte[] { 0xCC, 0, 0, 0, 0xC1, 0, 1 };
            if (requestText.Contains("Counter", StringComparison.Ordinal))
                return new byte[] { 0xCC, 0, 0, 0, 0xC3, 0, 0x34, 0x12 };
            throw new InvalidDataException("Unexpected tag read request.");
        });

        using (var client = new CipTagClient(new IPEndPoint(IPAddress.Loopback, port)))
        {
            Assert.True(client.ReadBoolTag("Run"));
            Assert.Equal(0x1234, client.ReadInt16Tag("Counter"));
        }

        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ExplainsEncapsulationStatusWhenServerRejectsTagRead()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task server = ServeReadRequestsAsync(listener, 1, _ => throw new InvalidOperationException(), responseStatus: 1);

        using (var client = new CipTagClient(new IPEndPoint(IPAddress.Loopback, port)))
        {
            CipTransportException error = Assert.Throws<CipTransportException>(() => client.ReadBoolTag("Run"));
            Assert.Contains("无效或不支持的封装命令", error.Message, StringComparison.Ordinal);
        }

        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task ServeReadRequestsAsync(
        TcpListener listener,
        int readCount,
        Func<byte[], byte[]> createCipResponse,
        uint responseStatus = 0)
    {
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        NetworkStream stream = peer.GetStream();
        byte[] registerHeader = await ReadExactlyAsync(stream, 24);
        Assert.Equal(0x0065, BinaryPrimitives.ReadUInt16LittleEndian(registerHeader));
        ushort registerLength = BinaryPrimitives.ReadUInt16LittleEndian(registerHeader.AsSpan(2, 2));
        _ = await ReadExactlyAsync(stream, registerLength);
        const uint sessionHandle = 0x12345678;
        await stream.WriteAsync(CreateEncapsulationResponse(registerHeader, 0x0065, sessionHandle, 0,
            new byte[] { 0x01, 0x00, 0x00, 0x00 }));

        for (int i = 0; i < readCount; i++)
        {
            byte[] requestHeader = await ReadExactlyAsync(stream, 24);
            Assert.Equal(0x006F, BinaryPrimitives.ReadUInt16LittleEndian(requestHeader));
            Assert.Equal(sessionHandle, BinaryPrimitives.ReadUInt32LittleEndian(requestHeader.AsSpan(4, 4)));
            ushort requestLength = BinaryPrimitives.ReadUInt16LittleEndian(requestHeader.AsSpan(2, 2));
            byte[] requestPayload = await ReadExactlyAsync(stream, requestLength);

            byte[] responsePayload = Array.Empty<byte>();
            if (responseStatus == 0)
            {
                Assert.True(requestPayload.Length >= 16);
                ushort unconnectedSendLength = BinaryPrimitives.ReadUInt16LittleEndian(requestPayload.AsSpan(14, 2));
                byte[] unconnectedSend = requestPayload.AsSpan(16, unconnectedSendLength).ToArray();
                byte[] cipRequest = ExtractUnconnectedSend(unconnectedSend);
                responsePayload = CreateCpfResponse(createCipResponse(cipRequest));
            }

            await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, 0x006F, sessionHandle,
                responseStatus, responsePayload));
        }
    }

    private static byte[] ExtractUnconnectedSend(byte[] request)
    {
        Assert.True(request.Length >= 14);
        Assert.Equal(new byte[] { 0x52, 0x02, 0x20, 0x06, 0x24, 0x01, 0x0A, 0xF0 }, request[..8]);
        ushort cipLength = BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(8, 2));
        Assert.Equal(new byte[] { 0x01, 0x00, 0x01, 0x00 }, request[^4..]);
        Assert.Equal(request.Length - 14, cipLength);
        return request.AsSpan(10, cipLength).ToArray();
    }

    private static byte[] CreateCpfResponse(byte[] cipResponse)
    {
        var payload = new byte[16 + cipResponse.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(6, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(8, 2), 0x0000);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(10, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(12, 2), 0x00B2);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(14, 2), checked((ushort)cipResponse.Length));
        cipResponse.CopyTo(payload, 16);
        return payload;
    }

    private static byte[] CreateEncapsulationResponse(
        byte[] requestHeader,
        ushort command,
        uint sessionHandle,
        uint status,
        byte[] payload)
    {
        var response = new byte[24 + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(0, 2), command);
        BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(2, 2), checked((ushort)payload.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(4, 4), sessionHandle);
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(8, 4), status);
        requestHeader.AsSpan(12, 8).CopyTo(response.AsSpan(12, 8));
        payload.CopyTo(response, 24);
        return response;
    }

    private static async Task<byte[]> ReadExactlyAsync(Stream stream, int length)
    {
        var buffer = new byte[length];
        int offset = 0;
        while (offset < length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, length - offset));
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }
        return buffer;
    }
}
