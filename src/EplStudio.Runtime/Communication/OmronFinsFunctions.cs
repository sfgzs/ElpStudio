using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace EplStudio.Runtime.Communication;

public static class OmronFinsFunctions
{
    public enum MemoryArea
    {
        CIO = 0xB0,
        Work = 0xB1,
        Holding = 0xB2,
        Auxiliary = 0xB3,
        DM = 0x82,
        EM = 0x98,
        EmBank0 = 0xA0,
        TimerCounterFlag = 0x09,
        TimerCounterPV = 0x89,
        IndexRegister = 0xDC,
        DataRegister = 0xBC,
    }

    public enum FinsAddressKind
    {
        Word,
        TimerCounter,
        IndexRegister,
        DataRegister,
        ConditionFlag,
    }

    public sealed record FinsAddress(byte MemoryAreaCode, ushort Address, byte BitOffset)
    {
        public FinsAddressKind Kind { get; init; } = FinsAddressKind.Word;
        public bool IsReadOnly { get; init; }
    }

    public static FinsAddress ParseAddress(string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        string value = address.Trim().ToUpperInvariant().Replace(" ", string.Empty);

        if (TryParseEmBankAddress(value, out FinsAddress? bankAddress))
            return bankAddress;

        if (value.StartsWith("CF", StringComparison.Ordinal))
            return ParseConditionFlag(value[2..]);

        if (value.StartsWith("CIO", StringComparison.Ordinal))
            return ParseWordAddress(value, "CIO", (byte)MemoryArea.CIO, FinsAddressKind.Word);

        if (value.StartsWith("TIM", StringComparison.Ordinal))
            return ParseTimerCounter(value[3..], isCounter: false);
        if (value.StartsWith("CNT", StringComparison.Ordinal))
            return ParseTimerCounter(value[3..], isCounter: true);

        if (value.StartsWith("DM", StringComparison.Ordinal))
            return ParseWordAddress(value, "DM", (byte)MemoryArea.DM, FinsAddressKind.Word);
        if (value.StartsWith("EM", StringComparison.Ordinal))
            return ParseWordAddress(value, "EM", (byte)MemoryArea.EM, FinsAddressKind.Word);
        if (value.StartsWith("WR", StringComparison.Ordinal))
            return ParseWordAddress(value, "WR", (byte)MemoryArea.Work, FinsAddressKind.Word);
        if (value.StartsWith("HR", StringComparison.Ordinal))
            return ParseWordAddress(value, "HR", (byte)MemoryArea.Holding, FinsAddressKind.Word);
        if (value.StartsWith("AR", StringComparison.Ordinal))
            return ParseWordAddress(value, "AR", (byte)MemoryArea.Auxiliary, FinsAddressKind.Word);
        if (value.StartsWith("IR", StringComparison.Ordinal))
            return ParseRegisterAddress(value, "IR", (byte)MemoryArea.IndexRegister, FinsAddressKind.IndexRegister, isReadOnly: true);
        if (value.StartsWith("DR", StringComparison.Ordinal))
            return ParseRegisterAddress(value, "DR", (byte)MemoryArea.DataRegister, FinsAddressKind.DataRegister, isReadOnly: true);

        if (value.StartsWith("D", StringComparison.Ordinal))
            return ParseWordAddress(value, "D", (byte)MemoryArea.DM, FinsAddressKind.Word);
        if (value.StartsWith("C", StringComparison.Ordinal))
            return ParseWordAddress(value, "C", (byte)MemoryArea.CIO, FinsAddressKind.Word);
        if (value.StartsWith("W", StringComparison.Ordinal))
            return ParseWordAddress(value, "W", (byte)MemoryArea.Work, FinsAddressKind.Word);
        if (value.StartsWith("H", StringComparison.Ordinal))
            return ParseWordAddress(value, "H", (byte)MemoryArea.Holding, FinsAddressKind.Word);
        if (value.StartsWith("A", StringComparison.Ordinal))
            return ParseWordAddress(value, "A", (byte)MemoryArea.Auxiliary, FinsAddressKind.Word);
        if (value.StartsWith("E", StringComparison.Ordinal))
            return ParseWordAddress(value, "E", (byte)MemoryArea.EM, FinsAddressKind.Word);
        if (value.StartsWith("T", StringComparison.Ordinal))
            return ParseTimerCounter(value[1..], isCounter: false);

        throw new ArgumentException("FINS 地址前缀必须是 D/DM、C/CIO、W/WR、H/HR、A/AR、E/EM、TIM/T、CNT、IR、DR 或 CF。");
    }

