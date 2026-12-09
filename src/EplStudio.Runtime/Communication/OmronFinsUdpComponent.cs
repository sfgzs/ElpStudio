using System.Net;
using System.Net.Sockets;

namespace EplStudio.Runtime.Communication;

public sealed class OmronFinsUdpComponent : IDisposable
{
    private readonly object _sync = new();
    private UdpClient? _client;
    private IPEndPoint? _remote;
    private bool _disposed;

    public string RemoteAddress { get; set; } = "127.0.0.1";
    public int RemotePort { get; set; } = 9600;
    public int TimeoutMs { get; set; } = 3000;
    // 直连 PLC 时 FINS 目标节点号（DA1）通常为 0（配合 ICF=0x80 直连位）；
    // 通过网关访问其它网络节点时才需要设置实际节点号。
    public byte DestinationNode { get; set; } = 0;
    public byte SourceNode { get; set; } = 1;
    public byte ServiceId { get; set; } = 1;
    public bool AllowWrites { get; set; }

    public bool IsConnected
    {
        get { lock (_sync) return _client is not null && _remote is not null; }
    }

    public void Connect()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            ValidateConfiguration();
            DisconnectCore();
            var client = new UdpClient(AddressFamily.InterNetwork);
            var remote = new IPEndPoint(IPAddress.Parse(RemoteAddress), RemotePort);
            client.Connect(remote);
            _client = client;
            _remote = remote;
        }
    }

    public ushort[] ReadWords(string address, ushort count, bool allowBitOffset = false)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureConnected();
            byte[] request = OmronFinsFunctions.BuildUdpReadMemoryWordsRequest(address, count, DestinationNode, SourceNode, ServiceId, allowBitOffset);
            ushort[] words = OmronFinsFunctions.ParseUdpReadMemoryWordsResponse(SendReadRequest(request));
            if (words.Length != count)
                throw new InvalidDataException($"FINS 读取请求 {count} 个字，但设备返回 {words.Length} 个字。");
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
            byte[] request = OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest(address, bytes, DestinationNode, SourceNode, ServiceId, allowBitOffset);
            _client!.Client.ReceiveTimeout = TimeoutMs;
            _client.Send(request, request.Length);
            OmronFinsFunctions.ParseUdpWriteMemoryWordsResponse(ReceiveResponse());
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

    private void ValidateConfiguration()
    {
        if (!IPAddress.TryParse(RemoteAddress, out IPAddress? address) || address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("欧姆龙 FINS UDP 地址必须是 IPv4 地址。");
        if (RemotePort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(RemotePort), "端口必须在 1 到 65535 之间。");
        if (TimeoutMs is < 100 or > 60000)
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "超时必须在 100 到 60000 毫秒之间。");
        if (DestinationNode > 127 || SourceNode > 127)
            throw new ArgumentOutOfRangeException(nameof(DestinationNode), "FINS 节点号必须在 0 到 127 之间。");
    }

    private byte[] SendReadRequest(byte[] request)
    {
        _client!.Client.ReceiveTimeout = TimeoutMs;
        _client.Send(request, request.Length);
        return ReceiveResponse();
    }

    private byte[] ReceiveResponse()
    {
        IPEndPoint remote = _remote!;
        try
        {
            return _client!.Receive(ref remote);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
        {
            throw new TimeoutException($"欧姆龙 FINS UDP 响应超时（{TimeoutMs} 毫秒）。", ex);
        }
    }

    private void EnsureConnected()
    {
        if (_client is null || _remote is null)
            throw new InvalidOperationException("欧姆龙 FINS UDP 尚未连接，请先调用 Connect()。");
    }

    private void DisconnectCore()
    {
        _client?.Dispose();
        _client = null;
        _remote = null;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
