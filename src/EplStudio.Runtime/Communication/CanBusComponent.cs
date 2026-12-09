using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace EplStudio.Runtime.Communication;

public sealed class CanBusComponent : IDisposable
{
    private const uint PcanOk = 0;
    private const uint PcanReceiveQueueEmpty = 0x20;
    private readonly object _sync = new();
    private bool _isOpen;
    private bool _disposed;
    private ushort _channel = 0x51;
    private int _bitrateKbps = 500;
    private int _readTimeoutMs = 1000;

    public string Channel
    {
        get { lock (_sync) return GetChannelName(_channel); }
        set { lock (_sync) { EnsureClosedForConfiguration(); _channel = ParseChannel(value); } }
    }

    public int BitrateKbps
    {
        get { lock (_sync) return _bitrateKbps; }
        set { lock (_sync) { EnsureClosedForConfiguration(); _ = GetBitrateCode(value); _bitrateKbps = value; } }
    }

    public int ReadTimeoutMs
    {
        get { lock (_sync) return _readTimeoutMs; }
        set
        {
            lock (_sync)
            {
                EnsureClosedForConfiguration();
                if (value is < 1 or > 120_000) throw new ArgumentOutOfRangeException(nameof(ReadTimeoutMs), "CAN 接收超时必须在 1 到 120000 毫秒之间。");
                _readTimeoutMs = value;
            }
        }
    }

    public bool AllowTransmit { get; set; }
    public bool IsOpen { get { lock (_sync) return _isOpen; } }
    public uint LastId { get; private set; }
    public int LastLength { get; private set; }
    public bool LastIsExtended { get; private set; }
    public string LastDataHex { get; private set; } = string.Empty;

