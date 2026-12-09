using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class CipTagClientTests
{
    [Fact]
    public async Task WritesAreDisabledUntilExplicitlyEnabled()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        Task server = Task.Run(async () =>
        {
            using TcpClient peer = await listener.AcceptTcpClientAsync();
            NetworkStream stream = peer.GetStream();
            byte[] requestHeader = await ReadExactlyAsync(stream, 24);
            ushort requestLength = BinaryPrimitives.ReadUInt16LittleEndian(requestHeader.AsSpan(2, 2));
            _ = await ReadExactlyAsync(stream, requestLength);

            byte[] response = new byte[28];
            BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(0, 2), 0x0065);
            BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(2, 2), 4);
            BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(4, 4), 0x12345678);
            BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(24, 2), 1);
            await stream.WriteAsync(response);
        });

        using var client = new CipTagClient(new IPEndPoint(IPAddress.Loopback, port));

        Assert.False(client.AllowWrites);
        Assert.Throws<InvalidOperationException>(() => client.WriteBoolTag("TestTag", true));
        Assert.Throws<InvalidOperationException>(() => client.WriteByteTag("TestTag", 1));
        Assert.Throws<InvalidOperationException>(() => client.WriteStringTag("TestTag", "blocked"));
        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(60001)]
    public void ConstructorRejectsTimeoutsOutsideSupportedRange(int timeoutMs)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CipTagClient(new IPEndPoint(IPAddress.Loopback, 44818), timeoutMs));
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
