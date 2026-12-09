using System.Net.Sockets;
using System.Text;

namespace EplStudio.Runtime.Communication;

public sealed class TcpClientComponent : IDisposable
{
    private readonly object _sync = new();
    private readonly object _readSync = new();
    private TcpClient? _client;
    private NetworkStream? _stream;
    private bool _disposed;

    public string RemoteAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 9000;
    public int TimeoutMs { get; set; } = 5000;
    public bool IsConnected
    {
        get
        {
            lock (_sync) return IsSocketConnected(_client) && _stream is not null;
        }
    }
    public string LocalEndpoint
    {
        get
        {
            lock (_sync) return _client?.Client.LocalEndPoint?.ToString() ?? string.Empty;
        }
    }
    public string RemoteEndpoint
    {
        get
        {
            lock (_sync) return _client?.Client.RemoteEndPoint?.ToString() ?? string.Empty;
        }
    }

    public void Connect()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(RemoteAddress)) throw new ArgumentException("TCP 服务器地址不能为空。", nameof(RemoteAddress));
            if (Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port));
            if (TimeoutMs is < 100 or > 60000) throw new ArgumentOutOfRangeException(nameof(TimeoutMs));
            DisconnectCore();
            var client = new TcpClient();
            try
            {
                IAsyncResult pending = client.BeginConnect(RemoteAddress, Port, null, null);
                using var waitHandle = pending.AsyncWaitHandle;
                if (!waitHandle.WaitOne(TimeoutMs))
                    throw new TimeoutException($"连接 {RemoteAddress}:{Port} 超时（{TimeoutMs} 毫秒）。");
                client.EndConnect(pending);
                client.ReceiveTimeout = TimeoutMs;
                client.SendTimeout = TimeoutMs;
                _client = client;
                _stream = client.GetStream();
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }
    }

    public void SendLine(string text)
    {
        byte[] payload = Encoding.UTF8.GetBytes((text ?? string.Empty) + "\n");
        SendBytes(payload);
    }

    public string ReceiveLine()
    {
        lock (_readSync)
        {
            NetworkStream stream;
            lock (_sync)
            {
                ThrowIfDisposed();
                EnsureConnected();
                stream = _stream!;
            }
            using var buffer = new MemoryStream();
            while (true)
            {
                int next = stream.ReadByte();
                if (next < 0 || next == '\n') break;
                if (buffer.Length >= MaximumPayloadBytes)
                    throw new InvalidDataException($"TCP 文本行超过 {MaximumPayloadBytes} 字节上限。");
                buffer.WriteByte((byte)next);
            }
            byte[] line = buffer.ToArray();
            int length = line.Length > 0 && line[^1] == '\r' ? line.Length - 1 : line.Length;
            return Encoding.UTF8.GetString(line, 0, length);
        }
    }

    public void SendBytes(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length > MaximumPayloadBytes)
            throw new ArgumentOutOfRangeException(nameof(payload), $"TCP 单次发送不能超过 {MaximumPayloadBytes} 字节。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureConnected();
            _stream!.Write(payload, 0, payload.Length);
        }
    }

    public byte[] ReceiveBytes(int byteCount)
    {
        if (byteCount is < 1 or > MaximumPayloadBytes)
            throw new ArgumentOutOfRangeException(nameof(byteCount), $"TCP 接收长度必须在 1 到 {MaximumPayloadBytes} 字节之间。");
        lock (_readSync)
        {
            NetworkStream stream;
            lock (_sync)
            {
                ThrowIfDisposed();
                EnsureConnected();
                stream = _stream!;
            }
            byte[] payload = new byte[byteCount];
            int offset = 0;
            while (offset < payload.Length)
            {
                int read = stream.Read(payload, offset, payload.Length - offset);
                if (read == 0)
                    throw new EndOfStreamException($"TCP 连接在收到完整帧前关闭；需要 {byteCount} 字节，已收到 {offset} 字节。");
                offset += read;
            }
            return payload;
        }
    }

    public void SendHex(string hex) => SendBytes(NetworkFunctions.ParseHexBytes(hex));

    public string ReceiveHex(int byteCount) => NetworkFunctions.FormatHexBytes(ReceiveBytes(byteCount));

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

    private const int MaximumPayloadBytes = 1024 * 1024;

    private void EnsureConnected()
    {
        if (!IsSocketConnected(_client) || _stream is null)
            throw new InvalidOperationException("TCP 客户端尚未连接，请先调用 Connect()。");
    }

    private static bool IsSocketConnected(TcpClient? client)
    {
        if (client?.Connected != true) return false;
        try
        {
            return !(client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0);
        }
        catch (SocketException)
        {
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private void DisconnectCore()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
    }
}
