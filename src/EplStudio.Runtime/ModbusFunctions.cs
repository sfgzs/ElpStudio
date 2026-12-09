namespace EplStudio.Runtime;

public static class ModbusFunctions
{
    public static ushort ComputeCrc16(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return ComputeCrc16(payload.AsSpan());
    }

    private static ushort ComputeCrc16(ReadOnlySpan<byte> payload)
    {
        ushort crc = 0xFFFF;
        foreach (byte value in payload)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
        }
        return crc;
    }

    public static byte[] AppendCrc16(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ushort crc = ComputeCrc16(payload);
        byte[] frame = new byte[payload.Length + 2];
        payload.CopyTo(frame, 0);
        frame[^2] = (byte)(crc & 0xFF);
        frame[^1] = (byte)(crc >> 8);
        return frame;
    }

    public static bool ValidateCrc16(byte[] frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Length < 4) return false;

        ushort expected = ComputeCrc16(frame.AsSpan(0, frame.Length - 2));
        ushort actual = (ushort)(frame[^2] | frame[^1] << 8);
        return actual == expected;
    }

    public static bool[] ParseReadCoilsResponse(byte[] frame, int expectedUnitId, int expectedQuantity)
    {
        ValidateReadResponseHeader(frame, expectedUnitId, expectedQuantity, 0x01, 2000);
        int expectedByteCount = (expectedQuantity + 7) / 8;
        if (frame[2] != expectedByteCount || frame.Length != expectedByteCount + 5)
            throw new InvalidDataException($"Modbus RTU 响应数据长度不匹配：期望 {expectedByteCount} 字节，实际 {frame[2]} 字节。");

        var coils = new bool[expectedQuantity];
        for (int i = 0; i < coils.Length; i++)
            coils[i] = (frame[3 + i / 8] & (1 << (i % 8))) != 0;
        return coils;
    }

    public static ushort[] ParseReadHoldingRegistersResponse(byte[] frame, int expectedUnitId, int expectedQuantity) =>
        ParseReadRegistersResponse(frame, expectedUnitId, expectedQuantity, 0x03);

    public static ushort[] ParseReadInputRegistersResponse(byte[] frame, int expectedUnitId, int expectedQuantity) =>
        ParseReadRegistersResponse(frame, expectedUnitId, expectedQuantity, 0x04);

    private static ushort[] ParseReadRegistersResponse(byte[] frame, int expectedUnitId, int expectedQuantity, byte functionCode)
    {
        ValidateReadResponseHeader(frame, expectedUnitId, expectedQuantity, functionCode, 125);
        int expectedByteCount = expectedQuantity * 2;
        if (frame[2] != expectedByteCount || frame.Length != expectedByteCount + 5)
            throw new InvalidDataException($"Modbus RTU 响应数据长度不匹配：期望 {expectedByteCount} 字节，实际 {frame[2]} 字节。");

        var registers = new ushort[expectedQuantity];
        for (int i = 0; i < registers.Length; i++)
            registers[i] = (ushort)(frame[3 + i * 2] << 8 | frame[4 + i * 2]);
        return registers;
    }

    private static void ValidateReadResponseHeader(byte[] frame, int expectedUnitId, int expectedQuantity, byte functionCode, int maximumQuantity)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (expectedUnitId is < 1 or > 247)
            throw new ArgumentOutOfRangeException(nameof(expectedUnitId), "Modbus RTU 从站地址必须在 1 到 247 之间。");
        if (expectedQuantity < 1 || expectedQuantity > maximumQuantity)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), $"读取数量必须在 1 到 {maximumQuantity} 之间。");
        if (frame.Length < 5)
            throw new InvalidDataException("Modbus RTU 响应帧长度不足。");
        if (!ValidateCrc16(frame))
            throw new InvalidDataException("Modbus RTU 响应 CRC 校验失败。");
        if (frame[0] != expectedUnitId)
            throw new InvalidDataException($"Modbus RTU 响应从站地址不匹配：期望 {expectedUnitId}，实际 {frame[0]}。");
        if (frame[1] == (byte)(functionCode | 0x80))
            throw new InvalidDataException($"Modbus RTU 设备返回异常码 0x{frame[2]:X2}。");
        if (frame[1] != functionCode)
            throw new InvalidDataException($"Modbus RTU 响应功能码不匹配：期望 0x{functionCode:X2}，实际 0x{frame[1]:X2}。");
    }

    public static byte[] BuildReadCoilsRequest(int unitId, int startAddress, int quantity) =>
        BuildReadBitsRequest(unitId, startAddress, quantity, 0x01);

    public static byte[] BuildReadHoldingRegistersRequest(int unitId, int startAddress, int quantity) =>
        BuildReadRegistersRequest(unitId, startAddress, quantity, 0x03);

    public static byte[] BuildReadInputRegistersRequest(int unitId, int startAddress, int quantity) =>
        BuildReadRegistersRequest(unitId, startAddress, quantity, 0x04);

    private static byte[] BuildReadBitsRequest(int unitId, int startAddress, int quantity, byte functionCode)
    {
        ValidateReadRequest(unitId, startAddress, quantity, 2000);
        byte[] request =
        {
            (byte)unitId,
            functionCode,
            (byte)(startAddress >> 8),
            (byte)startAddress,
            (byte)(quantity >> 8),
            (byte)quantity,
        };
        return AppendCrc16(request);
    }

    private static byte[] BuildReadRegistersRequest(int unitId, int startAddress, int quantity, byte functionCode)
    {
        ValidateReadRequest(unitId, startAddress, quantity, 125);
        byte[] request =
        {
            (byte)unitId,
            functionCode,
            (byte)(startAddress >> 8),
            (byte)startAddress,
            (byte)(quantity >> 8),
            (byte)quantity,
        };
        return AppendCrc16(request);
    }

    private static void ValidateReadRequest(int unitId, int startAddress, int quantity, int maximumQuantity)
    {
        if (unitId is < 1 or > 247)
            throw new ArgumentOutOfRangeException(nameof(unitId), "Modbus RTU 从站地址必须在 1 到 247 之间。");
        if (startAddress is < 0 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(startAddress), "寄存器起始地址必须在 0 到 65535 之间。");
        if (quantity < 1 || quantity > maximumQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"读取数量必须在 1 到 {maximumQuantity} 之间。");
        if (startAddress + quantity > ushort.MaxValue + 1)
            throw new ArgumentOutOfRangeException(nameof(quantity), "起始地址与读取数量超出 16 位地址范围。");
    }

    public static byte ComputeChecksum8(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        byte sum = 0;
        foreach (byte value in payload)
            sum = unchecked((byte)(sum + value));
        return unchecked((byte)-sum);
    }

    public static byte[] AppendChecksum8(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        byte[] frame = new byte[payload.Length + 1];
        payload.CopyTo(frame, 0);
        frame[^1] = ComputeChecksum8(payload);
        return frame;
    }

    public static bool ValidateChecksum8(byte[] frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Length == 0) return false;

        byte sum = 0;
        foreach (byte value in frame)
            sum = unchecked((byte)(sum + value));
        return sum == 0;
    }
}
