using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class CipTagTypedIoTests
{
    [Fact]
    public async Task ReadsAndWritesSupportedScalarTypesAndUnregistersSession()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        byte[] sintValue = { unchecked((byte)-12) };
        byte[] intValue = { 0x2E, 0xFB };
        byte[] dintValue = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(dintValue, -123456789);
        byte[] realValue = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(realValue, BitConverter.SingleToInt32Bits(12.5f));
        byte[] boolValue = { 1 };
        byte[] longValue = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(longValue, long.MinValue + 17);
        byte[] stringBeforeWrite = CreateLogixStringBuffer("héllo", 24);
        byte[] stringAfterWrite = CreateLogixStringBuffer("测A", 24);
        byte[] emptyStringBeforeWrite = CreateLogixStringBuffer("x", 4);
        byte[] emptyStringAfterWrite = CreateLogixStringBuffer(string.Empty, 4);
        byte[] nativeStringBeforeWrite = CreateCipStringBuffer("hello");
        byte[] nativeStringAfterWrite = CreateCipStringBuffer("bye");
        byte[] stringBytes = Encoding.UTF8.GetBytes("测A");
        var expectedRequests = new Queue<(byte[] Request, byte[] Response)>(new[]
        {
            (CreateWrite("DemoSInt", CipTagClient.SintType, sintValue), CreateWriteResponse()),
            (CreateWrite("DemoInt", CipTagClient.IntType, intValue), CreateWriteResponse()),
            (CreateWrite("DemoDInt", CipTagClient.DintType, dintValue), CreateWriteResponse()),
            (CreateWrite("DemoReal", CipTagClient.RealType, realValue), CreateWriteResponse()),
            (CreateRead("DemoBool"), CreateReadResponse(CipTagClient.BoolType, new byte[] { 0 })),
            (CreateWrite("DemoBool", CipTagClient.BoolType, boolValue), CreateWriteResponse()),
            (CreateWrite("DemoWords", CipTagClient.IntType, new byte[] { 1, 0, 2, 0, 3, 0 }, 3), CreateWriteResponse()),
            (CreateWritePath(CreateSymbolSegment("SampleArray"), CreateArrayIndexSegment(1), CipTagClient.IntType, new byte[] { 9, 0 }), CreateWriteResponse()),
            (CreateRead("DemoSInt"), CreateReadResponse(CipTagClient.SintType, sintValue)),
            (CreateRead("DemoInt"), CreateReadResponse(CipTagClient.IntType, intValue)),
            (CreateRead("DemoDInt"), CreateReadResponse(CipTagClient.DintType, dintValue)),
            (CreateRead("DemoReal"), CreateReadResponse(CipTagClient.RealType, realValue)),
            (CreateRead("DemoBool"), CreateReadResponse(CipTagClient.BoolType, boolValue)),
            (CreateRead("SampleWords", 3), CreateReadResponse(CipTagClient.IntType, new byte[] { 1, 0, 2, 0, 3, 0 })),
            (CreateRead("A"), CreateReadResponse(CipTagClient.IntType, new byte[] { 42, 0 })),
            (CreateWrite("A", CipTagClient.IntType, new byte[] { 123, 0 }), CreateWriteResponse()),
            (CreateRead("A"), CreateReadResponse(CipTagClient.IntType, new byte[] { 123, 0 })),
            (CreateReadPath(CreateSymbolSegment("SampleArray"), CreateArrayIndexSegment(1)), CreateReadResponse(CipTagClient.IntType, new byte[] { 2, 0 })),
            (CreateReadPath(CreateSymbolSegment("Program:MainProgram"), CreateSymbolSegment("Counter")), CreateReadResponse(CipTagClient.IntType, new byte[] { 65, 1 })),
            (CreateReadPath(CreateSymbolSegment("C"), CreateArrayIndexSegment(0), CreateArrayIndexSegment(1)), CreateReadResponse(CipTagClient.IntType, new byte[] { 22, 0 })),
            (CreateReadPath(CreateSymbolSegment("WideArray"), CreateArrayIndexSegment(300)), CreateReadResponse(CipTagClient.IntType, new byte[] { 44, 1 })),
            (CreateReadPath(CreateSymbolSegment("LargeArray"), CreateArrayIndexSegment(70000)), CreateReadResponse(CipTagClient.IntType, new byte[] { 112, 17 })),
            (CreateRead("DemoByte"), CreateReadResponse(CipTagClient.ByteType, new byte[] { 0xFF })),
            (CreateRead("DemoShort"), CreateReadResponse(CipTagClient.IntType, new byte[] { 0x00, 0x80 })),
            (CreateRead("DemoUShort"), CreateReadResponse(CipTagClient.UInt16Type, new byte[] { 0xFF, 0xFF })),
            (CreateRead("DemoLong"), CreateReadResponse(CipTagClient.Int64Type, longValue)),
            (CreateRead("DemoString"), CreateReadResponse(CipTagClient.StructureType, stringBeforeWrite)),
            (CreateWrite("DemoByte", CipTagClient.ByteType, new byte[] { 0xFF }), CreateWriteResponse()),
            (CreateWrite("DemoShort", CipTagClient.IntType, new byte[] { 0x00, 0x80 }), CreateWriteResponse()),
            (CreateWrite("DemoUShort", CipTagClient.UInt16Type, new byte[] { 0xFF, 0xFF }), CreateWriteResponse()),
            (CreateWrite("DemoLong", CipTagClient.Int64Type, new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80 }), CreateWriteResponse()),
            (CreateRead("DemoString"), CreateReadResponse(CipTagClient.StructureType, stringBeforeWrite)),
            (CreateWritePath(new[] { CreateSymbolSegment("DemoString"), CreateSymbolSegment("DATA"), CreateArrayIndexSegment(0) }, CipTagClient.ByteType, stringBytes, checked((ushort)stringBytes.Length)), CreateWriteResponse()),
            (CreateWritePath(new[] { CreateSymbolSegment("DemoString"), CreateSymbolSegment("LEN") }, CipTagClient.DintType, new byte[] { 4, 0, 0, 0 }, 1), CreateWriteResponse()),
            (CreateRead("DemoByte"), CreateReadResponse(CipTagClient.ByteType, new byte[] { 0xFF })),
            (CreateRead("DemoShort"), CreateReadResponse(CipTagClient.IntType, new byte[] { 0x00, 0x80 })),
            (CreateRead("DemoUShort"), CreateReadResponse(CipTagClient.UInt16Type, new byte[] { 0xFF, 0xFF })),
            (CreateRead("DemoLong"), CreateReadResponse(CipTagClient.Int64Type, new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80 })),
            (CreateRead("DemoString"), CreateReadResponse(CipTagClient.StructureType, stringAfterWrite)),
            (CreateRead("SmallString"), CreateReadResponse(CipTagClient.StructureType, CreateLogixStringBuffer(string.Empty, 1))),
            (CreateRead("EmptyString"), CreateReadResponse(CipTagClient.StructureType, emptyStringBeforeWrite)),
            (CreateWritePath(new[] { CreateSymbolSegment("EmptyString"), CreateSymbolSegment("DATA"), CreateArrayIndexSegment(0) }, CipTagClient.ByteType, new byte[] { 0 }, 1), CreateWriteResponse()),
            (CreateWritePath(new[] { CreateSymbolSegment("EmptyString"), CreateSymbolSegment("LEN") }, CipTagClient.DintType, new byte[] { 0, 0, 0, 0 }, 1), CreateWriteResponse()),
            (CreateRead("EmptyString"), CreateReadResponse(CipTagClient.StructureType, emptyStringAfterWrite)),
            (CreateRead("NativeString"), CreateReadResponse(CipTagClient.StringType, nativeStringBeforeWrite)),
            (CreateRead("NativeString"), CreateReadResponse(CipTagClient.StringType, nativeStringBeforeWrite)),
            (CreateRead("NativeString"), CreateReadResponse(CipTagClient.StringType, nativeStringBeforeWrite)),
            (CreateWrite("NativeString", CipTagClient.StringType, CreateCipStringBuffer("bye", 20)), CreateWriteResponse()),
            (CreateRead("NativeString"), CreateReadResponse(CipTagClient.StringType, nativeStringAfterWrite)),
        });
        Task server = ServeAsync(listener, expectedRequests);

        using (var client = new CipTagClient(new IPEndPoint(IPAddress.Loopback, port)))
        {
            client.AllowWrites = true;
            client.WriteSInt8Tag("DemoSInt", -12);
            client.WriteInt16Tag("DemoInt", -1234);
            client.WriteInt32Tag("DemoDInt", -123456789);
            client.WriteSingleTag("DemoReal", 12.5f);
            client.WriteBoolTag("DemoBool", true);
            client.WriteTag("DemoWords", CipTagClient.IntType, new byte[] { 1, 0, 2, 0, 3, 0 }, 3);
            client.WriteInt16Tag("SampleArray[1]", 9);

            Assert.Equal(-12, client.ReadSInt8Tag("DemoSInt"));
            Assert.Equal(-1234, client.ReadInt16Tag("DemoInt"));
            Assert.Equal(-123456789, client.ReadInt32Tag("DemoDInt"));
            Assert.Equal(12.5f, client.ReadSingleTag("DemoReal"));
            Assert.True(client.ReadBoolTag("DemoBool"));
            CipTagClient.TagValue rawValue = client.ReadTag("SampleWords", 3);
            Assert.Equal(CipTagClient.IntType, rawValue.Type);
            Assert.Equal(new byte[] { 1, 0, 2, 0, 3, 0 }, rawValue.Data);
            Assert.Equal((short)42, client.ReadInt16Tag("A"));
            client.WriteInt16Tag("A", 123);
            Assert.Equal((short)123, client.ReadInt16Tag("A"));
            Assert.Equal((short)2, client.ReadInt16Tag("SampleArray[1]"));
            Assert.Equal((short)321, client.ReadInt16Tag("Program:MainProgram.Counter"));
            Assert.Equal((short)22, client.ReadInt16Tag("C[0,1]"));
            Assert.Equal((short)300, client.ReadInt16Tag("WideArray[300]"));
            Assert.Equal((short)4464, client.ReadInt16Tag("LargeArray[70000]"));
            Assert.Equal(byte.MaxValue, client.ReadByteTag("DemoByte"));
            Assert.Equal(short.MinValue, client.ReadInt16Tag("DemoShort"));
            Assert.Equal(ushort.MaxValue, client.ReadUInt16Tag("DemoUShort"));
            Assert.Equal(long.MinValue + 17, client.ReadInt64Tag("DemoLong"));
            Assert.Equal("héllo", client.ReadStringTag("DemoString", "UTF-8"));
            client.WriteByteTag("DemoByte", byte.MaxValue);
            client.WriteInt16Tag("DemoShort", short.MinValue);
            client.WriteUInt16Tag("DemoUShort", ushort.MaxValue);
            client.WriteInt64Tag("DemoLong", long.MinValue);
            client.WriteStringTag("DemoString", "测A", "UTF-8");
            Assert.Equal(byte.MaxValue, client.ReadByteTag("DemoByte"));
            Assert.Equal(short.MinValue, client.ReadInt16Tag("DemoShort"));
            Assert.Equal(ushort.MaxValue, client.ReadUInt16Tag("DemoUShort"));
            Assert.Equal(long.MinValue, client.ReadInt64Tag("DemoLong"));
            Assert.Equal("测A", client.ReadStringTag("DemoString", "UTF-8"));
            Assert.Throws<ArgumentOutOfRangeException>(() => client.WriteStringTag("SmallString", "too long"));
            Assert.Throws<EncoderFallbackException>(() => client.WriteStringTag("DemoString", "é", "ASCII"));
            client.WriteStringTag("EmptyString", string.Empty);
            Assert.Equal(string.Empty, client.ReadStringTag("EmptyString"));
            Assert.Equal("hello", client.ReadStringTag("NativeString", "UTF-8"));
            Assert.Throws<InvalidOperationException>(() => client.WriteStringTag("NativeString", "bye", "UTF-8"));
            client.WriteStringTag("NativeString", "bye", "UTF-8", 20);
            Assert.Equal("bye", client.ReadStringTag("NativeString", "UTF-8"));
            foreach (string address in new[] { "type=0xDA;A2", "x=0x52;A3[0]", "class=0x6b;0x6f", "slot=2;A1", "i=A[0]" })
                Assert.Throws<ArgumentException>(() => client.ReadTag(address));
            client.Disconnect();
        }

        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task ServeAsync(TcpListener listener, Queue<(byte[] Request, byte[] Response)> expectedRequests)
    {
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        NetworkStream stream = peer.GetStream();
        byte[] registerHeader = await ReadExactlyAsync(stream, 24);
        Assert.Equal(0x0065, BinaryPrimitives.ReadUInt16LittleEndian(registerHeader));
        ushort registerLength = BinaryPrimitives.ReadUInt16LittleEndian(registerHeader.AsSpan(2, 2));
        _ = await ReadExactlyAsync(stream, registerLength);
        const uint sessionHandle = 0x34567812;
        await stream.WriteAsync(CreateEncapsulationResponse(registerHeader, 0x0065, sessionHandle, 0,
            new byte[] { 0x01, 0x00, 0x00, 0x00 }));

        while (expectedRequests.TryDequeue(out var expected))
        {
            byte[] requestHeader = await ReadExactlyAsync(stream, 24);
            Assert.Equal(0x006F, BinaryPrimitives.ReadUInt16LittleEndian(requestHeader));
            Assert.Equal(sessionHandle, BinaryPrimitives.ReadUInt32LittleEndian(requestHeader.AsSpan(4, 4)));
            ushort requestLength = BinaryPrimitives.ReadUInt16LittleEndian(requestHeader.AsSpan(2, 2));
            byte[] requestPayload = await ReadExactlyAsync(stream, requestLength);
            ushort unconnectedSendLength = BinaryPrimitives.ReadUInt16LittleEndian(requestPayload.AsSpan(14, 2));
            byte[] unconnectedSend = requestPayload.AsSpan(16, unconnectedSendLength).ToArray();
            byte[] cipRequest = ExtractUnconnectedSend(unconnectedSend);
            Assert.Equal(expected.Request, cipRequest);
            await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, 0x006F, sessionHandle, 0,
                CreateCpfResponse(expected.Response)));
        }

        byte[] unregisterHeader = await ReadExactlyAsync(stream, 24);
        Assert.Equal(0x0066, BinaryPrimitives.ReadUInt16LittleEndian(unregisterHeader));
        Assert.Equal(sessionHandle, BinaryPrimitives.ReadUInt32LittleEndian(unregisterHeader.AsSpan(4, 4)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(unregisterHeader.AsSpan(2, 2)));
    }

    private static byte[] CreateRead(string tag, ushort elementCount = 1)
    {
        var request = CreateTagPath(0x4C, tag);
        WriteUInt16(request, elementCount);
        return request.ToArray();
    }

    private static byte[] CreateReadPath(params byte[][] segments)
    {
        byte[] path = segments.SelectMany(segment => segment).ToArray();
        var request = new List<byte> { 0x4C, checked((byte)(path.Length / 2)) };
        request.AddRange(path);
        WriteUInt16(request, 1);
        return request.ToArray();
    }

    private static byte[] CreateWritePath(byte[] symbol, byte[] index, ushort type, byte[] value)
    {
        return CreateWritePath(new[] { symbol, index }, type, value, 1);
    }

    private static byte[] CreateWritePath(byte[][] segments, ushort type, byte[] value, ushort elementCount)
    {
        byte[] path = segments.SelectMany(segment => segment).ToArray();
        var request = new List<byte> { 0x4D, checked((byte)(path.Length / 2)) };
        request.AddRange(path);
        WriteUInt16(request, type);
        WriteUInt16(request, elementCount);
        request.AddRange(value);
        return request.ToArray();
    }

    private static byte[] CreateSymbolSegment(string symbol)
    {
        byte[] name = Encoding.UTF8.GetBytes(symbol);
        var segment = new List<byte> { 0x91, checked((byte)name.Length) };
        segment.AddRange(name);
        if ((name.Length & 1) != 0) segment.Add(0);
        return segment.ToArray();
    }

    private static byte[] CreateArrayIndexSegment(uint index)
    {
        if (index <= byte.MaxValue) return new[] { (byte)0x28, (byte)index };
        if (index <= ushort.MaxValue)
            return new[] { (byte)0x29, (byte)0, (byte)index, (byte)(index >> 8) };
        return new[]
        {
            (byte)0x2A, (byte)0, (byte)index, (byte)(index >> 8), (byte)(index >> 16), (byte)(index >> 24),
        };
    }

    private static byte[] CreateWrite(string tag, ushort type, byte[] value, ushort elementCount = 1)
    {
        var request = CreateTagPath(0x4D, tag);
        WriteUInt16(request, type);
        WriteUInt16(request, elementCount);
        request.AddRange(value);
        return request.ToArray();
    }

    private static List<byte> CreateTagPath(byte service, string tag)
    {
        byte[] name = Encoding.UTF8.GetBytes(tag);
        var path = new List<byte> { 0x91, checked((byte)name.Length) };
        path.AddRange(name);
        if ((name.Length & 1) != 0) path.Add(0);
        var request = new List<byte> { service, checked((byte)(path.Count / 2)) };
        request.AddRange(path);
        return request;
    }

    private static byte[] CreateCipStringBuffer(string value, int? capacity = null)
    {
        byte[] encoded = Encoding.UTF8.GetBytes(value);
        int dataCapacity = capacity ?? encoded.Length;
        if (encoded.Length > dataCapacity) throw new ArgumentOutOfRangeException(nameof(capacity));
        var buffer = new byte[2 + dataCapacity];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, checked((ushort)encoded.Length));
        encoded.CopyTo(buffer, 2);
        return buffer;
    }

    private static byte[] CreateLogixStringBuffer(string value, int capacity)
    {
        byte[] encoded = Encoding.UTF8.GetBytes(value);
        var buffer = new byte[6 + capacity];
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(2, 4), encoded.Length);
        encoded.CopyTo(buffer, 6);
        return buffer;
    }

    private static byte[] CreateReadResponse(ushort type, byte[] value)
    {
        var response = new byte[6 + value.Length];
        response[0] = 0xCC;
        BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(4, 2), type);
        value.CopyTo(response, 6);
        return response;
    }

    private static byte[] CreateWriteResponse() => new byte[] { 0xCD, 0, 0, 0 };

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

    private static void WriteUInt16(List<byte> bytes, ushort value)
    {
        bytes.Add((byte)value);
        bytes.Add((byte)(value >> 8));
    }
}