    public void Open()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_isOpen) return;
            uint status;
            try
            {
                status = PcanBasic.Initialize(_channel, GetBitrateCode(_bitrateKbps), 0, 0, 0);
            }
            catch (DllNotFoundException error)
            {
                throw new InvalidOperationException(
                    $"无法加载 PEAK PCAN-Basic 原生库。请安装 PEAK PCAN-Basic API/驱动，并确认 PCANBasic.dll 与 EplStudio 进程位数一致（当前 {(Environment.Is64BitProcess ? "64" : "32")} 位）。如果 DLL 安装在自定义目录，请将环境变量 PCAN_BASIC_DLL 设置为该 DLL 的完整路径。若 DLL 已存在仍报此错，通常是它的依赖项（例如 VC++ 运行库）缺失。详情：{error.Message}",
                    error);
            }
            catch (BadImageFormatException error)
            {
                throw new InvalidOperationException(
                    $"PCANBasic.dll 或其依赖项与 EplStudio 进程位数不匹配（当前 {(Environment.Is64BitProcess ? "64" : "32")} 位）。请安装匹配架构的 PEAK PCAN-Basic API/驱动。详情：{error.Message}",
                    error);
            }
            ThrowIfFailed(status, "初始化 CAN 通道");
            _isOpen = true;
        }
    }

    public void Close()
    {
        lock (_sync)
        {
            if (!_isOpen) return;
            uint status = PcanBasic.Uninitialize(_channel);
            ThrowIfFailed(status, "关闭 CAN 通道");
            _isOpen = false;
        }
    }

    public void SendFrame(uint id, string dataHex)
    {
        SendFrameCore(id, dataHex, extended: false);
    }

    public void SendExtendedFrame(uint id, string dataHex)
    {
        SendFrameCore(id, dataHex, extended: true);
    }

    public bool TryReceive()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureOpen();
            uint status = PcanBasic.Read(_channel, out PcanMessage message, IntPtr.Zero);
            if (status == PcanReceiveQueueEmpty) return false;
            ThrowIfFailed(status, "读取 CAN 帧");
            if (message.Length > 8) throw new InvalidDataException($"PCAN 驱动返回了无效的数据长度：{message.Length}。");

            LastId = message.Id;
            LastLength = message.Length;
            LastIsExtended = (message.MessageType & 0x02) != 0;
            LastDataHex = Convert.ToHexString(message.Data.AsSpan(0, message.Length));
            return true;
        }
    }

    public bool Receive()
    {
        var stopwatch = Stopwatch.StartNew();
        do
        {
            if (TryReceive()) return true;
            Thread.Sleep(1);
        }
        while (stopwatch.ElapsedMilliseconds < ReadTimeoutMs);
        return false;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            if (_isOpen)
            {
                uint status = PcanBasic.Uninitialize(_channel);
                ThrowIfFailed(status, "释放 CAN 通道");
                _isOpen = false;
            }
            _disposed = true;
        }
    }

    private void SendFrameCore(uint id, string dataHex, bool extended)
    {
        ArgumentNullException.ThrowIfNull(dataHex);
        uint maxId = extended ? 0x1FFFFFFFu : 0x7FFu;
        if (id > maxId) throw new ArgumentOutOfRangeException(nameof(id), $"{(extended ? "扩展" : "标准")} CAN ID 必须在 0 到 0x{maxId:X} 之间。");
        byte[] data = ParseData(dataHex);
        lock (_sync)
        {
            ThrowIfDisposed();
            if (!AllowTransmit) throw new InvalidOperationException("CAN 帧发送默认关闭；仅在确认连接的是隔离测试总线后，将 AllowTransmit 设为 true。");
            EnsureOpen();
            var message = new PcanMessage
            {
                MessageType = extended ? (byte)0x02 : (byte)0x00,
                Id = id,
                Length = checked((byte)data.Length),
                Data = new byte[8],
            };
            data.CopyTo(message.Data, 0);
            ThrowIfFailed(PcanBasic.Write(_channel, ref message), "发送 CAN 帧");
        }
    }

    private static byte[] ParseData(string dataHex)
    {
        string normalized = new(dataHex.Where(character => !char.IsWhiteSpace(character) && character is not (',' or '-' or ':')).ToArray());
        if (normalized.Length % 2 != 0) throw new FormatException("CAN 数据必须由完整的两位十六进制字节组成。");
        byte[] data = normalized.Length == 0 ? Array.Empty<byte>() : Convert.FromHexString(normalized);
        if (data.Length > 8) throw new ArgumentOutOfRangeException(nameof(dataHex), "经典 CAN 每帧最多包含 8 个数据字节。");
        return data;
    }

    private static ushort ParseChannel(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel)) throw new ArgumentException("PCAN 通道名称不能为空。", nameof(Channel));
        string value = channel.Trim().ToUpperInvariant();
        if (!value.StartsWith("PCAN_", StringComparison.Ordinal))
            throw new ArgumentException("通道名称必须使用 PCAN-Basic 标识，例如 PCAN_USBBUS1 或 PCAN_PCIBUS1。", nameof(Channel));
        string bus = value[5..];
        string prefix;
        int baseHandle;
        int maxIndex;
        if (bus.StartsWith("USBBUS", StringComparison.Ordinal)) { prefix = "USBBUS"; baseHandle = 0x50; maxIndex = 8; }
        else if (bus.StartsWith("PCIBUS", StringComparison.Ordinal)) { prefix = "PCIBUS"; baseHandle = 0x40; maxIndex = 8; }
        else if (bus.StartsWith("ISABUS", StringComparison.Ordinal)) { prefix = "ISABUS"; baseHandle = 0x20; maxIndex = 4; }
        else if (bus.StartsWith("PCCBUS", StringComparison.Ordinal)) { prefix = "PCCBUS"; baseHandle = 0x60; maxIndex = 1; }
        else if (bus.StartsWith("DNGBUS", StringComparison.Ordinal)) { prefix = "DNGBUS"; baseHandle = 0x30; maxIndex = 1; }
        else if (bus.StartsWith("LANBUS", StringComparison.Ordinal)) { prefix = "LANBUS"; baseHandle = 0x800; maxIndex = 32; }
        else throw new ArgumentException($"不支持的 PCAN 通道类型：{channel}。", nameof(Channel));

        string indexText = bus[prefix.Length..];
        if (!int.TryParse(indexText, out int index) || index < 1 || index > maxIndex)
            throw new ArgumentException($"PCAN 通道序号无效：{channel}。", nameof(Channel));
        return checked((ushort)(baseHandle + index));
    }

    private static string GetChannelName(ushort channel) => channel switch
    {
        >= 0x51 and <= 0x58 => $"PCAN_USBBUS{channel - 0x50}",
        >= 0x41 and <= 0x48 => $"PCAN_PCIBUS{channel - 0x40}",
        >= 0x21 and <= 0x24 => $"PCAN_ISABUS{channel - 0x20}",
        0x61 => "PCAN_PCCBUS1",
        0x31 => "PCAN_DNGBUS1",
        >= 0x801 and <= 0x820 => $"PCAN_LANBUS{channel - 0x800}",
        _ => throw new InvalidOperationException($"未知 PCAN 通道句柄：0x{channel:X}。"),
    };

    private static ushort GetBitrateCode(int bitrateKbps) => bitrateKbps switch
    {
        1000 => 0x0014,
        800 => 0x0016,
        500 => 0x001C,
        250 => 0x011C,
        125 => 0x031C,
        100 => 0x432F,
        50 => 0x472F,
        20 => 0x532F,
        10 => 0x672F,
        5 => 0x7F7F,
        _ => throw new ArgumentOutOfRangeException(nameof(bitrateKbps), "经典 CAN 波特率仅支持 5、10、20、50、100、125、250、500、800 或 1000 kbit/s。"),
    };

    private void EnsureClosedForConfiguration()
    {
        ThrowIfDisposed();
        if (_isOpen) throw new InvalidOperationException("CAN 通道打开期间不能修改配置；请先调用 Close()。");
    }

    private void EnsureOpen()
    {
        if (!_isOpen) throw new InvalidOperationException("CAN 通道尚未打开，请先调用 Open()。");
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static void ThrowIfFailed(uint status, string operation)
    {
        if (status != PcanOk) throw new InvalidOperationException($"{operation}失败（PCAN-Basic 状态码 0x{status:X8}）。请检查 PCAN-Basic 驱动、通道占用和设备连接。");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct PcanMessage
    {
        public byte MessageType;
        public uint Id;
        public byte Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] Data;
    }

    private static class PcanBasic
    {
        private const string Library = "PCANBasic.dll";

        static PcanBasic()
        {
            NativeLibrary.SetDllImportResolver(typeof(CanBusComponent).Assembly, ResolveLibrary);
        }

        private static IntPtr ResolveLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (!string.Equals(libraryName, Library, StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

            string? configuredPath = Environment.GetEnvironmentVariable("PCAN_BASIC_DLL");
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                string fullPath = Path.GetFullPath(configuredPath.Trim().Trim('"'));
                if (!File.Exists(fullPath))
                    throw new DllNotFoundException($"环境变量 PCAN_BASIC_DLL 指定的文件不存在：{fullPath}");
                return NativeLibrary.Load(fullPath);
            }

            string architectureDirectory = Environment.Is64BitProcess ? "Win64" : "Win32";
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.Combine(AppContext.BaseDirectory, Library),
                Path.Combine(AppContext.BaseDirectory, "runtimes", Environment.Is64BitProcess ? "win-x64" : "win-x86", "native", Library),
                Path.Combine(Environment.SystemDirectory, Library),
            };
            foreach (Environment.SpecialFolder folder in new[]
            {
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
            })
            {
                string root = Environment.GetFolderPath(folder);
                if (string.IsNullOrWhiteSpace(root)) continue;

                string apiDirectory = Path.Combine(root, "PEAK-System", "PCAN-Basic API");
                candidates.Add(Path.Combine(apiDirectory, Library));
                candidates.Add(Path.Combine(apiDirectory, architectureDirectory, Library));
                candidates.Add(Path.Combine(apiDirectory, Environment.Is64BitProcess ? "x64" : "x86", Library));
            }

            var loadErrors = new List<string>();
            foreach (string candidate in candidates)
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    return NativeLibrary.Load(candidate);
                }
                catch (DllNotFoundException error)
                {
                    loadErrors.Add($"{candidate}: 依赖项无法加载（{error.Message}）");
                }
                catch (BadImageFormatException error)
                {
                    loadErrors.Add($"{candidate}: DLL 位数不匹配或文件无效（{error.Message}）");
                }
            }

            if (loadErrors.Count > 0)
                throw new DllNotFoundException("找到 PCANBasic.dll，但加载失败：" + string.Join("；", loadErrors));

            string searchedPaths = string.Join(Environment.NewLine, candidates);
            throw new DllNotFoundException(
                $"未找到 PCANBasic.dll。已检查 EplStudio 应用目录、Windows 系统目录和 PEAK-System 常见安装目录：{Environment.NewLine}{searchedPaths}");
        }

        [DllImport(Library, EntryPoint = "CAN_Initialize", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        internal static extern uint Initialize(ushort channel, ushort bitrate, byte hardwareType, uint ioPort, ushort interrupt);

        [DllImport(Library, EntryPoint = "CAN_Uninitialize", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        internal static extern uint Uninitialize(ushort channel);

        [DllImport(Library, EntryPoint = "CAN_Write", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        internal static extern uint Write(ushort channel, ref PcanMessage message);

        [DllImport(Library, EntryPoint = "CAN_Read", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        internal static extern uint Read(ushort channel, out PcanMessage message, IntPtr timestamp);
    }
}
