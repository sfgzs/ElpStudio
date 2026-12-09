namespace ModbusTcpLoopback;

public static class ModbusStreamIO
{
    public static async Task<byte[]> ReadExactAsync(Stream stream, int count, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[count];
        int read = 0;
        while (read < count)
        {
            int current = await stream.ReadAsync(buffer.AsMemory(read, count - read), cancellationToken);
            if (current == 0)
                throw new EndOfStreamException("对端在读取完整 Modbus ADU 前关闭了连接。");
            read += current;
        }
        return buffer;
    }
}
