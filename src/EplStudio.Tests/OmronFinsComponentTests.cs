using System.Net;
using System.Net.Sockets;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class OmronFinsComponentTests
{
    [Fact]
    public async Task UdpLoopback_ReadWords_ReturnsValuesFromSimulator()
    {
        using var server = new UdpClient(AddressFamily.InterNetwork);
        server.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        server.Client.Bind(new IPEndPoint(IPAddress.Loopback, 9600));

        Task<byte[]> receiveTask = Task.Run(async () =>
        {
            UdpReceiveResult result = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(result.Buffer.Length >= 18);
            var response = new byte[18];
            response[0] = 0xC1;
            response[10] = 0x01;
            response[11] = 0x01;
            response[12] = 0;
            response[13] = 0;
            response[14] = 0x12;
            response[15] = 0x34;
            response[16] = 0xAB;
            response[17] = 0xCD;
            await server.SendAsync(response, response.Length, result.RemoteEndPoint);
            return result.Buffer;
        });

        using var component = new OmronFinsUdpComponent
        {
            RemoteAddress = "127.0.0.1",
            RemotePort = 9600,
            TimeoutMs = 2000,
        };
        component.Connect();

        ushort[] words = component.ReadWords("DM100", 2);

        Assert.Equal(new ushort[] { 0x1234, 0xABCD }, words);
        Assert.True((await receiveTask).Length >= 18);
    }

    [Fact]
    public async Task UdpWriteWords_WaitsForAndValidatesDeviceAcknowledgment()
    {
        using var server = new UdpClient(AddressFamily.InterNetwork);
        server.Client.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)server.Client.LocalEndPoint!).Port;
        Task<byte[]> receiveTask = Task.Run(async () =>
        {
            UdpReceiveResult request = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(0x01, request.Buffer[10]);
            Assert.Equal(0x02, request.Buffer[11]);
            Assert.Equal(new byte[] { 0x00, 0x01 }, request.Buffer[16..18]);
            Assert.Equal(new byte[] { 0x12, 0x34 }, request.Buffer[18..]);
            var response = new byte[14];
            response[0] = 0xC1;
            response[10] = 0x01;
            response[11] = 0x02;
            await server.SendAsync(response, response.Length, request.RemoteEndPoint);
            return request.Buffer;
        });
        using var component = new OmronFinsUdpComponent
        {
            RemoteAddress = "127.0.0.1",
            RemotePort = port,
            TimeoutMs = 2000,
            AllowWrites = true,
        };
        component.Connect();

        component.WriteWords("DM100", new ushort[] { 0x1234 });

        Assert.Equal(0x34, (await receiveTask)[^1]);
    }

    [Fact]
    public async Task TcpLoopback_UsesHandshakeAndValidatesReadWriteFrames()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task serverTask = Task.Run(async () =>
        {
            using TcpClient peer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(3));
            NetworkStream stream = peer.GetStream();
            (byte[] handshakeHeader, byte[] handshakeData) = await ReadTcpFrameAsync(stream);
            Assert.Equal(0, ReadInt32(handshakeHeader, 8));
            Assert.Equal(new byte[] { 0, 0, 0, 1 }, handshakeData);
            await WriteTcpFrameAsync(stream, 0, new byte[8]);

            (byte[] readHeader, byte[] readRequest) = await ReadTcpFrameAsync(stream);
            Assert.Equal(2, ReadInt32(readHeader, 8));
            Assert.Equal(0x01, readRequest[10]);
            Assert.Equal(0x01, readRequest[11]);
            byte[] readResponse = CreateFinsResponse(0x01, 0x01, 0x12, 0x34);
            await WriteTcpFrameAsync(stream, 2, readResponse);

            (byte[] writeHeader, byte[] writeRequest) = await ReadTcpFrameAsync(stream);
            Assert.Equal(2, ReadInt32(writeHeader, 8));
            Assert.Equal(0x01, writeRequest[10]);
            Assert.Equal(0x02, writeRequest[11]);
            Assert.Equal(new byte[] { 0x00, 0x01 }, writeRequest[16..18]);
            Assert.Equal(new byte[] { 0x12, 0x34 }, writeRequest[18..]);
            await WriteTcpFrameAsync(stream, 2, CreateFinsResponse(0x01, 0x02));

            (byte[] verifyHeader, byte[] verifyRequest) = await ReadTcpFrameAsync(stream);
            Assert.Equal(2, ReadInt32(verifyHeader, 8));
            Assert.Equal(0x01, verifyRequest[10]);
            Assert.Equal(0x01, verifyRequest[11]);
            await WriteTcpFrameAsync(stream, 2, CreateFinsResponse(0x01, 0x01, 0x12, 0x34));
        });

        using var component = new OmronFinsTcpComponent
        {
            RemoteAddress = "127.0.0.1",
            RemotePort = port,
            TimeoutMs = 2000,
            AllowWrites = true,
        };
        try
        {
            component.Connect();
            Assert.Equal(new ushort[] { 0x1234 }, component.ReadWords("DM100", 1));
            component.WriteWords("DM100", new ushort[] { 0x1234 });
            component.AllowWrites = false;
            Assert.Equal(new ushort[] { 0x1234 }, component.ReadWords("DM100", 1));
            await serverTask.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void UdpComponentRejectsBeforeConnectAndDefaultsWritesOff()
    {
        using var component = new OmronFinsUdpComponent();

        Assert.False(component.IsConnected);
        Assert.False(component.AllowWrites);
        Assert.Throws<InvalidOperationException>(() => component.ReadWords("DM100", 1));
        Assert.Throws<InvalidOperationException>(() => component.ReadBoolean("DM100"));
        Assert.Throws<InvalidOperationException>(() => component.ReadInt32("DM100"));
        Assert.Throws<InvalidOperationException>(() => component.WriteWords("DM100", new ushort[] { 1 }));
        Assert.Throws<InvalidOperationException>(() => component.WriteInt32("DM100", 1));
        component.RemoteAddress = "not-an-ip";
        Assert.Throws<ArgumentException>(() => component.Connect());
    }

    private static async Task<(byte[] Header, byte[] Data)> ReadTcpFrameAsync(NetworkStream stream)
    {
        byte[] header = new byte[16];
        await ReadExactAsync(stream, header);
        int length = ReadInt32(header, 4);
        var data = new byte[length];
        await ReadExactAsync(stream, data);
        return (header, data);
    }

    private static async Task ReadExactAsync(NetworkStream stream, byte[] buffer)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset));
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }
    }

    private static Task WriteTcpFrameAsync(NetworkStream stream, int command, byte[] data)
    {
        var frame = new byte[16 + data.Length];
        frame[0] = 0x46;
        frame[1] = 0x49;
        frame[2] = 0x4E;
        frame[3] = 0x53;
        WriteInt32(frame, 4, data.Length);
        WriteInt32(frame, 8, command);
        data.CopyTo(frame, 16);
        return stream.WriteAsync(frame).AsTask();
    }

    private static byte[] CreateFinsResponse(byte mrc, byte src, params byte[] data)
    {
        var response = new byte[14 + data.Length];
        response[0] = 0xC0;
        response[10] = mrc;
        response[11] = src;
        data.CopyTo(response, 14);
        return response;
    }

    private static int ReadInt32(byte[] buffer, int offset) =>
        (buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    [Fact]
    public void TcpComponentRejectsBeforeConnectAndDefaultsWritesOff()
    {
        using var component = new OmronFinsTcpComponent();

        Assert.False(component.IsConnected);
        Assert.False(component.AllowWrites);
        Assert.Throws<InvalidOperationException>(() => component.ReadWords("DM100", 1));
        Assert.Throws<InvalidOperationException>(() => component.ReadBoolean("DM100"));
        Assert.Throws<InvalidOperationException>(() => component.ReadInt32("DM100"));
        Assert.Throws<InvalidOperationException>(() => component.WriteWords("DM100", new ushort[] { 1 }));
        Assert.Throws<InvalidOperationException>(() => component.WriteInt32("DM100", 1));
    }
}
