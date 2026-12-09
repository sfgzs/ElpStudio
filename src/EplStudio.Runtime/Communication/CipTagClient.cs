#nullable disable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EplStudio.Runtime.Communication
{
    public class CipTransportException : Exception
    {
        public CipTransportException(string message) : base(message) { }
        public CipTransportException(string message, Exception inner) : base(message, inner) { }
    }

    public sealed class CipTagClient : IDisposable
    {
        private const ushort RegisterSessionCommand = 0x0065;
        private const ushort UnregisterSessionCommand = 0x0066;
        private const ushort SendRrDataCommand = 0x006F;
        private const ushort NullAddressItem = 0x0000;
        private const ushort UnconnectedDataItem = 0x00B2;
        private const byte UnconnectedSendService = 0x52;
        private const int UnconnectedSendOverhead = 14;
        private const ushort ReadTagService = 0x4C;
        private const ushort WriteTagService = 0x4D;
        public const ushort BoolType = 0x00C1;
        public const ushort ByteType = 0x00C2;
        public const ushort SintType = ByteType;
        public const ushort IntType = 0x00C3;
        public const ushort UInt16Type = IntType;
        public const ushort DintType = 0x00C4;
        public const ushort Int64Type = 0x00C5;
        public const ushort RealType = 0x00CA;
        public const ushort StringType = 0x00D0;
        public const ushort StructureType = 0x00CC;
        private const int EncapsulationHeaderSize = 24;

        private readonly TcpClient _tcpClient;
        private readonly NetworkStream _stream;
        private readonly object _sync = new object();
        private readonly IPEndPoint _remote;
        private uint _sessionHandle;
        private bool _disposed;
        private bool _faulted;

        public int TimeoutMs { get; set; } = 3000;

        public bool IsConnected
        {
            get
            {
                lock (_sync) return !_disposed && !_faulted && _tcpClient.Connected;
            }
        }

        public CipTagClient(IPEndPoint remote, int timeoutMs = 3000)
        {
            if (timeoutMs is < 100 or > 60000)
                throw new ArgumentOutOfRangeException(nameof(timeoutMs), "超时时间必须在 100 到 60000 毫秒之间");
            _remote = remote ?? throw new ArgumentNullException(nameof(remote));
            TimeoutMs = timeoutMs;
            _tcpClient = new TcpClient(remote.AddressFamily) { NoDelay = true };

            IAsyncResult connect;
            try
            {
                connect = _tcpClient.BeginConnect(remote.Address, remote.Port, null, null);
            }
            catch (Exception ex)
            {
                _tcpClient.Close();
                throw new CipTransportException($"无法连接 EtherNet/IP PLC：{remote}；{ex.Message}", ex);
            }

            try
            {
                if (!connect.AsyncWaitHandle.WaitOne(TimeoutMs))
                    throw new CipTransportException($"EtherNet/IP 连接超时：{remote}");
                _tcpClient.EndConnect(connect);
            }
            catch (Exception ex)
            {
                _tcpClient.Close();
                if (ex is CipTransportException) throw;
                throw new CipTransportException($"无法连接 EtherNet/IP PLC：{remote}；{ex.Message}", ex);
            }
            finally
            {
                connect.AsyncWaitHandle.Close();
            }

            // GetStream / RegisterSession 任一失败都必须关闭底层 socket：
            // 否则"TCP 能连但 CIP 会话失败"的重连（设备掉线/重启时最常见）每次都会
            // 泄漏一个 TcpClient，长时间断线状态下最终耗尽句柄/端口并导致进程崩溃。
            try
            {
                _stream = _tcpClient.GetStream();
                _stream.ReadTimeout = TimeoutMs;
                _stream.WriteTimeout = TimeoutMs;
                RegisterSession();
            }
            catch
            {
                _tcpClient.Close();
                throw;
            }
        }

        /// <summary>
        /// 读取"逻辑位"标签：接受 BOOL / SINT / INT 类型（非零即 TRUE）。
        /// 部分 PLC 的 EtherNet/IP 实现会把 D 区位映射的 BOOL 符号按 SINT/INT 服务，
        /// 放宽类型判定后无论 PLC 按哪种整型服务都不会误报"类型不符"。
        /// </summary>
        public bool ReadBoolTag(string tag)
        {
            TagValue value = ReadTag(tag);
            if (value.Type != BoolType && value.Type != SintType && value.Type != IntType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 BOOL/SINT/INT，实际 0x{value.Type:X4}");
            if (value.Data.Length < 1)
                throw new InvalidDataException($"标签 {tag} 的 BOOL 响应没有数据");
            foreach (var b in value.Data)
                if (b != 0) return true;
            return false;
        }

        public byte ReadByteTag(string tag)
        {
            TagValue value = ReadTag(tag);
            EnsureTagType(tag, value, ByteType, "BYTE/SINT");
            EnsureDataLength(tag, value.Data, 1, "BYTE/SINT");
            return value.Data[0];
        }

        public sbyte ReadSInt8Tag(string tag)
        {
            TagValue value = ReadTag(tag);
            EnsureTagType(tag, value, SintType, "SINT");
            EnsureDataLength(tag, value.Data, 1, "SINT");
            return unchecked((sbyte)value.Data[0]);
        }

        public short ReadInt16Tag(string tag)
        {
            TagValue value = ReadTag(tag);
            if (value.Type != IntType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 INT (0x{IntType:X4})，实际 0x{value.Type:X4}");
            if (value.Data.Length < 2)
                throw new InvalidDataException($"标签 {tag} 的 INT 响应长度不足");
            return unchecked((short)(value.Data[0] | (value.Data[1] << 8)));
        }

        public ushort ReadUInt16Tag(string tag)
        {
            TagValue value = ReadTag(tag);
            EnsureTagType(tag, value, UInt16Type, "UINT/INT");
            EnsureDataLength(tag, value.Data, 2, "UINT/INT");
            return ReadUInt16(value.Data, 0);
        }

        public int ReadInt32Tag(string tag)
        {
            TagValue value = ReadTag(tag);
            if (value.Type != DintType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 DINT (0x{DintType:X4})，实际 0x{value.Type:X4}");
            if (value.Data.Length < 4)
                throw new InvalidDataException($"标签 {tag} 的 DINT 响应长度不足");
            return ReadInt32(value.Data, 0);
        }

        public long ReadInt64Tag(string tag)
        {
            TagValue value = ReadTag(tag);
            EnsureTagType(tag, value, Int64Type, "LINT");
            EnsureDataLength(tag, value.Data, 8, "LINT");
            ulong bits = 0;
            for (int i = 0; i < 8; i++) bits |= (ulong)value.Data[i] << (8 * i);
            return unchecked((long)bits);
        }

        public float ReadSingleTag(string tag)
        {
            TagValue value = ReadTag(tag);
            if (value.Type != RealType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 REAL (0x{RealType:X4})，实际 0x{value.Type:X4}");
            if (value.Data.Length < 4)
                throw new InvalidDataException($"标签 {tag} 的 REAL 响应长度不足");
            return BitConverter.Int32BitsToSingle(ReadInt32(value.Data, 0));
        }

        public string ReadStringTag(string tag) => ReadStringTag(tag, Encoding.UTF8);

        public string ReadStringTag(string tag, string encodingName) => ReadStringTag(tag, GetStrictEncoding(encodingName));

        public string ReadStringTag(string tag, Encoding encoding)
        {
            if (encoding == null) throw new ArgumentNullException(nameof(encoding));
            TagValue value = ReadTag(tag);
            Encoding strictEncoding = GetStrictEncoding(encoding);
            if (value.Type == StringType)
            {
                if (value.Data.Length < 2)
                    throw new InvalidDataException($"标签 {tag} 的 CIP STRING 响应缺少 16 位长度前缀。");
                int stringByteLength = ReadUInt16(value.Data, 0);
                if (stringByteLength > value.Data.Length - 2)
                    throw new InvalidDataException($"标签 {tag} 的 CIP STRING 长度 {stringByteLength} 超出响应数据范围。");
                return strictEncoding.GetString(value.Data, 2, stringByteLength);
            }
            if (value.Type != StructureType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 Logix STRING (0x{StructureType:X4})，实际 0x{value.Type:X4}");
            if (value.Data.Length < 6)
                throw new InvalidDataException($"标签 {tag} 的 STRING 结构不足 6 字节（结构句柄、LEN、DATA）。");

            int byteLength = ReadInt32(value.Data, 2);
            if (byteLength < 0 || byteLength > value.Data.Length - 6)
                throw new InvalidDataException($"标签 {tag} 的 STRING LEN={byteLength} 超出 DATA 缓冲区范围。");
            return strictEncoding.GetString(value.Data, 6, byteLength);
        }

        /// <summary>
        /// 为 True 时布尔位按 16 位 INT（0/1）读写。适用于 PLC 拒绝 CIP 位级写
        /// （对 D 区位映射的 BOOL 符号回 0x1F 无效成员 ID）的场景：
        /// 开启时 PLC 侧对应触发符号必须已改为 INT 类型（值 0/1）。
        /// </summary>
        public bool BoolAsInt { get; set; }

        public bool AllowWrites { get; set; }

        public void WriteBoolTag(string tag, bool value)
        {
            if (!AllowWrites)
                throw new InvalidOperationException("写入操作默认已禁用；请显式将 AllowWrites 设为 true 后再写入 PLC。");

            if (BoolAsInt)
            {
                WriteTag(tag, IntType, new[] { value ? (byte)1 : (byte)0, (byte)0 });
                return;
            }

            TagValue current = ReadTag(tag);
            switch (current.Type)
            {
                case BoolType:
                    WriteTag(tag, BoolType, new[] { value ? (byte)1 : (byte)0 });
                    break;
                case SintType:
                    WriteTag(tag, SintType, new[] { value ? (byte)1 : (byte)0 });
                    break;
                case IntType:
                    WriteTag(tag, IntType, new[] { value ? (byte)1 : (byte)0, (byte)0 });
                    break;
                default:
                    throw new InvalidDataException($"标签 {tag} 类型 0x{current.Type:X4} 不支持 BOOL 写入；请使用 BOOL、SINT 或 INT 标签。");
            }
        }

        public void WriteByteTag(string tag, byte value) => WriteTag(tag, ByteType, new[] { value });

        public void WriteSInt8Tag(string tag, sbyte value) =>
            WriteTag(tag, SintType, new[] { unchecked((byte)value) });

        public void WriteInt16Tag(string tag, short value)
        {
            WriteTag(tag, IntType, new[] { (byte)value, (byte)(value >> 8) });
        }

        public void WriteUInt16Tag(string tag, ushort value) =>
            WriteTag(tag, UInt16Type, new[] { (byte)value, (byte)(value >> 8) });

        public void WriteInt32Tag(string tag, int value) =>
            WriteTag(tag, DintType, new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) });

        public void WriteInt64Tag(string tag, long value)
        {
            ulong bits = unchecked((ulong)value);
            var data = new byte[8];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(bits >> (8 * i));
            WriteTag(tag, Int64Type, data);
        }

        public void WriteSingleTag(string tag, float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            WriteTag(tag, RealType, new[] { (byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24) });
        }

        public void WriteStringTag(string tag, string value) => WriteStringTagCore(tag, value, Encoding.UTF8, null);

        public void WriteStringTag(string tag, string value, string encodingName) =>
            WriteStringTagCore(tag, value, GetStrictEncoding(encodingName), null);

        public void WriteStringTag(string tag, string value, string encodingName, int maxByteLength) =>
            WriteStringTagCore(tag, value, GetStrictEncoding(encodingName), maxByteLength);

        public void WriteStringTag(string tag, string value, Encoding encoding) =>
            WriteStringTagCore(tag, value, encoding, null);

        public void WriteStringTag(string tag, string value, Encoding encoding, int maxByteLength) =>
            WriteStringTagCore(tag, value, encoding, maxByteLength);

        private void WriteStringTagCore(string tag, string value, Encoding encoding, int? maxByteLength)
        {
            if (!AllowWrites)
                throw new InvalidOperationException("写入操作默认已禁用；请显式将 AllowWrites 设为 true 后再写入 PLC。");
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (encoding == null) throw new ArgumentNullException(nameof(encoding));
            if (maxByteLength.HasValue && maxByteLength.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(maxByteLength), "字符串最大字节数不能为负数。");
            Encoding strictEncoding = GetStrictEncoding(encoding);
            byte[] data = strictEncoding.GetBytes(value);
            TagValue current = ReadTag(tag);

            if (current.Type == StringType)
            {
                if (!maxByteLength.HasValue)
                    throw new InvalidOperationException($"标签 {tag} 的 CIP STRING 响应不包含缓冲区容量；写入时请显式传入 maxByteLength。");
                int capacity = maxByteLength.Value;
                if (data.Length > capacity)
                    throw new ArgumentOutOfRangeException(nameof(value), $"编码后字符串长度 {data.Length} 超出指定容量 {capacity} 字节。");
                if (capacity > ushort.MaxValue || data.Length > ushort.MaxValue)
                    throw new ArgumentOutOfRangeException(nameof(value), "CIP STRING 容量和编码后长度不得超过 16 位长度限制。");
                var cipStringData = new byte[2 + capacity];
                cipStringData[0] = (byte)data.Length;
                cipStringData[1] = (byte)(data.Length >> 8);
                data.CopyTo(cipStringData, 2);
                WriteTag(tag, StringType, cipStringData);
                return;
            }
            if (current.Type != StructureType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 Logix STRING (0x{StructureType:X4})，实际 0x{current.Type:X4}");
            if (current.Data.Length < 6)
                throw new InvalidDataException($"标签 {tag} 的 STRING 结构不足 6 字节（结构句柄、LEN、DATA）。");
            int structureCapacity = current.Data.Length - 6;
            int maximum = maxByteLength ?? structureCapacity;
            if (data.Length > structureCapacity || data.Length > maximum)
                throw new ArgumentOutOfRangeException(nameof(value), $"编码后字符串长度 {data.Length} 超出 PLC STRING DATA 容量 {Math.Min(structureCapacity, maximum)} 字节。");
            if (data.Length > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(value), "编码后字符串长度超过 CIP 单次写入的元素数限制。");

            WriteStringDataAndLength(tag, data, structureCapacity > 0);
        }

        private void WriteStringDataAndLength(string tag, byte[] data, bool canWriteEmptySentinel = true)
        {
            if (data.Length > 0)
                WriteTag(tag + ".DATA[0]", ByteType, data, checked((ushort)data.Length));
            else if (canWriteEmptySentinel)
                WriteTag(tag + ".DATA[0]", ByteType, new byte[] { 0 }, 1);
            WriteTag(tag + ".LEN", DintType, new[] { (byte)data.Length, (byte)(data.Length >> 8), (byte)(data.Length >> 16), (byte)(data.Length >> 24) });
        }

        /// <summary>
        /// 读取 Logix 符号地址或连续的多个标签元素，返回 PLC 的 CIP 类型码和原始小端序数据。
        /// 地址支持程序作用域、成员和数组下标；厂商自定义地址前缀不支持。
        /// </summary>
        public TagValue ReadTag(string tag, ushort elementCount = 1)
        {
            if (elementCount == 0)
                throw new ArgumentOutOfRangeException(nameof(elementCount), "读取元素数量必须大于 0");

            List<byte> request = BuildTagRequest(ReadTagService, tag);
            WriteUInt16(request, elementCount);
            byte[] response = SendCipRequest(request.ToArray());
            byte[] data = ParseCipResponse(response, (byte)(ReadTagService | 0x80));
            if (data.Length < 2)
                throw new InvalidDataException($"标签 {tag} 的 CIP 读取响应缺少类型码");
            ushort type = ReadUInt16(data, 0);
            var value = new byte[data.Length - 2];
            Buffer.BlockCopy(data, 2, value, 0, value.Length);
            return new TagValue(type, value);
        }

        /// <summary>
        /// 向 Logix 符号地址写入原始数据。地址支持程序作用域、成员和数组下标。
        /// 自定义通讯逻辑可使用公开的 CIP 类型常量或 PLC 专用类型码。
        /// </summary>
        public void WriteTag(string tag, ushort type, byte[] value, ushort elementCount = 1)
        {
            if (!AllowWrites)
                throw new InvalidOperationException("写入操作默认已禁用；请显式将 AllowWrites 设为 true 后再写入 PLC。");
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (elementCount == 0)
                throw new ArgumentOutOfRangeException(nameof(elementCount), "写入元素数量必须大于 0");

            List<byte> request = BuildTagRequest(WriteTagService, tag);
            if (request.Count + 4 + value.Length > ushort.MaxValue - 16 - UnconnectedSendOverhead)
                throw new ArgumentOutOfRangeException(nameof(value), "CIP 写入数据超过 EtherNet/IP 单包长度限制");
            WriteUInt16(request, type);
            WriteUInt16(request, elementCount);
            request.AddRange(value);
            byte[] response = SendCipRequest(request.ToArray());
            ParseCipResponse(response, (byte)(WriteTagService | 0x80));
        }

        private static List<byte> BuildTagRequest(ushort service, string tag)
        {
            byte[] path = LogixTagPath.Build(tag);
            var request = new List<byte>(path.Length + 1) { (byte)service };
            request.AddRange(path);
            return request;
        }

        private void RegisterSession()
        {
            byte[] request = BuildEncapsulationPacket(RegisterSessionCommand, 0,
                new byte[] { 0x01, 0x00, 0x00, 0x00 });
            EncapsulationResponse response = Exchange(request, RegisterSessionCommand);
            if (response.Status != 0)
                throw new CipTransportException($"EtherNet/IP 注册会话失败：状态 0x{response.Status:X8}");
            if (response.SessionHandle == 0)
                throw new CipTransportException("EtherNet/IP PLC 返回了空会话句柄");
            _sessionHandle = response.SessionHandle;
        }

        private byte[] SendCipRequest(byte[] cipRequest)
        {
            if (cipRequest.Length > ushort.MaxValue - 16 - UnconnectedSendOverhead)
                throw new ArgumentOutOfRangeException(nameof(cipRequest), "CIP 请求超过 EtherNet/IP 单包长度限制");

            byte[] unconnectedSend = BuildUnconnectedSendRequest(cipRequest);
            var payload = new List<byte>();
            WriteUInt32(payload, 0);
            WriteUInt16(payload, 0);
            WriteUInt16(payload, 2);
            WriteUInt16(payload, NullAddressItem);
            WriteUInt16(payload, 0);
            WriteUInt16(payload, UnconnectedDataItem);
            WriteUInt16(payload, checked((ushort)unconnectedSend.Length));
            payload.AddRange(unconnectedSend);

            byte[] request = BuildEncapsulationPacket(SendRrDataCommand, _sessionHandle, payload.ToArray());
            EncapsulationResponse response = Exchange(request, SendRrDataCommand);
            if (response.Status != 0)
                throw new CipTransportException($"EtherNet/IP SendRRData 失败：状态 0x{response.Status:X8}（{DescribeEncapsulationStatus(response.Status)}）");
            return ExtractCipResponse(response.Payload);
        }

        private static byte[] BuildUnconnectedSendRequest(byte[] cipRequest)
        {
            var request = new List<byte>(cipRequest.Length + UnconnectedSendOverhead)
            {
                UnconnectedSendService, 0x02, 0x20, 0x06, 0x24, 0x01, 0x0A, 0xF0,
            };
            WriteUInt16(request, checked((ushort)cipRequest.Length));
            request.AddRange(cipRequest);
            request.AddRange(new byte[] { 0x01, 0x00, 0x01, 0x00 });
            return request.ToArray();
        }

        private static string DescribeEncapsulationStatus(uint status) => status switch
        {
            0x00000001 => "无效或不支持的封装命令",
            0x00000002 => "封装层内存不足",
            0x00000003 => "封装请求数据不正确",
            0x00000064 => "会话句柄无效",
            0x00000065 => "封装数据长度无效",
            0x00000069 => "不支持的封装协议版本",
            _ => "未知封装状态",
        };

        private EncapsulationResponse Exchange(byte[] request, ushort expectedCommand)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                try
                {
                    _stream.Write(request, 0, request.Length);
                    byte[] header = ReadExactly(_stream, EncapsulationHeaderSize);
                    ushort command = ReadUInt16(header, 0);
                    ushort length = ReadUInt16(header, 2);
                    uint session = ReadUInt32(header, 4);
                    uint status = ReadUInt32(header, 8);
                    if (command != expectedCommand)
                        throw new CipTransportException($"EtherNet/IP 响应命令不匹配：期望 0x{expectedCommand:X4}，实际 0x{command:X4}");
                    if (expectedCommand != RegisterSessionCommand && session != _sessionHandle)
                        throw new CipTransportException("EtherNet/IP 响应会话句柄不匹配");
                    return new EncapsulationResponse(session, status, ReadExactly(_stream, length));
                }
                catch (CipTransportException)
                {
                    MarkFaulted();
                    throw;
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                {
                    MarkFaulted();
                    throw new CipTransportException($"EtherNet/IP 通信失败：{_remote}；{ex.Message}", ex);
                }
            }
        }

        private static byte[] BuildEncapsulationPacket(ushort command, uint session, byte[] payload)
        {
            if (payload.Length > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(payload));
            var packet = new List<byte>(EncapsulationHeaderSize + payload.Length);
            WriteUInt16(packet, command);
            WriteUInt16(packet, (ushort)payload.Length);
            WriteUInt32(packet, session);
            WriteUInt32(packet, 0);
            for (int i = 0; i < 8; i++) packet.Add(0);
            WriteUInt32(packet, 0);
            packet.AddRange(payload);
            return packet.ToArray();
        }

        private static byte[] ExtractCipResponse(byte[] payload)
        {
            if (payload.Length < 8)
                throw new InvalidDataException("EtherNet/IP CPF 响应过短");

            ushort itemCount = ReadUInt16(payload, 6);
            int offset = 8;
            for (int i = 0; i < itemCount; i++)
            {
                if (offset + 4 > payload.Length)
                    throw new InvalidDataException("EtherNet/IP CPF 项目头不完整");
                ushort type = ReadUInt16(payload, offset);
                ushort length = ReadUInt16(payload, offset + 2);
                offset += 4;
                if (offset + length > payload.Length)
                    throw new InvalidDataException("EtherNet/IP CPF 项目长度超出响应范围");
                if (type == UnconnectedDataItem)
                {
                    var cip = new byte[length];
                    Buffer.BlockCopy(payload, offset, cip, 0, length);
                    return cip;
                }
                offset += length;
            }
            throw new InvalidDataException("EtherNet/IP 响应中没有 Unconnected Data 项");
        }

        private static byte[] ParseCipResponse(byte[] response, byte expectedService)
        {
            if (response.Length < 4)
                throw new InvalidDataException("CIP 响应过短");
            if (response[0] != expectedService)
                throw new InvalidDataException($"CIP 响应服务不匹配：期望 0x{expectedService:X2}，实际 0x{response[0]:X2}");

            byte generalStatus = response[2];
            byte additionalStatusWords = response[3];
            int dataOffset = 4 + additionalStatusWords * 2;
            if (dataOffset > response.Length)
                throw new InvalidDataException("CIP 附加状态长度超出响应范围");
            if (generalStatus != 0)
            {
                ushort extended = additionalStatusWords > 0 ? ReadUInt16(response, 4) : (ushort)0;
                throw new InvalidDataException($"CIP 服务错误：状态 0x{generalStatus:X2}，扩展状态 0x{extended:X4}");
            }

            var data = new byte[response.Length - dataOffset];
            Buffer.BlockCopy(response, dataOffset, data, 0, data.Length);
            return data;
        }

        private static byte[] ReadExactly(Stream stream, int length)
        {
            var buffer = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int read = stream.Read(buffer, offset, length - offset);
                if (read == 0)
                    throw new EndOfStreamException("EtherNet/IP TCP 连接已关闭");
                offset += read;
            }
            return buffer;
        }

        private static ushort ReadUInt16(byte[] data, int offset) =>
            (ushort)(data[offset] | (data[offset + 1] << 8));

        private static int ReadInt32(byte[] data, int offset) =>
            data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24);

        private static void EnsureTagType(string tag, TagValue value, ushort expectedType, string expectedName)
        {
            if (value.Type != expectedType)
                throw new InvalidDataException($"标签 {tag} 类型不符：期望 {expectedName} (0x{expectedType:X4})，实际 0x{value.Type:X4}");
        }

        private static void EnsureDataLength(string tag, byte[] data, int requiredLength, string typeName)
        {
            if (data.Length < requiredLength)
                throw new InvalidDataException($"标签 {tag} 的 {typeName} 响应长度不足：需要 {requiredLength} 字节，实际 {data.Length} 字节。");
        }

        private static Encoding GetStrictEncoding(string encodingName)
        {
            if (string.IsNullOrWhiteSpace(encodingName))
                throw new ArgumentException("字符串编码名称不能为空。", nameof(encodingName));
            return Encoding.GetEncoding(encodingName, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }

        private static Encoding GetStrictEncoding(Encoding encoding)
        {
            if (encoding == null) throw new ArgumentNullException(nameof(encoding));
            var strict = (Encoding)encoding.Clone();
            strict.EncoderFallback = EncoderFallback.ExceptionFallback;
            strict.DecoderFallback = DecoderFallback.ExceptionFallback;
            return strict;
        }

        private static uint ReadUInt32(byte[] data, int offset) =>
            (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));

        private static void WriteUInt16(List<byte> data, ushort value)
        {
            data.Add((byte)value);
            data.Add((byte)(value >> 8));
        }

        private static void WriteUInt32(List<byte> data, uint value)
        {
            data.Add((byte)value);
            data.Add((byte)(value >> 8));
            data.Add((byte)(value >> 16));
            data.Add((byte)(value >> 24));
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CipTagClient));
        }

        private void MarkFaulted()
        {
            _faulted = true;
            _tcpClient.Close();
        }

        public void Disconnect()
        {
            lock (_sync)
            {
                if (_disposed) return;
                try
                {
                    if (!_faulted && _sessionHandle != 0)
                    {
                        byte[] request = BuildEncapsulationPacket(UnregisterSessionCommand, _sessionHandle, Array.Empty<byte>());
                        _stream.Write(request, 0, request.Length);
                        _sessionHandle = 0;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                {
                    MarkFaulted();
                    throw new CipTransportException($"EtherNet/IP 注销会话失败：{_remote}；{ex.Message}", ex);
                }
                finally
                {
                    _disposed = true;
                    _stream.Dispose();
                    _tcpClient.Close();
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                _stream.Dispose();
                _tcpClient.Close();
            }
        }

        /// <summary>
        /// <see cref="ReadTag(string, ushort)"/> 返回的原始标签值。
        /// </summary>
        public sealed class TagValue
        {
            public ushort Type { get; }
            public byte[] Data { get; }

            internal TagValue(ushort type, byte[] data)
            {
                Type = type;
                Data = data;
            }
        }

        private sealed class EncapsulationResponse
        {
            public uint SessionHandle { get; }
            public uint Status { get; }
            public byte[] Payload { get; }

            public EncapsulationResponse(uint sessionHandle, uint status, byte[] payload)
            {
                SessionHandle = sessionHandle;
                Status = status;
                Payload = payload;
            }
        }
    }

    [ToolboxItem(true)]
    [DefaultProperty(nameof(RemoteAddress))]
    public sealed class CipTagComponent : Component
    {
        private readonly object _sync = new object();
        private CipTagClient _client;
        private string _connectedAddress;
        private int _connectedPort;
        private int _connectedTimeout;
        private string _remoteAddress = "127.0.0.1";
        private int _port = 44818;
        private int _timeoutMs = 3000;
        private bool _disposed;

        public CipTagComponent()
        {
        }

        public CipTagComponent(IContainer container)
            : this()
        {
            if (container == null) throw new ArgumentNullException(nameof(container));
            container.Add(this);
        }

        [Category("通讯")]
        [Description("PLC 的 IPv4 或 IPv6 地址。")]
        public string RemoteAddress
        {
            get => _remoteAddress;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("PLC 地址不能为空", nameof(value));
                lock (_sync)
                {
                    string address = value.Trim();
                    if (!string.Equals(_remoteAddress, address, StringComparison.Ordinal))
                    {
                        _remoteAddress = address;
                        DisableWrites();
                    }
                }
            }
        }

        [Category("通讯")]
        [Description("EtherNet/IP 端口，默认 44818。")]
        public int Port
        {
            get => _port;
            set
            {
                if (value < 1 || value > ushort.MaxValue)
                    throw new ArgumentOutOfRangeException(nameof(value), "端口范围必须为 1 到 65535");
                lock (_sync)
                {
                    if (_port != value)
                    {
                        _port = value;
                        DisableWrites();
                    }
                }
            }
        }

        [Category("通讯")]
        [Description("连接和通讯超时时间（毫秒）。")]
        public int TimeoutMs
        {
            get => _timeoutMs;
            set
            {
                if (value is < 100 or > 60000) throw new ArgumentOutOfRangeException(nameof(value), "超时时间必须在 100 到 60000 毫秒之间");
                _timeoutMs = value;
            }
        }

        [Category("通讯")]
        [Description("PLC 拒绝 BOOL 位写入时，是否以 INT 0/1 方式写入。")]
        public bool BoolAsInt { get; set; }

        [Category("安全")]
        [Description("允许组件写入 PLC 标签。默认关闭；回环仿真器目标 127.0.0.1:44818 会在写操作时自动启用，其它目标需显式设为 true 或调用启用写入。")]
        public bool AllowWrites { get; set; }

        [Browsable(false)]
        public bool IsConnected
        {
            get
            {
                lock (_sync)
                    return !_disposed && _client != null && _client.IsConnected &&
                        _connectedAddress == _remoteAddress && _connectedPort == _port &&
                        _connectedTimeout == _timeoutMs;
            }
        }

        public void Connect()
        {
            GetClient();
        }

        /// <summary>
        /// 启用写入。兼容旧名称：对回环仿真器目标 127.0.0.1:44818 自动启用；
        /// 对其它目标（含真实 PLC）也允许显式启用，由调用方自行确认目标与写入安全。
        /// </summary>
        public void EnableLoopbackSimulatorWrites()
        {
            lock (_sync)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(CipTagComponent));
                CipTagClient client = GetClient();
                AllowWrites = true;
                client.AllowWrites = true;
            }
        }

        private void DisableWrites()
        {
            AllowWrites = false;
            if (_client != null) _client.AllowWrites = false;
        }

        public void Disconnect()
        {
            lock (_sync)
            {
                if (_client != null)
                {
                    CipTagClient client = _client;
                    _client = null;
                    try { client.Disconnect(); }
                    finally
                    {
                        client.Dispose();
                        _connectedAddress = null;
                        _connectedPort = 0;
                        _connectedTimeout = 0;
                    }
                }
                else
                {
                    _connectedAddress = null;
                    _connectedPort = 0;
                    _connectedTimeout = 0;
                }
            }
        }

        public bool ReadBoolTag(string tag) => GetClient().ReadBoolTag(tag);

        public byte ReadByteTag(string tag) => GetClient().ReadByteTag(tag);

        public sbyte ReadSInt8Tag(string tag) => GetClient().ReadSInt8Tag(tag);

        public short ReadInt16Tag(string tag) => GetClient().ReadInt16Tag(tag);

        public ushort ReadUInt16Tag(string tag) => GetClient().ReadUInt16Tag(tag);

        public int ReadInt32Tag(string tag) => GetClient().ReadInt32Tag(tag);

        public long ReadInt64Tag(string tag) => GetClient().ReadInt64Tag(tag);

        public float ReadSingleTag(string tag) => GetClient().ReadSingleTag(tag);

        public string ReadStringTag(string tag) => GetClient().ReadStringTag(tag);

        public string ReadStringTag(string tag, string encodingName) => GetClient().ReadStringTag(tag, encodingName);

        public CipTagClient.TagValue ReadTag(string tag, ushort elementCount = 1) =>
            GetClient().ReadTag(tag, elementCount);

        public string DescribeTag(string tag, ushort elementCount = 1)
        {
            CipTagClient.TagValue value = ReadTag(tag, elementCount);
            return $"CIP 类型 0x{value.Type:X4}；字节数 {value.Data.Length}；数据 {BitConverter.ToString(value.Data)}";
        }

        public void WriteBoolTag(string tag, bool value) => GetWritableClient().WriteBoolTag(tag, value);

        public void WriteByteTag(string tag, byte value) => GetWritableClient().WriteByteTag(tag, value);

        public void WriteSInt8Tag(string tag, sbyte value) => GetWritableClient().WriteSInt8Tag(tag, value);

        public void WriteInt16Tag(string tag, short value) => GetWritableClient().WriteInt16Tag(tag, value);

        public void WriteUInt16Tag(string tag, ushort value) => GetWritableClient().WriteUInt16Tag(tag, value);

        public void WriteInt32Tag(string tag, int value) => GetWritableClient().WriteInt32Tag(tag, value);

        public void WriteInt64Tag(string tag, long value) => GetWritableClient().WriteInt64Tag(tag, value);

        public void WriteSingleTag(string tag, float value) => GetWritableClient().WriteSingleTag(tag, value);

        public void WriteStringTag(string tag, string value) => GetWritableClient().WriteStringTag(tag, value);

        public void WriteStringTag(string tag, string value, string encodingName) => GetWritableClient().WriteStringTag(tag, value, encodingName);

        public void WriteStringTag(string tag, string value, string encodingName, int maxByteLength) =>
            GetWritableClient().WriteStringTag(tag, value, encodingName, maxByteLength);

        public void WriteTag(string tag, ushort type, byte[] value, ushort elementCount = 1) =>
            GetWritableClient().WriteTag(tag, type, value, elementCount);

        private CipTagClient GetWritableClient()
        {
            lock (_sync)
            {
                if (!AllowWrites && IsLoopbackSimulatorTarget(_remoteAddress, _port))
                    EnableLoopbackSimulatorWrites();
                return GetClient();
            }
        }

        private static bool IsLoopbackSimulatorTarget(string address, int port) =>
            port == 44818 && IPAddress.TryParse(address, out IPAddress parsedAddress) &&
            IPAddress.Loopback.Equals(parsedAddress);

        private CipTagClient GetClient()
        {
            lock (_sync)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(CipTagComponent));
                if (_client != null &&
                    (!_client.IsConnected || _connectedAddress != _remoteAddress || _connectedPort != _port || _connectedTimeout != _timeoutMs))
                {
                    _client.Dispose();
                    _client = null;
                }

                if (_client == null)
                {
                    if (!IPAddress.TryParse(_remoteAddress, out IPAddress address))
                        throw new ArgumentException("PLC 地址必须是有效的 IPv4 或 IPv6 地址", nameof(RemoteAddress));

                    _client = new CipTagClient(new IPEndPoint(address, _port), _timeoutMs)
                    {
                        BoolAsInt = BoolAsInt,
                        AllowWrites = AllowWrites
                    };
                    _connectedAddress = _remoteAddress;
                    _connectedPort = _port;
                    _connectedTimeout = _timeoutMs;
                }
                else
                {
                    _client.BoolAsInt = BoolAsInt;
                    _client.AllowWrites = AllowWrites;
                }

                return _client;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (_sync)
                {
                    if (_disposed) return;
                    _disposed = true;
                    if (_client != null)
                    {
                        _client.Dispose();
                        _client = null;
                    }
                }
            }
            base.Dispose(disposing);
        }
    }
}