    public static byte[] BuildUdpReadMemoryWordsRequest(string address, ushort wordCount, byte destinationNode, byte sourceNode, byte sid = 0x01, bool allowBitOffset = false)
    {
        FinsAddress parsed = ParseAddress(address);
        return BuildWordReadRequest(parsed, wordCount, destinationNode, sourceNode, sid, allowBitOffset);
    }

    public static byte[] BuildUdpWriteMemoryWordsRequest(string address, byte[] words, byte destinationNode, byte sourceNode, byte sid = 0x01, bool allowBitOffset = false)
    {
        FinsAddress parsed = ParseAddress(address);
        ArgumentNullException.ThrowIfNull(words);
        if (words.Length == 0 || words.Length > 398 || words.Length % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(words), "FINS 写入字节必须是 1 到 199 个字的偶数字节数。");
        if (parsed.IsReadOnly)
            throw new InvalidOperationException($"FINS 区域 {DescribeKind(parsed.Kind)} 为只读，不能执行写入。");
        if (parsed.Kind == FinsAddressKind.ConditionFlag)
            throw new InvalidOperationException("CF 条件标志没有可直接寻址的 FINS 内存区码，请通过 PLC 符号访问。");
        if (parsed.BitOffset != 0 && !allowBitOffset)
            throw new ArgumentException("FINS 字写地址不能包含位偏移；位写入请使用 WriteBoolean。", nameof(address));

        ushort wordCount = checked((ushort)(words.Length / 2));
        byte[] countAndData = new byte[2 + words.Length];
        countAndData[0] = checked((byte)(wordCount >> 8));
        countAndData[1] = checked((byte)wordCount);
        words.CopyTo(countAndData, 2);

        return BuildFinsHeader(destinationNode, sourceNode, sid, commandCode: 0x0102,
            areaCode: parsed.MemoryAreaCode,
            addressBytes: [checked((byte)(parsed.Address >> 8)), checked((byte)(parsed.Address & 0xFF)), 0],
            itemBytes: countAndData);
    }

    public static byte[] BuildUdpReadTimerCounterFlagRequest(string address, byte destinationNode, byte sourceNode, byte sid = 0x01)
    {
        FinsAddress parsed = ParseAddress(address);
        if (parsed.Kind != FinsAddressKind.TimerCounter)
            throw new ArgumentException("TIM/CNT 完成标志地址必须是 TIM/T 或 CNT 地址。", nameof(address));

        return BuildFinsHeader(destinationNode, sourceNode, sid, commandCode: 0x0101,
            areaCode: (byte)MemoryArea.TimerCounterFlag,
            addressBytes: [checked((byte)(parsed.Address >> 8)), checked((byte)(parsed.Address & 0xFF)), 0],
            itemBytes: [0, 1]);
    }

    public static bool ParseUdpReadTimerCounterFlagResponse(byte[] response)
    {
        ValidateResponseHeader(response, expectedCommand: 0x0101);
        if (response.Length != 15)
            throw new InvalidDataException("FINS 完成标志响应应为 1 字节数据。");
        return (response[14] & 0x01) != 0;
    }

    public static byte[] BuildUdpReadIndexRegisterRequest(string address, byte destinationNode, byte sourceNode, byte sid = 0x01)
    {
        FinsAddress parsed = ParseAddress(address);
        if (parsed.Kind != FinsAddressKind.IndexRegister)
            throw new ArgumentException("IR 32 位读取地址必须是 IR 地址。", nameof(address));

        return BuildFinsHeader(destinationNode, sourceNode, sid, commandCode: 0x0101,
            areaCode: parsed.MemoryAreaCode,
            addressBytes: [checked((byte)(parsed.Address >> 8)), checked((byte)(parsed.Address & 0xFF)), 0],
            itemBytes: [0, 1]);
    }

