using System.IO.Ports;
using System.Text;

namespace EplStudio.Runtime.Communication;

public sealed class SerialPortComponent : IDisposable
{
    private readonly object _sync = new();
    private SerialPort? _port;
    private bool _disposed;
    private string _portName = "COM1";
    private int _baudRate = 9600;
    private int _dataBits = 8;
    private string _parity = nameof(System.IO.Ports.Parity.None);
    private string _stopBits = nameof(System.IO.Ports.StopBits.One);
    private string _handshake = nameof(System.IO.Ports.Handshake.None);
    private int _readTimeoutMs = 1000;
    private int _writeTimeoutMs = 1000;
    private string _newLine = "\r\n";
    private string _encodingName = "UTF-8";
    private bool _dtrEnable;
    private bool _rtsEnable;

    public event EventHandler? DataReceived;

    public string PortName { get => GetSetting(ref _portName); set => SetSetting(ref _portName, value); }
    public int BaudRate { get => GetSetting(ref _baudRate); set => SetSetting(ref _baudRate, value); }
    public int DataBits { get => GetSetting(ref _dataBits); set => SetSetting(ref _dataBits, value); }
    public string Parity { get => GetSetting(ref _parity); set => SetSetting(ref _parity, value); }
    public string StopBits { get => GetSetting(ref _stopBits); set => SetSetting(ref _stopBits, value); }
    public string Handshake { get => GetSetting(ref _handshake); set => SetSetting(ref _handshake, value); }
    public int ReadTimeoutMs { get => GetSetting(ref _readTimeoutMs); set => SetSetting(ref _readTimeoutMs, value); }
    public int WriteTimeoutMs { get => GetSetting(ref _writeTimeoutMs); set => SetSetting(ref _writeTimeoutMs, value); }
    public string NewLine { get => GetSetting(ref _newLine); set => SetSetting(ref _newLine, value); }
    public string EncodingName { get => GetSetting(ref _encodingName); set => SetSetting(ref _encodingName, value); }
    public bool DtrEnable { get => GetSetting(ref _dtrEnable); set => SetSetting(ref _dtrEnable, value); }
    public bool RtsEnable { get => GetSetting(ref _rtsEnable); set => SetSetting(ref _rtsEnable, value); }

    public bool IsOpen
    {
        get
        {
            lock (_sync) return _port?.IsOpen == true;
        }
    }

