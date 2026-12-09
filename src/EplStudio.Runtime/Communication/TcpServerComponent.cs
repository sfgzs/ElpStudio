using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EplStudio.Runtime.Communication;

public sealed class TcpServerComponent : IDisposable
{
    private readonly object _sync = new();
    private readonly object _readSync = new();
    private readonly SemaphoreSlim _clientAvailable = new(0);
    private readonly ConcurrentQueue<TcpClient> _pendingClients = new();
    private TcpListener? _listener;
    private TcpClient? _activeClient;
    private NetworkStream? _stream;
    private CancellationTokenSource? _acceptCancellation;
    private bool _disposed;

    public string BindAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 9000;
    public int TimeoutMs { get; set; } = 5000;
    public bool IsRunning
    {
        get
        {
            lock (_sync) return _listener is not null;
        }
    }
    public bool IsClientConnected
    {
        get
        {
            lock (_sync) return IsSocketConnected(_activeClient) && _stream is not null;
        }
    }
    public string LocalEndpoint
    {
        get
        {
            lock (_sync) return _listener?.LocalEndpoint?.ToString() ?? string.Empty;
        }
    }
    public string ClientRemoteEndpoint
    {
        get
        {
            lock (_sync) return _activeClient?.Client.RemoteEndPoint?.ToString() ?? string.Empty;
        }
    }

    public void Start()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_listener is not null) return;
            if (!IPAddress.TryParse(BindAddress, out IPAddress? address))
                throw new ArgumentException($"无效的服务器监听地址：{BindAddress}", nameof(BindAddress));
            if (Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port));
            if (TimeoutMs is < 100 or > 60000) throw new ArgumentOutOfRangeException(nameof(TimeoutMs));

            var listener = new TcpListener(address, Port);
            listener.Start();
            _listener = listener;
            _acceptCancellation = new CancellationTokenSource();
            _ = AcceptClientsAsync(listener, _acceptCancellation.Token);
        }
    }

    public bool WaitForClient()
    {
        CancellationToken cancellationToken;
        int timeoutMs;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_listener is null || _acceptCancellation is null)
                throw new InvalidOperationException("TCP 服务器尚未启动，请先调用 Start()。");
            cancellationToken = _acceptCancellation.Token;
            timeoutMs = TimeoutMs;
        }
        bool available;
        try
        {
            available = _clientAvailable.WaitAsync(timeoutMs, cancellationToken).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        if (!available) return false;

        lock (_sync)
        {
            if (_disposed || _listener is null) return false;
            if (!_pendingClients.TryDequeue(out TcpClient? client)) return false;
            DisconnectActiveClient();
            client.ReceiveTimeout = TimeoutMs;
            client.SendTimeout = TimeoutMs;
            _activeClient = client;
            _stream = client.GetStream();
            return true;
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
                EnsureClientConnected();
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
            EnsureClientConnected();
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
                EnsureClientConnected();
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

    public void DisconnectClient()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectActiveClient();
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
            _disposed = true;
            _clientAvailable.Dispose();
        }
    }

    private async Task AcceptClientsAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    client.Dispose();
                    return;
                }
                _pendingClients.Enqueue(client);
                try { _clientAvailable.Release(); }
                catch (ObjectDisposedException) { client.Dispose(); return; }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (SocketException) when (cancellationToken.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { }
    }

    private const int MaximumPayloadBytes = 1024 * 1024;

    private void EnsureClientConnected()
    {
        if (!IsSocketConnected(_activeClient) || _stream is null)
            throw new InvalidOperationException("尚无已接受的 TCP 客户端，请先调用 WaitForClient()。");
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

    private void DisconnectActiveClient()
    {
        _stream?.Dispose();
        _activeClient?.Dispose();
        _stream = null;
        _activeClient = null;
    }

    private void StopCore()
    {
        _acceptCancellation?.Cancel();
        _listener?.Stop();
        _acceptCancellation?.Dispose();
        _acceptCancellation = null;
        _listener = null;
        DisconnectActiveClient();
        while (_pendingClients.TryDequeue(out TcpClient? pending)) pending.Dispose();
        while (_clientAvailable.Wait(0)) { }
    }
}