    public static int ParseUdpReadIndexRegisterResponse(byte[] response)
    {
        ValidateResponseHeader(response, expectedCommand: 0x0101);
        if (response.Length != 18)
            throw new InvalidDataException("FINS IR 响应应为 4 字节数据。");
        return BinaryPrimitives.ReadInt32BigEndian(response.AsSpan(14, 4));
    }

    public static ushort[] ParseUdpReadMemoryWordsResponse(byte[] response)
    {
        ValidateResponseHeader(response, expectedCommand: 0x0101);
        int payloadLength = response.Length - 14;
        if (payloadLength is < 2 or > 398 || payloadLength % 2 != 0)
            throw new InvalidDataException("FINS 响应数据不是偶数字节的词数据。");

        var words = new ushort[payloadLength / 2];
        for (int index = 0; index < words.Length; index++)
            words[index] = BinaryPrimitives.ReadUInt16BigEndian(response.AsSpan(14 + index * 2, 2));
        return words;
    }

    public static void ParseUdpWriteMemoryWordsResponse(byte[] response)
    {
        ValidateResponseHeader(response, expectedCommand: 0x0102);
        if (response.Length != 14)
            throw new InvalidDataException("FINS 写入响应包含意外的数据负载。");
    }

    private static byte[] BuildWordReadRequest(FinsAddress parsed, ushort wordCount, byte destinationNode, byte sourceNode, byte sid, bool allowBitOffset)
    {
        if (wordCount is < 1 or > 199)
            throw new ArgumentOutOfRangeException(nameof(wordCount), "FINS 读字数量必须在 1 到 199 之间。");
        if (parsed.Kind == FinsAddressKind.IndexRegister)
            throw new InvalidOperationException("IR 索引寄存器为 32 位，请使用 ReadInt32 或 ReadUInt32。");
        if (parsed.Kind == FinsAddressKind.ConditionFlag)
            throw new InvalidOperationException("CF 条件标志没有可直接寻址的 FINS 内存区码，请通过 PLC 符号访问。");
        if (parsed.BitOffset != 0 && !allowBitOffset)
            throw new ArgumentException("FINS 字读地址不能包含位偏移；位读取请使用 ReadBoolean。", nameof(parsed));

        return BuildFinsHeader(destinationNode, sourceNode, sid, commandCode: 0x0101,
            areaCode: parsed.MemoryAreaCode,
            addressBytes: [checked((byte)(parsed.Address >> 8)), checked((byte)(parsed.Address & 0xFF)), 0],
            itemBytes: [checked((byte)(wordCount >> 8)), checked((byte)wordCount)]);
    }

    private static FinsAddress ParseWordAddress(string value, string prefix, byte areaCode, FinsAddressKind kind)
    {
        string numberText = value[prefix.Length..];
        string[] parts = numberText.Split('.');
        if (parts.Length is < 1 or > 2 || !int.TryParse(parts[0], out int offset) || offset is < 0 or > 65535)
            throw new ArgumentException($"FINS {prefix} 地址格式应为 {prefix}数字 或 {prefix}数字.位号，例如 {prefix}100.3。");

        byte bitOffset = 0;
        if (parts.Length == 2 && (!byte.TryParse(parts[1], out bitOffset) || bitOffset > 15))
            throw new ArgumentException("FINS 位偏移必须在 0 到 15 之间。");

        return new FinsAddress(areaCode, checked((ushort)offset), bitOffset) { Kind = kind };
    }

    private static FinsAddress ParseTimerCounter(string numberText, bool isCounter)
    {
        if (numberText.Contains('.') || !int.TryParse(numberText, out int number) || number is < 0 or > 4095)
            throw new ArgumentException($"FINS {(isCounter ? "CNT" : "TIM")} 编号必须在 0 到 4095 之间，且不要追加位号。");

        ushort offset = checked((ushort)((isCounter ? 0x8000 : 0) | number));
        return new FinsAddress((byte)MemoryArea.TimerCounterPV, offset, 0)
        {
            Kind = FinsAddressKind.TimerCounter,
            IsReadOnly = true,
        };
    }

