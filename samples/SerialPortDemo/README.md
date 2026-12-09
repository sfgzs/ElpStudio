# 串口通信控件教学案例

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本工程演示 EplStudio 的非可视 `SerialPort` 组件：从系统枚举 COM 端口、按设备手册配置 9600-8-N-1 等 UART 参数、打开/关闭端口、发送文本行或十六进制字节，以及在接收事件中取出文本数据。工程不会模拟串口或设备响应；没有真实 COM 设备/驱动时，“打开串口”会显示系统错误。

## 运行步骤

1. 连接 USB 转串口设备并安装其驱动，或配置一对虚拟 null-modem 串口（例如 COM3 ↔ COM4）。两端不能同时打开同一个 COM 端口。
2. 在 EplStudio 打开 `project.json`。端口、波特率、数据位、校验、停止位可在窗体上直接选择；读/写超时、编码、行结束符和 DTR/RTS 位于“高级参数”行，点击“应用参数”时由代码写入 `串口1` 组件。
3. 点击“刷新可用端口”，从下拉框选择设备实际端口。选择值会在打开串口时应用，不再固定使用设计器默认的 COM1。按对端设备协议配置波特率、数据位、校验、停止位和流控制；常见设置是 9600 baud、8 数据位、无校验、1 停止位、无流控制，但设备手册优先。串口打开期间端口选择会锁定，关闭后可切换。
4. 生成并运行，点击“打开串口”。文本按钮发送配置编码的字符串并附加配置的行结束符；十六进制按钮发送示例字节 `01 03 00 00 00 01`，该内容仅为字节格式演示，不代表所有设备的合法命令。
5. 接收到的数据触发 `SerialReceivedHandler`。案例在 UI 线程中调用 `ReadExistingText()` 取出并显示当前文本缓冲区。二进制设备应使用 `ReceiveHex()`，并依照设备协议自行处理帧头、长度、校验和及响应匹配。

## EPL 调用示例

```epl
' 设计器中的串口1默认关闭；按设备手册设置端口和格式后再打开。
串口1.Open();
串口1.WriteLine("STATUS?");

' 二进制命令：允许空格、逗号、冒号或连字符分隔十六进制字节。
串口1.SendHex("01 03 00 00 00 01");

' 在串口组件属性中绑定 SerialReceivedHandler；事件中读取到达的数据。
子程序 收到数据() {
	文本 收到文本 = 串口1.ReadExistingText();
	文本 收到字节 = 串口1.ReceiveHex();
}

串口1.Close();
```

文本接口按配置的编码发送/解码；默认 UTF-8。`WriteText()` 不追加行结束符，`WriteLine()` 追加配置的 `NewLine`（默认 CRLF）。窗体上的“换行”下拉框提供 CRLF/LF/CR，对应代码中的 `\r\n`、`\n`、`\r`；属性面板仍可作为默认值。`ReadExistingText()` 和 `ReceiveHex()` 只读取调用瞬间已到达的数据，不等待完整协议帧；`ReadLine()` 会同步等待配置的行结束符，受读取超时限制。

## 注意事项

- `DataReceived` 按 .NET `SerialPort` 模式在后台线程触发；EplStudio 将绑定的 EPL 处理子程序调度到所属窗体 UI 线程。事件不保证和每个字节一一对应，一次可能有多字节，也可能只收到帧的一部分。需要按协议缓冲/组帧，不能假设一次事件就是一条完整消息。
- 串口 API 是同步的。短小的 `WriteLine()`/`ReadExistingText()` 通常适合事件处理；若在 UI 事件中调用阻塞的 `ReadLine()`，最多阻塞到 `ReadTimeoutMs`。不要在 UI 线程等待很长超时。
- 设置 DTR/RTS 可能重置或改变设备状态；使用硬件流控制时不要同时手动启用 RTS。先确认设备接线和电气电平，不能将 RS-232 与 TTL UART 直接混接。
- 所属窗体关闭时组件自动释放串口；仍需在业务流程结束时显式调用 `Close()`，以便及时让其它程序使用端口。

## 参考

- [Microsoft Learn：SerialPort 类](https://learn.microsoft.com/dotnet/api/system.io.ports.serialport)
- [Microsoft Learn：SerialPort.DataReceived 事件](https://learn.microsoft.com/dotnet/api/system.io.ports.serialport.datareceived)（事件线程与通知时机注意事项）
- [Microsoft Learn：SerialPort.ReadTimeout 属性](https://learn.microsoft.com/dotnet/api/system.io.ports.serialport.readtimeout)
- [RJCP SerialPortStream](https://github.com/jcurl/RJCP.DLL.SerialPortStream)（另一个常见 .NET 串口实现；可用于需要异步流 I/O 的应用评估）


## 运行时增强（本轮完善）

在保留原有只读安全默认与写入授权机制的前提下，本轮为案例补充了运行时功能、控件与属性联动：

- **控件扩充**：新增 ComboBox 参数选择、CheckBox 开关、按钮、MultilineTextBox 滚动日志、Timer 定时器等控件，全部通过窗体设计器属性面板可配置。
- **运行时属性联动**：状态文字颜色随连接/成功/失败切换（`状态.Foreground = "#FF…"`）、按钮与下拉框 `IsEnabled` 随连接状态启停、组件属性（端口、波特率、通道、端点地址等）支持运行时赋值。
- **追加式日志**：操作/帧日志改为带时间戳的追加式记录（`日期时间.当前.ToString("HH:mm:ss")`），替代单行覆盖，便于对照通讯时序。
- **统计计数**：读取/写入/收发计数实时显示，可一键清零。

## 参数由代码写入（本轮完善）

界面输入不再只是“看着像能改”，而是每个案例都在连接前把值写回组件属性，属性面板只保留默认值：

- 地址/端口/超时：`PLC.RemoteAddress`、`PLC.Port`、`PLC.TimeoutMs`（EtherNet/IP）。
- 端点/超时：`SiemensUa.EndpointUrl`、`SiemensUa.TimeoutMs`（OPC UA）。
- 串口：`PortName`、`BaudRate`、`DataBits`、`Parity`、`StopBits`、`ReadTimeoutMs`、`WriteTimeoutMs`、`EncodingName`、`NewLine`、`DtrEnable`、`RtsEnable`。
- CAN：`Channel`、`BitrateKbps`、`ReadTimeoutMs`。
- Modbus：`TransportType`、`RemoteAddress`、`Port`、`TimeoutMs`、`UnitId`，RTU 另写 `SerialPortName`、`BaudRate`、`DataBits`、`Parity`、`StopBits`。
- FINS：`FinsUdp` / `FinsTcp` 的 `RemoteAddress`、`RemotePort`、`TimeoutMs`、`DestinationNode`、`SourceNode`、`ServiceId`。
- MQTT：`MqttBroker` / `MqttClient` / `MqttRpcServer` 的 `Host`、`Port`、`ClientId`，发布与订阅主题也从输入框读取。

所有数值输入都用 `整数.TryParse` 做范围校验，失败时只在状态区提示，不启动连接、不抛未处理异常。

## 定时器间隔可用代码设置

若要调整轮询节奏，可直接在代码里写：

```
轮询定时器.间隔 = 500;
```

`间隔` / `时间` 映射到 `Interval`（1–86400000 毫秒），代码赋值优先于属性面板。
串口波特率也可用中文 `波特率`（已按组件类型映射到 `BaudRate`）。
