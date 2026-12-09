using System.Net;
using System.Net.Sockets;

namespace EplStudio.Runtime.Communication;

public sealed class OmronFinsTcpComponent : IDisposable
{
    private readonly object _sync = new();
    private TcpClient? _client;
    private NetworkStream? _stream;
    private bool _disposed;

    public string RemoteAddress { get; set; } = "127.0.0.1";
    public int RemotePort { get; set; } = 9600;
    public int TimeoutMs { get; set; } = 3000;
    public byte DestinationNode { get; set; } = 1;
    public byte SourceNode { get; set; } = 1;
    public byte ServiceId { get; set; } = 1;
    public bool AllowWrites { get; set; }

    public bool IsConnected
    {
        get { lock (_sync) return _client?.Connected == true && _stream is not null; }
    }

    public void Connect()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            ValidateConfiguration();
            DisconnectCore();

            var client = new TcpClient();
            NetworkStream? stream = null;
            try
            {
                IAsyncResult pending = client.BeginConnect(RemoteAddress, RemotePort, null, null);
                try
                {
                    if (!pending.AsyncWaitHandle.WaitOne(TimeoutMs))
                        throw new TimeoutException($"欧姆龙 FINS/TCP 连接超时（{TimeoutMs} 毫秒）。");
                    client.EndConnect(pending);
                }
                finally
                {
                    pending.AsyncWaitHandle.Dispose();
                }

                stream = client.GetStream();
                stream.ReadTimeout = TimeoutMs;
                stream.WriteTimeout = TimeoutMs;
                byte[] nodeAddress = { 0, 0, 0, SourceNode };
                byte[] handshake = BuildTcpFrame(command: 0, error: 0, data: nodeAddress);
                stream.Write(handshake, 0, handshake.Length);
                byte[] handshakeResponse = ReadTcpFrame(stream, expectedCommand: 0);
                if (handshakeResponse.Length != 8)
                    throw new InvalidDataException("欧姆龙 FINS/TCP 握手响应长度无效。");
                _client = client;
                _stream = stream;
            }
            catch
            {
                stream?.Dispose();
                client.Dispose();
                throw;
            }
        }
    }

    public ushort[] ReadWords(string address, ushort count, bool allowBitOffset = false)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureConnected();
            byte[] fins = OmronFinsFunctions.BuildUdpReadMemoryWordsRequest(address, count, DestinationNode, SourceNode, ServiceId, allowBitOffset);
            ushort[] words = OmronFinsFunctions.ParseUdpReadMemoryWordsResponse(SendReadRequest(fins));
            if (words.Length != count)
                throw new InvalidDataException($"FINS/TCP 读取请求 {count} 个字，但设备返回 {words.Length} 个字。");
            return words;
        }
    }

    public bool ReadBoolean(string address)
    {
        OmronFinsFunctions.FinsAddress parsed = OmronFinsFunctions.ParseAddress(address);
        if (parsed.Kind == OmronFinsFunctions.FinsAddressKind.ConditionFlag)
            throw new InvalidOperationException("CF 条件标志没有可直接寻址的 FINS 内存区码，请通过 PLC 符号访问。");
        if (parsed.Kind == OmronFinsFunctions.FinsAddressKind.TimerCounter)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                EnsureConnected();
                byte[] request = OmronFinsFunctions.BuildUdpReadTimerCounterFlagRequest(address, DestinationNode, SourceNode, ServiceId);
                return OmronFinsFunctions.ParseUdpReadTimerCounterFlagResponse(SendReadRequest(request));
            }
        }

        ushort word = ReadWords(address, 1, allowBitOffset: true)[0];
        return parsed.BitOffset == 0 ? word != 0 : (word & (1 << parsed.BitOffset)) != 0;
    }

    public short ReadInt16(string address) => OmronFinsDataTypes.ReadInt16(ReadWords(address, 1));
    public ushort ReadUInt16(string address) => OmronFinsDataTypes.ReadUInt16(ReadWords(address, 1));
    public int ReadInt32(string address)
    {
        if (OmronFinsFunctions.ParseAddress(address).Kind == OmronFinsFunctions.FinsAddressKind.IndexRegister)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                EnsureConnected();
                byte[] request = OmronFinsFunctions.BuildUdpReadIndexRegisterRequest(address, DestinationNode, SourceNode, ServiceId);
                return OmronFinsFunctions.ParseUdpReadIndexRegisterResponse(SendReadRequest(request));
            }
        }
        return OmronFinsDataTypes.ReadInt32(ReadWords(address, 2));
    }

    public uint ReadUInt32(string address)
    {
        if (OmronFinsFunctions.ParseAddress(address).Kind == OmronFinsFunctions.FinsAddressKind.IndexRegister)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                EnsureConnected();
                byte[] request = OmronFinsFunctions.BuildUdpReadIndexRegisterRequest(address, DestinationNode, SourceNode, ServiceId);
                return unchecked((uint)OmronFinsFunctions.ParseUdpReadIndexRegisterResponse(SendReadRequest(request)));
            }
        }
        return OmronFinsDataTypes.ReadUInt32(ReadWords(address, 2));
    }

    public float ReadSingle(string address) => OmronFinsDataTypes.ReadSingle(ReadWords(address, 2));

    public void WriteWords(string address, ushort[] words, bool allowBitOffset = false)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (!AllowWrites)
                throw new InvalidOperationException("欧姆龙 FINS 写入默认关闭；请先显式设置 AllowWrites = true 并确认目标地址。");
            EnsureConnected();
            var bytes = new byte[checked(words.Length * 2)];
            for (int index = 0; index < words.Length; index++)
            {
                bytes[index * 2] = checked((byte)(words[index] >> 8));
                bytes[index * 2 + 1] = checked((byte)(words[index] & 0xFF));
            }
            byte[] fins = OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest(address, bytes, DestinationNode, SourceNode, ServiceId, allowBitOffset);
            byte[] request = BuildTcpFrame(command: 2, error: 0, data: fins);
            _stream!.Write(request, 0, request.Length);

            byte[] response = ReadTcpFrame(_stream!, expectedCommand: 2);
            OmronFinsFunctions.ParseUdpWriteMemoryWordsResponse(response);
        }
    }

    public void WriteBoolean(string address, bool value)
    {
        OmronFinsFunctions.FinsAddress parsed = OmronFinsFunctions.ParseAddress(address);
        if (parsed.Kind is OmronFinsFunctions.FinsAddressKind.TimerCounter or OmronFinsFunctions.FinsAddressKind.ConditionFlag)
            throw new InvalidOperationException("TIM/CNT 完成标志和 CF 条件标志为只读，不能直接写入。");
        if (parsed.BitOffset == 0)
        {
            WriteWords(address, OmronFinsDataTypes.ToWords(value));
            return;
        }

        ushort word = ReadWords(address, 1, allowBitOffset: true)[0];
        ushort mask = (ushort)(1 << parsed.BitOffset);
        ushort updated = value ? (ushort)(word | mask) : (ushort)(word & ~mask);
        WriteWords(address, [updated], allowBitOffset: true);
    }
    public void WriteInt16(string address, short value) => WriteWords(address, OmronFinsDataTypes.ToWords(value));
    public void WriteUInt16(string address, ushort value) => WriteWords(address, OmronFinsDataTypes.ToWords(value));
    public void WriteInt32(string address, int value) => WriteWords(address, OmronFinsDataTypes.ToWords(value));
    public void WriteUInt32(string address, uint value) => WriteWords(address, OmronFinsDataTypes.ToWords(value));
    public void WriteSingle(string address, float value) => WriteWords(address, OmronFinsDataTypes.ToWords(value));

    public void Disconnect()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
            _disposed = true;
        }
    }

    private byte[] SendReadRequest(byte[] fins)
    {
        byte[] request = BuildTcpFrame(command: 2, error: 0, data: fins);
        _stream!.Write(request, 0, request.Length);
        return ReadTcpFrame(_stream!, expectedCommand: 2);
    }

    private static byte[] BuildTcpFrame(int command, int error, byte[] data)
    {
        var frame = new byte[16 + data.Length];
        frame[0] = 0x46;
        frame[1] = 0x49;
        frame[2] = 0x4E;
        frame[3] = 0x53;
        int length = data.Length;
        frame[4] = (byte)(length >> 24);
        frame[5] = (byte)(length >> 16);
        frame[6] = (byte)(length >> 8);
        frame[7] = (byte)length;
        frame[8] = (byte)(command >> 24);
        frame[9] = (byte)(command >> 16);
        frame[10] = (byte)(command >> 8);
        frame[11] = (byte)command;
        frame[12] = (byte)(error >> 24);
        frame[13] = (byte)(error >> 16);
        frame[14] = (byte)(error >> 8);
        frame[15] = (byte)error;
        data.CopyTo(frame, 16);
        return frame;
    }

    private static byte[] ReadTcpFrame(NetworkStream stream, int expectedCommand)
    {
        byte[] header = ReadExact(stream, 16);
        if (header[0] != 0x46 || header[1] != 0x49 || header[2] != 0x4E || header[3] != 0x53)
            throw new InvalidDataException("欧姆龙 FINS/TCP 帧标识无效。");

        int dataLength = (header[4] << 24) | (header[5] << 16) | (header[6] << 8) | header[7];
        int command = (header[8] << 24) | (header[9] << 16) | (header[10] << 8) | header[11];
        int error = (header[12] << 24) | (header[13] << 16) | (header[14] << 8) | header[15];
        if (command != expectedCommand)
            throw new InvalidDataException($"欧姆龙 FINS/TCP 响应命令错误：期望 {expectedCommand}，收到 {command}。");
        if (error != 0)
            throw new InvalidDataException($"欧姆龙 FINS/TCP 封装错误：0x{error:X8}。");
        int minimumLength = expectedCommand == 0 ? 8 : 14;
        if (dataLength < minimumLength || dataLength > 1000)
            throw new InvalidDataException("欧姆龙 FINS/TCP 响应长度无效。");
        return ReadExact(stream, dataLength);
    }

    private static byte[] ReadExact(NetworkStream stream, int length)
    {
        var data = new byte[length];
        int offset = 0;
        while (offset < length)
        {
            int read = stream.Read(data, offset, length - offset);
            if (read == 0) throw new EndOfStreamException("欧姆龙 FINS/TCP 连接已关闭。");
            offset += read;
        }
        return data;
    }

    private void ValidateConfiguration()
    {
        if (!IPAddress.TryParse(RemoteAddress, out IPAddress? address) || address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("欧姆龙 FINS/TCP 地址必须是 IPv4 地址。");
        if (RemotePort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(RemotePort));
        if (TimeoutMs is < 100 or > 60000)
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs));
        if (DestinationNode > 127 || SourceNode > 127)
            throw new ArgumentOutOfRangeException(nameof(DestinationNode), "FINS 节点号必须在 0 到 127 之间。");
    }

    private void EnsureConnected()
    {
        if (_client?.Connected != true || _stream is null)
            throw new InvalidOperationException("欧姆龙 FINS/TCP 尚未连接，请先调用 Connect()。");
    }

    private void DisconnectCore()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
