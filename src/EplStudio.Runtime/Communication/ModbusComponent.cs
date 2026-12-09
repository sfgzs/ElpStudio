using System.Globalization;
using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using NModbus;
using NModbus.Data;
using NModbus.Device;
using NModbus.Serial;

namespace EplStudio.Runtime.Communication;

public sealed class ModbusComponent : IDisposable
{
    private static readonly string[] SupportedTransports = ["TCP", "UDP", "RTU"];
    private readonly object _sync = new();
    private readonly SlaveDataStore _dataStore = new();
    private string _connectionMode = "Client";
    private string _transportType = "TCP";
    private string _remoteAddress = "127.0.0.1";
    private int _port = 502;
    private int _timeoutMs = 3000;
    private byte _unitId = 1;
    private string _serialPortName = "COM1";
    private int _baudRate = 9600;
    private int _dataBits = 8;
    private string _parity = nameof(System.IO.Ports.Parity.None);
    private string _stopBits = nameof(System.IO.Ports.StopBits.One);
    private IModbusMaster? _master;
    private TcpClient? _tcpClient;
    private UdpClient? _udpClient;
    private SerialPort? _serialPort;
    private TcpListener? _tcpListener;
    private IModbusSlaveNetwork? _slaveNetwork;
    private CancellationTokenSource? _serverCancellation;
    private Task? _serverTask;
    private bool _isOpen;
    private bool _disposed;

    public string ConnectionMode
    {
        get { lock (_sync) return _connectionMode; }
        set { lock (_sync) { EnsureClosedForConfiguration(); _connectionMode = NormalizeChoice(value, "Client", "Server", nameof(ConnectionMode)); } }
    }

    public string TransportType
    {
        get { lock (_sync) return _transportType; }
        set { lock (_sync) { EnsureClosedForConfiguration(); _transportType = NormalizeChoice(value, SupportedTransports, nameof(TransportType)); } }
    }

    public string RemoteAddress
    {
        get { lock (_sync) return _remoteAddress; }
        set { lock (_sync) { EnsureClosedForConfiguration(); ArgumentException.ThrowIfNullOrWhiteSpace(value); _remoteAddress = value.Trim(); } }
    }