    private static FinsAddress ParseRegisterAddress(string value, string prefix, byte areaCode, FinsAddressKind kind, bool isReadOnly)
    {
        string numberText = value[prefix.Length..];
        if (numberText.Contains('.') || !int.TryParse(numberText, out int number) || number is < 0 or > 15)
            throw new ArgumentException($"FINS {prefix} 寄存器编号必须在 0 到 15 之间。");
        return new FinsAddress(areaCode, checked((ushort)number), 0) { Kind = kind, IsReadOnly = isReadOnly };
    }

    private static FinsAddress ParseConditionFlag(string numberText)
    {
        string[] parts = numberText.Split('.');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int flag) || flag is < 0 or > 255 ||
            !int.TryParse(parts[1], out int bit) || bit is < 0 or > 31)
            throw new ArgumentException("CF 条件标志格式应为 CF编号.位号，例如 CF1.2；位号范围 0–31。");
        return new FinsAddress(0, checked((ushort)flag), checked((byte)bit)) { Kind = FinsAddressKind.ConditionFlag, IsReadOnly = true };
    }

    private static bool TryParseEmBankAddress(string value, out FinsAddress address)
    {
        Match match = Regex.Match(value, @"^(?:EM|E)(\d{1,2})[._]{1,2}(\d+)(?:\.(\d+))?$", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            address = null!;
            return false;
        }

        int bank = int.Parse(match.Groups[1].Value);
        if (bank is < 0 or > 18)
            throw new ArgumentException("EM bank 必须在 0 到 18 之间。");
        if (!int.TryParse(match.Groups[2].Value, out int offset) || offset is < 0 or > 65535)
            throw new ArgumentException("EM bank 地址偏移必须在 0 到 65535 之间。");

        byte bitOffset = 0;
        if (match.Groups[3].Success && (!byte.TryParse(match.Groups[3].Value, out bitOffset) || bitOffset > 15))
            throw new ArgumentException("FINS 位偏移必须在 0 到 15 之间。");

        byte areaCode = bank <= 15 ? (byte)((byte)MemoryArea.EmBank0 + bank) : (byte)(0x60 + bank - 10);
        address = new FinsAddress(areaCode, checked((ushort)offset), bitOffset);
        return true;
    }

    private static string DescribeKind(FinsAddressKind kind) => kind switch
    {
        FinsAddressKind.IndexRegister => "IR 索引寄存器",
        FinsAddressKind.DataRegister => "DR 数据寄存器",
        FinsAddressKind.ConditionFlag => "CF 条件标志",
        FinsAddressKind.TimerCounter => "TIM/CNT",
        _ => "内存区",
    };

    private static void ValidateResponseHeader(byte[] response, ushort expectedCommand)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Length < 14)
            throw new InvalidDataException("FINS 响应头不足。");
        if (response[0] is not (0xC0 or 0xC1 or 0x80))
            throw new InvalidDataException($"不是有效的 FINS 响应（ICF=0x{response[0]:X2}）。");
        int receivedCommand = (response[10] << 8) | response[11];
        if (receivedCommand != expectedCommand)
            throw new InvalidDataException(
                $"FINS 响应命令与请求不匹配：期望 0x{expectedCommand:X4}，实际收到 0x{receivedCommand:X4}"
                + $"（前 16 字节：{Convert.ToHexString(response, 0, Math.Min(16, response.Length))}）。"
                + " 常见原因是设备返回了路由错误帧，请确认目标节点 DA1 / 网络号 DNA 设置正确。");

        ushort endCode = BinaryPrimitives.ReadUInt16BigEndian(response.AsSpan(12, 2));
        if (endCode != 0x0000)
            throw new InvalidDataException($"FINS 响应结束码错误：0x{endCode:X4}。{DescribeFinsEndCode(endCode)}");
    }

    /// <summary>
    /// 把常见 FINS 结束码翻译成可操作的提示，避免只报一个十六进制码让使用者无从下手。
    /// </summary>
    private static string DescribeFinsEndCode(ushort endCode)
    {
        return endCode switch
        {
            0x0101 => "服务被取消。",
            0x0102 => "服务未完成（目标节点忙或资源不足）。",
            0x0201 => "目标节点不存在或未上线。",
            0x0203 => "服务超时：目标节点无响应，请检查 IP、端口、网络连通性和目标节点 DA1。",
            0x0204 => "目标节点服务被拒绝。",
            0x0205 => "路由错误：目标节点号未在路由表中设置；直连 PLC 时应把目标节点 DA1 设为 0、网络号 DNA/SNA 设为 0。",
            0x0206 => "参数错误：目标节点号或单元号超出范围。",
            0x0207 => "目标节点服务未启动。",
            0x0208 => "服务被中止。",
            0x0209 => "无法访问目标节点（正在被其它服务占用）。",
            0x0210 => "目标节点忙。",
            0x023A => "网络层配置错误：请核对网络号、节点号和单元号。",
            0x0401 => "内存区码（区域）不存在或未被设备支持。",
            0x0402 => "地址越界：地址 + 字数超出该内存区范围。",
            0x0403 => "位偏移超出范围（必须 0–15）。",
            0x0404 => "该内存区不支持写入，或为只读区域。",
            0x0405 => "读写数量为 0 或超出允许范围。",
            0x0406 => "地址 + 数量超出允许范围。",
            0x0407 => "地址 + 数量超出该内存区上限。",
            0x1001 => "命令码不被设备支持。",
            0x1002 => "子命令码不被设备支持。",
            0x1101 => "参数区长度错误（帧结构不符合规范）。",

            // 主码 0x90 = 请求格式/参数错误，子码进一步区分原因
            0x9005 => "请求格式错误：ICF、GCT 或节点/单元号组合不被接受；"
                + "直连 PLC 请使用 目标节点 DA1=0、源节点 SA1=1、网络号 DNA/SNA=0。",
            0x9011 => "参数区数据格式错误。",
            0x9021 => "指定的内存区不存在。",
            0x9022 => "访问地址超出该内存区范围。",
            0x9023 => "参数区位数或长度不正确。",
            _ => "请核对地址、节点号、区域、数据类型与设备型号支持情况。",
        };
    }

    private static byte[] BuildFinsHeader(byte destinationNode, byte sourceNode, byte sid, ushort commandCode,
        byte areaCode, byte[] addressBytes, byte[] itemBytes)
    {
        if (destinationNode > 127) throw new ArgumentOutOfRangeException(nameof(destinationNode), "FINS 节点号必须在 0 到 127 之间。");
        if (sourceNode > 127) throw new ArgumentOutOfRangeException(nameof(sourceNode), "FINS 节点号必须在 0 到 127 之间。");

        byte[] result = new byte[10 + 2 + 1 + addressBytes.Length + itemBytes.Length];
        // ICF=0x80：最高位=1 表示网关路由，bit0=0 表示直连。
        // 之前硬编码 0x81（bit0=1）会走网关路由表，直连 PLC 时目标节点查不到而超时无响应。
        result[0] = 0x80;
        result[1] = 0x00;               // RSV
        result[2] = 0x02;               // GCT，网关允许数，直连固定 2
        result[3] = 0x00;               // DNA，目标网络号，直连为 0
        result[4] = (byte)destinationNode; // DA1，目标节点号
        result[5] = 0x00;               // DA2，目标单元号，CPU 为 0
        result[6] = 0x00;               // SNA，源网络号，直连为 0
        result[7] = (byte)sourceNode;   // SA1，源节点号
        result[8] = 0x00;               // SA2，源单元号，CPU 为 0
        result[9] = sid;                // SID，服务号
        result[10] = (byte)(commandCode >> 8);
        result[11] = (byte)commandCode;
        result[12] = areaCode;
        addressBytes.CopyTo(result, 13);
        itemBytes.CopyTo(result, 13 + addressBytes.Length);
        return result;
    }
}