    public int BytesToRead
    {
        get
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                return GetOpenPort().BytesToRead;
            }
        }
    }

    public string AvailablePortNames => string.Join(Environment.NewLine, AvailablePortNamesArray);
    public string[] AvailablePortNamesArray => SerialPort.GetPortNames()
        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public void Open()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_port?.IsOpen == true) return;

            ValidateSettings();
            if (!Enum.TryParse(_parity, ignoreCase: true, out System.IO.Ports.Parity parity) || !Enum.IsDefined(parity))
                throw new ArgumentException($"无效的串口校验方式：{_parity}", nameof(Parity));
            if (!Enum.TryParse(_stopBits, ignoreCase: true, out System.IO.Ports.StopBits stopBits) || !Enum.IsDefined(stopBits) || stopBits == System.IO.Ports.StopBits.None)
                throw new ArgumentException($"无效的串口停止位：{_stopBits}", nameof(StopBits));
            if (!Enum.TryParse(_handshake, ignoreCase: true, out System.IO.Ports.Handshake handshake) || !Enum.IsDefined(handshake))
                throw new ArgumentException($"无效的串口流控制方式：{_handshake}", nameof(Handshake));
            if (_rtsEnable && handshake is (System.IO.Ports.Handshake.RequestToSend or System.IO.Ports.Handshake.RequestToSendXOnXOff))
                throw new ArgumentException("启用 RTS 流控制时不能同时手动启用 RTS。", nameof(RtsEnable));

            Encoding encoding = Encoding.GetEncoding(_encodingName);
            var port = new System.IO.Ports.SerialPort(_portName, _baudRate, parity, _dataBits, stopBits)
            {
                Handshake = handshake,
                ReadTimeout = _readTimeoutMs,
                WriteTimeout = _writeTimeoutMs,
                NewLine = _newLine,
                Encoding = encoding,
                DtrEnable = _dtrEnable,
                RtsEnable = _rtsEnable,
            };
            port.DataReceived += OnPortDataReceived;
            _port = port;
            try
            {
                port.Open();
            }
            catch
            {
                _port = null;
                port.DataReceived -= OnPortDataReceived;
                port.Dispose();
                throw;
            }
        }
    }

    public void Close()
    {
        lock (_sync)
        {
            if (_disposed) return;
            CloseCore();
        }
    }

    public void WriteText(string text)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            GetOpenPort().Write(text ?? string.Empty);
        }
    }

    public void WriteLine(string text)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            GetOpenPort().WriteLine(text ?? string.Empty);
        }
    }

    public string ReadExistingText()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return GetOpenPort().ReadExisting();
        }
    }

    public string ReadLine()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return GetOpenPort().ReadLine();
        }
    }

    public void SendHex(string hexText)
    {
        ArgumentNullException.ThrowIfNull(hexText);
        string normalized = new(hexText.Where(character => !char.IsWhiteSpace(character) && character is not (',' or '-' or ':')).ToArray());
        if (normalized.Length == 0 || normalized.Length % 2 != 0)
            throw new FormatException("十六进制数据不能为空，并且必须由完整的两位字节组成。");
        byte[] bytes = Convert.FromHexString(normalized);
        lock (_sync)
        {
            ThrowIfDisposed();
            GetOpenPort().Write(bytes, 0, bytes.Length);
        }
    }

    public string ReceiveHex()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            SerialPort port = GetOpenPort();
            int available = port.BytesToRead;
            if (available == 0) return string.Empty;
            byte[] buffer = new byte[available];
            int bytesRead = port.Read(buffer, 0, buffer.Length);
            return Convert.ToHexString(buffer, 0, bytesRead);
        }
    }

    public void ClearInputBuffer()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            GetOpenPort().DiscardInBuffer();
        }
    }

    public void ClearOutputBuffer()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            GetOpenPort().DiscardOutBuffer();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            CloseCore();
            _disposed = true;
        }
    }

    private T GetSetting<T>(ref T value)
    {
        lock (_sync) return value;
    }

    private void SetSetting<T>(ref T field, T value)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_port?.IsOpen == true)
                throw new InvalidOperationException("串口打开期间不能修改配置；请先调用 Close()。");
            field = value;
        }
    }

    private void ValidateSettings()
    {
        if (string.IsNullOrWhiteSpace(_portName)) throw new ArgumentException("串口名称不能为空。", nameof(PortName));
        if (_baudRate is < 1 or > 4_000_000) throw new ArgumentOutOfRangeException(nameof(BaudRate), "波特率必须在 1 到 4000000 之间。");
        if (_dataBits is < 5 or > 8) throw new ArgumentOutOfRangeException(nameof(DataBits), "数据位必须在 5 到 8 之间。");
        if (_readTimeoutMs is < 1 or > 120_000) throw new ArgumentOutOfRangeException(nameof(ReadTimeoutMs), "读取超时必须在 1 到 120000 毫秒之间。");
        if (_writeTimeoutMs is < 1 or > 120_000) throw new ArgumentOutOfRangeException(nameof(WriteTimeoutMs), "写入超时必须在 1 到 120000 毫秒之间。");
        if (string.IsNullOrEmpty(_newLine)) throw new ArgumentException("文本行结束符不能为空。", nameof(NewLine));
        if (string.IsNullOrWhiteSpace(_encodingName)) throw new ArgumentException("文本编码名称不能为空。", nameof(EncodingName));
    }

    private SerialPort GetOpenPort() => _port?.IsOpen == true
        ? _port
        : throw new InvalidOperationException("串口尚未打开，请先调用 Open()。");

    private void OnPortDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        lock (_sync)
        {
            if (_disposed || _port?.IsOpen != true) return;
        }
        DataReceived?.Invoke(this, EventArgs.Empty);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private void CloseCore()
    {
        SerialPort? port = _port;
        _port = null;
        if (port is null) return;
        port.DataReceived -= OnPortDataReceived;
        try
        {
            if (port.IsOpen) port.Close();
        }
        finally
        {
            port.Dispose();
        }
    }
}