    public int Port
    {
        get { lock (_sync) return _port; }
        set { lock (_sync) { EnsureClosedForConfiguration(); if (value is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port), "Modbus 端口必须在 1 到 65535 之间。"); _port = value; } }
    }

    public int TimeoutMs
    {
        get { lock (_sync) return _timeoutMs; }
        set { lock (_sync) { EnsureClosedForConfiguration(); if (value is < 1 or > 120_000) throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "Modbus 超时必须在 1 到 120000 毫秒之间。"); _timeoutMs = value; } }
    }

    public byte UnitId
    {
        get { lock (_sync) return _unitId; }
        set { lock (_sync) { EnsureClosedForConfiguration(); ValidateUnitId(value); _unitId = value; } }
    }

    public string SerialPortName
    {
        get { lock (_sync) return _serialPortName; }
        set { lock (_sync) { EnsureClosedForConfiguration(); ArgumentException.ThrowIfNullOrWhiteSpace(value); _serialPortName = value.Trim(); } }
    }

    public int BaudRate
    {
        get { lock (_sync) return _baudRate; }
        set { lock (_sync) { EnsureClosedForConfiguration(); if (value is < 1 or > 4_000_000) throw new ArgumentOutOfRangeException(nameof(BaudRate), "波特率必须在 1 到 4000000 之间。"); _baudRate = value; } }
    }

    public int DataBits
    {
        get { lock (_sync) return _dataBits; }
        set { lock (_sync) { EnsureClosedForConfiguration(); if (value is < 5 or > 8) throw new ArgumentOutOfRangeException(nameof(DataBits), "数据位必须在 5 到 8 之间。"); _dataBits = value; } }
    }

    public string Parity
    {
        get { lock (_sync) return _parity; }
        set { lock (_sync) { EnsureClosedForConfiguration(); _parity = ParseEnum<System.IO.Ports.Parity>(value, nameof(Parity)).ToString(); } }
    }

    public string StopBits
    {
        get { lock (_sync) return _stopBits; }
        set { lock (_sync) { EnsureClosedForConfiguration(); System.IO.Ports.StopBits parsed = ParseEnum<System.IO.Ports.StopBits>(value, nameof(StopBits)); if (parsed == System.IO.Ports.StopBits.None) throw new ArgumentException("Modbus RTU 停止位不能为 None。", nameof(StopBits)); _stopBits = parsed.ToString(); } }
    }

    private bool _allowWrites;
    private string _lastError = string.Empty;

    public bool AllowWrites
    {
        get { lock (_sync) return _allowWrites; }
        set { lock (_sync) { ThrowIfDisposed(); _allowWrites = value; } }
    }

    public bool IsOpen { get { lock (_sync) return _isOpen; } }
    public string LastError { get { lock (_sync) return _lastError; } private set => _lastError = value; }

    public void Open()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_isOpen) return;
            try
            {
                if (_connectionMode == "Server") OpenServer();
                else OpenMaster();
                LastError = string.Empty;
            }
            catch
            {
                CloseCore();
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

    public ushort ReadHoldingRegister(ushort address) => ReadHoldingRegisters(address, 1)[0];

    public ushort ReadInputRegister(ushort address) => ReadInputRegisters(address, 1)[0];

    public bool ReadCoil(ushort address) => ReadCoils(address, 1)[0];

    public bool ReadDiscreteInput(ushort address) => ReadDiscreteInputs(address, 1)[0];

    public ushort[] ReadHoldingRegisters(ushort startAddress, ushort count)
    {
        ValidateRange(startAddress, count, 125, nameof(count));
        lock (_sync) return GetMaster().ReadHoldingRegisters(_unitId, startAddress, count);
    }

    public ushort[] ReadInputRegisters(ushort startAddress, ushort count)
    {
        ValidateRange(startAddress, count, 125, nameof(count));
        lock (_sync) return GetMaster().ReadInputRegisters(_unitId, startAddress, count);
    }

    public bool[] ReadCoils(ushort startAddress, ushort count)
    {
        ValidateRange(startAddress, count, 2000, nameof(count));
        lock (_sync) return GetMaster().ReadCoils(_unitId, startAddress, count);
    }

    public bool[] ReadDiscreteInputs(ushort startAddress, ushort count)
    {
        ValidateRange(startAddress, count, 2000, nameof(count));
        lock (_sync) return GetMaster().ReadInputs(_unitId, startAddress, count);
    }

    public void WriteSingleCoil(ushort address, bool value)
    {
        lock (_sync) { EnsureWritesAllowed(); GetMaster().WriteSingleCoil(_unitId, address, value); }
    }

    public void WriteSingleRegister(ushort address, ushort value)
    {
        lock (_sync) { EnsureWritesAllowed(); GetMaster().WriteSingleRegister(_unitId, address, value); }
    }

    public void WriteMultipleCoils(ushort startAddress, string values)
    {
        ArgumentNullException.ThrowIfNull(values);
        bool[] points = ParseList(values, token => token.ToLowerInvariant() switch
        {
            "1" or "true" or "on" => true,
            "0" or "false" or "off" => false,
            _ => throw new FormatException($"无效的线圈值“{token}”；请使用 1/0 或 true/false。"),
        });
        ValidateRange(startAddress, points.Length, 1968, nameof(values));
        lock (_sync) { EnsureWritesAllowed(); GetMaster().WriteMultipleCoils(_unitId, startAddress, points); }
    }

    public void WriteMultipleRegisters(ushort startAddress, string values)
    {
        ArgumentNullException.ThrowIfNull(values);
        ushort[] points = ParseList(values, token => ushort.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture));
        ValidateRange(startAddress, points.Length, 123, nameof(values));
        lock (_sync) { EnsureWritesAllowed(); GetMaster().WriteMultipleRegisters(_unitId, startAddress, points); }
    }

    public bool GetCoil(ushort address) { lock (_sync) { ThrowIfDisposed(); return ReadPoint(_dataStore.CoilDiscretes, address); } }
    public bool GetDiscreteInput(ushort address) { lock (_sync) { ThrowIfDisposed(); return ReadPoint(_dataStore.CoilInputs, address); } }
    public ushort GetHoldingRegister(ushort address) { lock (_sync) { ThrowIfDisposed(); return ReadPoint(_dataStore.HoldingRegisters, address); } }
    public ushort GetInputRegister(ushort address) { lock (_sync) { ThrowIfDisposed(); return ReadPoint(_dataStore.InputRegisters, address); } }

    public void SetCoil(ushort address, bool value) { lock (_sync) { ThrowIfDisposed(); WritePoint(_dataStore.CoilDiscretes, address, value); } }
    public void SetDiscreteInput(ushort address, bool value) { lock (_sync) { ThrowIfDisposed(); WritePoint(_dataStore.CoilInputs, address, value); } }
    public void SetHoldingRegister(ushort address, ushort value) { lock (_sync) { ThrowIfDisposed(); WritePoint(_dataStore.HoldingRegisters, address, value); } }
    public void SetInputRegister(ushort address, ushort value) { lock (_sync) { ThrowIfDisposed(); WritePoint(_dataStore.InputRegisters, address, value); } }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            CloseCore();
            _disposed = true;
        }
    }

    private void OpenMaster()
    {
        var factory = new ModbusFactory();
        switch (_transportType)
        {
            case "TCP":
                _tcpClient = new TcpClient();
                _tcpClient.ConnectAsync(_remoteAddress, _port).WaitAsync(TimeSpan.FromMilliseconds(_timeoutMs)).GetAwaiter().GetResult();
                _master = factory.CreateMaster(_tcpClient);
                break;
            case "UDP":
                _udpClient = new UdpClient();
                _udpClient.Client.ReceiveTimeout = _timeoutMs;
                _udpClient.Connect(_remoteAddress, _port);
                _master = factory.CreateMaster(_udpClient);
                break;
            case "RTU":
                _serialPort = CreateSerialPort();
                _serialPort.Open();
                _master = factory.CreateRtuMaster(_serialPort);
                break;
            default:
                throw new InvalidOperationException($"不支持的 Modbus 传输方式：{_transportType}。");
        }

        _master.Transport.ReadTimeout = _timeoutMs;
        _master.Transport.WriteTimeout = _timeoutMs;
        _master.Transport.Retries = 0;
        _isOpen = true;
    }

    private void OpenServer()
    {
        if (_transportType == "RTU" && _unitId == 0)
            throw new ArgumentOutOfRangeException(nameof(UnitId), "Modbus RTU 服务器单元 ID 必须在 1 到 247 之间。");

        var factory = new ModbusFactory();
        _serverCancellation = new CancellationTokenSource();
        try
        {
            switch (_transportType)
            {
                case "TCP":
                    _tcpListener = new TcpListener(ParseBindAddress(_remoteAddress), _port);
                    _slaveNetwork = factory.CreateSlaveNetwork(_tcpListener);
                    break;
                case "UDP":
                    _udpClient = new UdpClient(new IPEndPoint(ParseBindAddress(_remoteAddress), _port));
                    _slaveNetwork = factory.CreateSlaveNetwork(_udpClient);
                    break;
                case "RTU":
                    _serialPort = CreateSerialPort();
                    _serialPort.Open();
                    _slaveNetwork = factory.CreateRtuSlaveNetwork(_serialPort);
                    break;
                default:
                    throw new InvalidOperationException($"不支持的 Modbus 传输方式：{_transportType}。");
            }

            _slaveNetwork.AddSlave(factory.CreateSlave(_unitId, _dataStore));
            CancellationToken token = _serverCancellation.Token;
            _isOpen = true;
            _serverTask = _slaveNetwork.ListenAsync(token);
            _ = _serverTask.ContinueWith(task => RecordServerFailure(task, token), CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            if (_serverTask.IsFaulted) _serverTask.GetAwaiter().GetResult();
            if (_serverTask.IsCompleted) throw new InvalidOperationException("Modbus 服务器监听任务意外结束。");
        }
        catch
        {
            CloseCore();
            throw;
        }
    }

    private SerialPort CreateSerialPort() => new(_serialPortName, _baudRate, ParseEnum<System.IO.Ports.Parity>(_parity, nameof(Parity)), _dataBits,
        ParseEnum<System.IO.Ports.StopBits>(_stopBits, nameof(StopBits)))
    {
        ReadTimeout = _timeoutMs,
        WriteTimeout = _timeoutMs,
    };

    private void RecordServerFailure(Task task, CancellationToken token)
    {
        lock (_sync)
        {
            if (_disposed || !_isOpen || token.IsCancellationRequested) return;
            string error = task.Exception?.GetBaseException().Message ?? "Modbus 服务器意外停止。";
            CloseCore();
            LastError = error;
        }
    }

    private void CloseCore()
    {
        _isOpen = false;
        _serverCancellation?.Cancel();
        _master?.Dispose();
        _master = null;
        _slaveNetwork?.Dispose();
        _slaveNetwork = null;
        _tcpListener?.Stop();
        _tcpListener = null;
        _tcpClient?.Dispose();
        _tcpClient = null;
        _udpClient?.Dispose();
        _udpClient = null;
        _serialPort?.Dispose();
        _serialPort = null;
        _serverCancellation?.Dispose();
        _serverCancellation = null;
        _serverTask = null;
    }

    private IModbusMaster GetMaster()
    {
        ThrowIfDisposed();
        if (_connectionMode != "Client") throw new InvalidOperationException("当前 Modbus 组件处于服务器模式，不能执行主站读取或写入方法。");
        if (!_isOpen || _master is null) throw new InvalidOperationException("Modbus 主站尚未打开，请先调用 Open()。");
        return _master;
    }

    private void EnsureWritesAllowed()
    {
        ThrowIfDisposed();
        if (!_allowWrites) throw new InvalidOperationException("Modbus 写入默认关闭；仅在确认目标设备和寄存器地址安全后，显式设置 AllowWrites=true。");
    }

    private void EnsureClosedForConfiguration()
    {
        ThrowIfDisposed();
        if (_isOpen) throw new InvalidOperationException("Modbus 连接打开期间不能修改配置；请先调用 Close()。");
    }

    private static T ReadPoint<T>(PointSource<T> source, ushort address) where T : struct => source.ReadPoints(address, 1)[0];
    private static void WritePoint<T>(PointSource<T> source, ushort address, T value) where T : struct => source.WritePoints(address, [value]);

    private static T[] ParseList<T>(string text, Func<string, T> parse)
    {
        T[] result = text.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(parse).ToArray();
        if (result.Length == 0) throw new FormatException("Modbus 批量写入至少需要一个值。");
        return result;
    }

    private static void ValidateRange(ushort startAddress, int count, int maxCount, string parameterName)
    {
        if (count < 1 || count > maxCount || (long)startAddress + count > ushort.MaxValue + 1L)
            throw new ArgumentOutOfRangeException(parameterName, $"Modbus 数据数量必须是 1 到 {maxCount}，且地址范围不能超过 65535。");
    }

    private static void ValidateUnitId(byte unitId)
    {
        if (unitId is < 1 or > 247) throw new ArgumentOutOfRangeException(nameof(UnitId), "Modbus 单元 ID 必须在 1 到 247 之间。");
    }

    private static IPAddress ParseBindAddress(string address)
    {
        if (address == "0.0.0.0") return IPAddress.Any;
        if (IPAddress.TryParse(address, out IPAddress? parsed)) return parsed;
        throw new ArgumentException("服务器绑定地址必须是本地 IP 地址；使用 0.0.0.0 监听所有网卡。", nameof(RemoteAddress));
    }

    private static T ParseEnum<T>(string value, string parameterName) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value) || !Enum.TryParse(value, true, out T parsed) || !Enum.IsDefined(parsed))
            throw new ArgumentException($"无效的串行端口配置“{value}”。", parameterName);
        return parsed;
    }

    private static string NormalizeChoice(string value, string first, string second, string parameterName)
    {
        if (string.Equals(value?.Trim(), first, StringComparison.OrdinalIgnoreCase)) return first;
        if (string.Equals(value?.Trim(), second, StringComparison.OrdinalIgnoreCase)) return second;
        throw new ArgumentException($"{parameterName} 仅支持 {first} 或 {second}。", parameterName);
    }

    private static string NormalizeChoice(string value, string[] allowed, string parameterName)
    {
        string? match = allowed.FirstOrDefault(option => string.Equals(option, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ArgumentException($"{parameterName} 仅支持：{string.Join("、", allowed)}。", parameterName);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
