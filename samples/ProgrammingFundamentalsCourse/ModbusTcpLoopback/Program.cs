#nullable enable annotations
using ModbusTcpLoopback;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

using var server = new ModbusLoopbackServer();
server.Start();
Console.WriteLine($"C# Modbus TCP 回环与帧解析：本机服务端 127.0.0.1:{server.Port}");

try
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine("1 - 读取保持寄存器    2 - 非法地址    3 - 非法功能码");
        Console.WriteLine("4 - 服务端不响应（超时）  0 - 退出");
        Console.Write("请选择：");
        string? choice = Console.ReadLine();
        if (choice is null || choice == "0" || (choice.Length == 0 && Console.IsInputRedirected))
            break;

        try
        {
            ushort transaction = (ushort)(DateTime.UtcNow.Ticks & 0xFFFF);
            switch (choice)
            {
                case "1":
                {
                    ModbusResponse response = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                        server.Port, transaction, 1, 0, 3, TimeSpan.FromSeconds(1));
                    Console.WriteLine(response.IsException
                        ? $"[异常] 代码 0x{response.ExceptionCode:X2}"
                        : $"[成功] 寄存器：{string.Join(", ", response.Registers)}");
                    break;
                }
                case "2":
                {
                    ModbusResponse response = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                        server.Port, transaction, 1, 7, 3, TimeSpan.FromSeconds(1));
                    Console.WriteLine($"[异常] 代码 0x{response.ExceptionCode:X2}（非法数据地址）");
                    break;
                }
                case "3":
                {
                    ModbusResponse response = await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                        server.Port, transaction, 1, 0, 1, TimeSpan.FromSeconds(1), overrideFunction: 0x06);
                    Console.WriteLine($"[异常] 代码 0x{response.ExceptionCode:X2}（非法功能码）");
                    break;
                }
                case "4":
                {
                    server.DropNextResponse = true;
                    await ModbusLoopbackClient.ReadHoldingRegistersAsync(
                        server.Port, transaction, 1, 0, 1, TimeSpan.FromMilliseconds(300));
                    Console.WriteLine("[成功] 不应到达这里");
                    break;
                }
                default:
                    Console.WriteLine("请输入 0 到 4。");
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[失败] 请求超时或已取消；没有把超时伪装成成功。");
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[失败] {exception.Message}");
        }
    }
}
finally
{
    await server.StopAsync();
}
