using System.Buffers.Binary;

namespace ModbusTcpLoopback;

public sealed record ModbusRequest(ushort TransactionId, byte UnitId, byte Function, ushort StartAddress, ushort Quantity);

public sealed record ModbusResponse(
    ushort TransactionId,
    byte UnitId,
    bool IsException,
    byte ExceptionCode,
    IReadOnlyList<ushort> Registers);

/// <summary>MBAP + PDU 的教学子集：只实现功能码 03 和异常响应，不依赖第三方 Modbus 库。</summary>
public static class ModbusProtocolRules
{
    public const byte ReadHoldingRegisters = 0x03;
    public const byte IllegalFunction = 0x01;
    public const byte IllegalDataAddress = 0x02;
    public const byte IllegalDataValue = 0x03;
    public const int MaximumQuantity = 125;
    public const int RegisterCount = 8;

    public static byte[] BuildReadRequest(ushort transactionId, byte unitId, ushort startAddress, ushort quantity)
    {
        byte[] adu = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(0, 2), transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(4, 2), 6);
        adu[6] = unitId;
        adu[7] = ReadHoldingRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(8, 2), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(10, 2), quantity);
        return adu;
    }

    public static ModbusRequest ParseRequest(byte[] adu)
    {
        if (adu.Length < 12)
            throw new InvalidDataException("Modbus TCP 请求至少需要 12 字节。");
        ushort transaction = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(0, 2));
        ushort protocol = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(2, 2));
        ushort length = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(4, 2));
        byte unitId = adu[6];
        byte function = adu[7];
        ushort start = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(8, 2));
        ushort quantity = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(10, 2));

        if (protocol != 0)
            throw new InvalidDataException($"仅支持 Modbus TCP 协议号 0，收到 {protocol}。");
        if (length != 6 || adu.Length != 12)
            throw new InvalidDataException("功能码 03 请求的 MBAP 长度必须为 6，且 ADU 恰好为 12 字节。");

        return new ModbusRequest(transaction, unitId, function, start, quantity);
    }

    public static byte ValidateRead(ModbusRequest request)
    {
        if (request.Function != ReadHoldingRegisters)
            return IllegalFunction;
        if (request.Quantity is < 1 or > MaximumQuantity)
            return IllegalDataValue;
        if (request.StartAddress + request.Quantity > RegisterCount)
            return IllegalDataAddress;
        return 0;
    }

    public static byte[] BuildReadResponse(ushort transactionId, byte unitId, IReadOnlyList<ushort> registers)
    {
        if (registers.Count is < 1 or > MaximumQuantity)
            throw new ArgumentOutOfRangeException(nameof(registers));

        byte[] adu = new byte[9 + registers.Count * 2];
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(0, 2), transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(4, 2), (ushort)(3 + registers.Count * 2));
        adu[6] = unitId;
        adu[7] = ReadHoldingRegisters;
        adu[8] = (byte)(registers.Count * 2);
        for (int index = 0; index < registers.Count; index++)
            BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(9 + index * 2, 2), registers[index]);
        return adu;
    }

    public static byte[] BuildExceptionResponse(ushort transactionId, byte unitId, byte function, byte exceptionCode)
    {
        byte[] adu = new byte[9];
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(0, 2), transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(4, 2), 3);
        adu[6] = unitId;
        adu[7] = (byte)(function | 0x80);
        adu[8] = exceptionCode;
        return adu;
    }

    public static ModbusResponse ParseResponse(byte[] adu)
    {
        if (adu.Length < 9)
            throw new InvalidDataException("Modbus TCP 响应至少需要 9 字节。");
        ushort transaction = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(0, 2));
        ushort protocol = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(2, 2));
        if (protocol != 0)
            throw new InvalidDataException($"仅支持 Modbus TCP 协议号 0，收到 {protocol}。");

        byte unitId = adu[6];
        byte function = adu[7];
        if ((function & 0x80) != 0)
            return new ModbusResponse(transaction, unitId, true, adu[8], Array.Empty<ushort>());

        byte byteCount = adu[8];
        if (function != ReadHoldingRegisters || byteCount % 2 != 0 || adu.Length != 9 + byteCount)
            throw new InvalidDataException("响应功能码、字节数或 ADU 长度不一致。");

        var registers = new ushort[byteCount / 2];
        for (int index = 0; index < registers.Length; index++)
            registers[index] = BinaryPrimitives.ReadUInt16BigEndian(adu.AsSpan(9 + index * 2, 2));
        return new ModbusResponse(transaction, unitId, false, 0, registers);
    }
}
