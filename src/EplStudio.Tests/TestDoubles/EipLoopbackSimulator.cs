using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EplStudio.Tests.TestDoubles;

public sealed class EipLoopbackSimulator : IDisposable
{
    private const ushort RegisterSessionCommand = 0x0065;
    private const ushort UnregisterSessionCommand = 0x0066;
    private const ushort SendRrDataCommand = 0x006F;
    private const ushort UnconnectedDataItem = 0x00B2;

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly ConcurrentDictionary<int, TcpClient> _clients = new();
    private readonly Dictionary<string, TagEntry> _tags = CreateTags();
    private readonly object _tagsLock = new();
    private readonly Task _acceptTask;
    private int _nextClientId;
    private int _nextSessionHandle = 0x1000;
    private bool _disposed;

    public IPEndPoint LocalEndpoint => (IPEndPoint)_listener.LocalEndpoint;

    public EipLoopbackSimulator(int port = 44819)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        _acceptTask = AcceptClientsAsync(_cancellation.Token);
    }

    public short ReadInt16Tag(string tag)
    {
        lock (_tagsLock)
        {
            TagEntry entry = GetTag(tag);
            if (entry.Type != CipTagClientTypes.Int || entry.Data.Length < 2)
                throw new InvalidDataException($"仿真标签“{tag}”不是 INT。");
            return BinaryPrimitives.ReadInt16LittleEndian(entry.Data);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cancellation.Cancel();
        _listener.Stop();
        foreach (TcpClient client in _clients.Values) client.Dispose();
        try { _acceptTask.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        _cancellation.Dispose();
    }

    private async Task AcceptClientsAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            int clientId = Interlocked.Increment(ref _nextClientId);
            _clients[clientId] = client;
            _ = HandleClientAsync(clientId, client, cancellationToken);
        }
    }

    private async Task HandleClientAsync(int clientId, TcpClient client, CancellationToken cancellationToken)
    {
        try
        {
            NetworkStream stream = client.GetStream();
            uint sessionHandle = 0;
            while (!cancellationToken.IsCancellationRequested && client.Connected)
            {
                byte[]? requestHeader = await TryReadEncapsulationHeaderAsync(stream, cancellationToken);
                if (requestHeader is null) return;

                ushort command = ReadUInt16(requestHeader, 0);
                ushort payloadLength = ReadUInt16(requestHeader, 2);
                uint requestSession = ReadUInt32(requestHeader, 4);
                byte[] payload = await ReadExactlyAsync(stream, payloadLength, cancellationToken);

                if (command == RegisterSessionCommand)
                {
                    if (payload.Length != 4 || ReadUInt16(payload, 0) != 1 || ReadUInt16(payload, 2) != 0)
                    {
                        await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, command, 0, 0x00000003, Array.Empty<byte>()), cancellationToken);
                        continue;
                    }

                    sessionHandle = unchecked((uint)Interlocked.Increment(ref _nextSessionHandle));
                    if (sessionHandle == 0) sessionHandle = 1;
                    await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, command, sessionHandle, 0,
                        new byte[] { 0x01, 0x00, 0x00, 0x00 }), cancellationToken);
                    continue;
                }

                if (command == UnregisterSessionCommand)
                {
                    if (requestSession != sessionHandle) return;
                    return;
                }

                if (command != SendRrDataCommand)
                {
                    await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, command, requestSession, 0x00000001, Array.Empty<byte>()), cancellationToken);
                    continue;
                }

                if (sessionHandle == 0 || requestSession != sessionHandle)
                {
                    await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, command, requestSession, 0x00000064, Array.Empty<byte>()), cancellationToken);
                    continue;
                }

                byte[] cipRequest = ExtractCipRequest(payload);
                byte[] cipResponse = ProcessCipRequest(cipRequest);
                byte[] cpfResponse = CreateCpfResponse(cipResponse);
                await stream.WriteAsync(CreateEncapsulationResponse(requestHeader, command, sessionHandle, 0, cpfResponse), cancellationToken);
            }
        }
        catch (IOException exception)
        {
            if (!cancellationToken.IsCancellationRequested)
                Console.Error.WriteLine($"客户端连接关闭：{exception.Message}");
        }
        catch (SocketException exception)
        {
            if (!cancellationToken.IsCancellationRequested)
                Console.Error.WriteLine($"客户端网络错误：{exception.Message}");
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { }
        finally
        {
            client.Dispose();
            _clients.TryRemove(clientId, out _);
        }
    }

    private byte[] ProcessCipRequest(byte[] request)
    {
        if (request.Length < 2) return CreateCipError(0, 0x13);
        byte service = request[0];
        int pathLength = request[1] * 2;
        int dataOffset = 2 + pathLength;
        if (request.Length < dataOffset || pathLength < 2 || dataOffset > request.Length)
            return CreateCipError(service, 0x04);
        if (!TryDecodeLogixSymbolPath(request, 2, pathLength, out string tagName))
            return CreateCipError(service, 0x04);

        lock (_tagsLock)
        {
            if (!_tags.TryGetValue(tagName, out TagEntry? entry))
                return CreateCipError(service, 0x05);

            if (service == 0x4C)
            {
                if (request.Length != dataOffset + 2) return CreateCipError(service, 0x13);
                ushort elementCount = ReadUInt16(request, dataOffset);
                if (elementCount == 0) return CreateCipError(service, 0x03);
                if (elementCount > entry.ElementCount) return CreateCipError(service, 0x09);
                byte[] response = new byte[6 + elementCount * entry.ElementSize];
                response[0] = 0xCC;
                BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(4, 2), entry.Type);
                entry.Data.AsSpan(0, elementCount * entry.ElementSize).CopyTo(response.AsSpan(6));
                return response;
            }

            if (service == 0x4D)
            {
                if (request.Length < dataOffset + 4) return CreateCipError(service, 0x13);
                ushort type = ReadUInt16(request, dataOffset);
                ushort elementCount = ReadUInt16(request, dataOffset + 2);
                if (elementCount == 0) return CreateCipError(service, 0x03);
                int valueOffset = dataOffset + 4;
                int valueLength = request.Length - valueOffset;
                if (type != entry.Type || elementCount > entry.ElementCount || valueLength != elementCount * entry.ElementSize)
                    return CreateCipError(service, 0x09);
                request.AsSpan(valueOffset, valueLength).CopyTo(entry.Data);
                return new byte[] { 0xCD, 0, 0, 0 };
            }
        }

        return CreateCipError(service, 0x08);
    }

    private static bool TryDecodeLogixSymbolPath(byte[] request, int offset, int length, out string path)
    {
        var builder = new StringBuilder();
        int end = offset + length;
        bool hasSymbol = false;
        bool hasIndex = false;
        while (offset < end)
        {
            byte segment = request[offset++];
            if (segment == 0x91)
            {
                if (offset >= end) break;
                int nameLength = request[offset++];
                int paddedLength = nameLength + (nameLength & 1);
                if (nameLength == 0 || offset + paddedLength > end) break;
                if (hasIndex)
                {
                    builder.Append(']');
                    hasIndex = false;
                }
                if (hasSymbol) builder.Append('.');
                builder.Append(Encoding.UTF8.GetString(request, offset, nameLength));
                offset += paddedLength;
                hasSymbol = true;
                continue;
            }

            uint index;
            if (segment == 0x28)
            {
                if (offset >= end) break;
                index = request[offset++];
            }
            else if (segment == 0x29)
            {
                if (offset + 3 > end || request[offset++] != 0) break;
                index = ReadUInt16(request, offset);
                offset += 2;
            }
            else if (segment == 0x2A)
            {
                if (offset + 5 > end || request[offset++] != 0) break;
                index = ReadUInt32(request, offset);
                offset += 4;
            }
            else
            {
                break;
            }

            if (!hasSymbol) break;
            builder.Append(hasIndex ? ',' : '[').Append(index);
            hasIndex = true;
        }

        if (hasIndex) builder.Append(']');
        path = builder.ToString();
        return offset == end && hasSymbol;
    }

    private static byte[] ExtractCipRequest(byte[] payload)
    {
        if (payload.Length < 8) throw new InvalidDataException("SendRRData CPF 请求过短。");
        int itemCount = ReadUInt16(payload, 6);
        int offset = 8;
        for (int i = 0; i < itemCount; i++)
        {
            if (offset + 4 > payload.Length) throw new InvalidDataException("CPF 项目头不完整。");
            ushort type = ReadUInt16(payload, offset);
            int itemLength = ReadUInt16(payload, offset + 2);
            offset += 4;
            if (offset + itemLength > payload.Length) throw new InvalidDataException("CPF 项目长度超出请求范围。");
            if (type == UnconnectedDataItem)
            {
                ReadOnlySpan<byte> unconnectedSend = payload.AsSpan(offset, itemLength);
                if (unconnectedSend.Length < 14 || unconnectedSend[0] != 0x52 || unconnectedSend[1] != 0x02 ||
                    unconnectedSend[2] != 0x20 || unconnectedSend[3] != 0x06 || unconnectedSend[4] != 0x24 ||
                    unconnectedSend[5] != 0x01 || unconnectedSend[^4] != 0x01 || unconnectedSend[^3] != 0 ||
                    unconnectedSend[^2] != 0x01 || unconnectedSend[^1] != 0)
                    throw new InvalidDataException("CIP Unconnected Send 路径无效。");

                int cipLength = BinaryPrimitives.ReadUInt16LittleEndian(unconnectedSend.Slice(8, 2));
                if (cipLength != unconnectedSend.Length - 14)
                    throw new InvalidDataException("CIP Unconnected Send 请求长度无效。");
                return unconnectedSend.Slice(10, cipLength).ToArray();
            }
            offset += itemLength;
        }
        throw new InvalidDataException("SendRRData 中没有 Unconnected Data 项。");
    }

    private static byte[] CreateCpfResponse(byte[] cipResponse)
    {
        var payload = new byte[16 + cipResponse.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(6, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(12, 2), UnconnectedDataItem);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(14, 2), checked((ushort)cipResponse.Length));
        cipResponse.CopyTo(payload, 16);
        return payload;
    }

    private static byte[] CreateCipError(byte service, byte generalStatus) =>
        new byte[] { (byte)(service | 0x80), 0, generalStatus, 0 };

    private static byte[] CreateEncapsulationResponse(byte[] requestHeader, ushort command, uint session, uint status, byte[] payload)
    {
        var response = new byte[24 + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(0, 2), command);
        BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(2, 2), checked((ushort)payload.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(4, 4), session);
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(8, 4), status);
        requestHeader.AsSpan(12, 8).CopyTo(response.AsSpan(12, 8));
        payload.CopyTo(response, 24);
        return response;
    }

    private static async Task<byte[]?> TryReadEncapsulationHeaderAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var header = new byte[24];
        int first = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (first == 0) return null;
        int offset = first;
        while (offset < header.Length)
        {
            int read = await stream.ReadAsync(header.AsMemory(offset, header.Length - offset), cancellationToken);
            if (read == 0) throw new EndOfStreamException("封装头未读完整。");
            offset += read;
        }
        return header;
    }

    private static async Task<byte[]> ReadExactlyAsync(NetworkStream stream, int length, CancellationToken cancellationToken)
    {
        var buffer = new byte[length];
        int offset = 0;
        while (offset < length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, length - offset), cancellationToken);
            if (read == 0) throw new EndOfStreamException("EtherNet/IP TCP 连接已关闭。");
            offset += read;
        }
        return buffer;
    }

    private static Dictionary<string, TagEntry> CreateTags() => new(StringComparer.Ordinal)
    {
        ["A"] = Int16(42),
        ["Run"] = new TagEntry(CipTagClientTypes.Bool, 1, new byte[] { 1 }),
        ["SIntValue"] = new TagEntry(CipTagClientTypes.Sint, 1, new byte[] { 7 }),
        ["Counter"] = Int16(123),
        ["Total"] = Int32(123456),
        ["Temperature"] = Single(12.5f),
        ["SampleArray"] = new TagEntry(CipTagClientTypes.Int, 2, new byte[] { 1, 0, 2, 0, 3, 0 }),
        ["SampleArray[1]"] = Int16(2),
        ["Program:MainProgram.Counter"] = Int16(321),
        ["C[0,1]"] = Int16(22),
        ["DemoBool"] = new TagEntry(CipTagClientTypes.Bool, 1, new byte[] { 0 }),
        ["DemoSInt"] = new TagEntry(CipTagClientTypes.Sint, 1, new byte[] { 0 }),
        ["DemoInt"] = Int16(0),
        ["DemoDInt"] = Int32(0),
        ["DemoReal"] = Single(0),
        ["DemoWords"] = new TagEntry(CipTagClientTypes.Int, 2, new byte[6]),
    };

    private static TagEntry Int16(short value)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(data, value);
        return new TagEntry(CipTagClientTypes.Int, 2, data);
    }

    private static TagEntry Int32(int value)
    {
        var data = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(data, value);
        return new TagEntry(CipTagClientTypes.Dint, 4, data);
    }

    private static TagEntry Single(float value)
    {
        var data = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(data, BitConverter.SingleToInt32Bits(value));
        return new TagEntry(CipTagClientTypes.Real, 4, data);
    }

    private TagEntry GetTag(string tag) =>
        _tags.TryGetValue(tag, out TagEntry? entry) ? entry : throw new KeyNotFoundException($"仿真标签不存在：{tag}");

    private static ushort ReadUInt16(byte[] data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset, 2));
    private static uint ReadUInt32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

    private sealed class TagEntry(ushort type, int elementSize, byte[] data)
    {
        public ushort Type { get; } = type;
        public int ElementSize { get; } = elementSize;
        public byte[] Data { get; } = data;
        public int ElementCount => Data.Length / ElementSize;
    }

    private static class CipTagClientTypes
    {
        public const ushort Bool = 0x00C1;
        public const ushort Sint = 0x00C2;
        public const ushort Int = 0x00C3;
        public const ushort Dint = 0x00C4;
        public const ushort Real = 0x00CA;
    }

    }
