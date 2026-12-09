# CAN 通讯控件教学案例

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例演示设计器中的非可视 `CanBus` 组件，通过 PEAK PCAN-Basic 驱动读取经典 CAN（CAN 2.0）帧。示例默认只接收，使用 100 ms 定时器非阻塞轮询，并显示最近帧的 ID、帧类型、数据长度和十六进制载荷。组件不实现 CAN FD、CANopen 或 J1939 等更高层协议。

## 环境与运行

1. 运行真实硬件前，必须安装 PEAK PCAN 驱动；API 原生 DLL 也必须与 EplStudio 位数一致（当前为 64 位）。原生 DLL 本身不能代替设备驱动。
2. 若团队已取得 PEAK 文件的合法离线分发来源，可将整套对应架构的原生 DLL 放入 `src/EplStudio.Runtime/Native`，例如 `Native/win-x64/native/PCANBasic.dll`，然后构建 EplStudio。构建会将 DLL 预置到 IDE 和生成的 CAN 程序中，使用时无需联网或额外设置 `PCAN_BASIC_DLL`。也可在构建时将 MSBuild 属性 `PCAN_BASIC_NATIVE_DIR` 指向包含 `win-x64/native`（及可选 `win-x86/native`）子目录的离线文件夹。
3. PEAK 官方 NuGet 包 `Peak.PCANBasic.NET` 只包含 .NET 接口，不包含 Windows 原生 `PCANBasic.dll`；需要从 PEAK 官方驱动/API 安装包获得原生文件。不要从来历不明的 NuGet 包或网站获取、替换 DLL。没有预置文件时，程序仍会探测 PEAK 常见安装目录；自定义单 DLL 路径可使用 `PCAN_BASIC_DLL`。
4. 在 EplStudio 打开 `project.json`，在窗体上选择 PCAN 通道（例如 `PCAN_USBBUS1`）、总线波特率和接收超时，点击“应用参数”或“打开接收”时由代码写入 `CAN1.Channel`、`CAN1.BitrateKbps`、`CAN1.ReadTimeoutMs`。两端波特率必须一致；以设备手册和总线配置为准。
5. 生成并运行，点击“打开接收”开始读取，点击“停止接收”停止轮询并释放通道。若未收到帧，检查适配器通道、驱动、总线供电/接线、终端电阻和波特率。
6. 本案例不发送报文。CAN 总线可能连接车辆或执行器，错误报文会改变设备行为。仅在断开执行器/车辆并隔离的实验台上测试发送；不要通过生产设备或车辆验证。

## 组件接口

```epl
CAN1.Open();
如果 (CAN1.TryReceive()) {
	长整数 帧ID = CAN1.LastId;
	整数 长度 = CAN1.LastLength;
	逻辑 扩展帧 = CAN1.LastIsExtended;
	文本 数据 = CAN1.LastDataHex;
}
CAN1.Close();
```

`TryReceive()` 无帧时立即返回假；有帧时返回真并更新 `LastId`、`LastLength`、`LastIsExtended` 和 `LastDataHex`。`Receive()` 则最多等待配置的 `ReadTimeoutMs`，会阻塞调用线程，GUI 事件中应优先采用定时器轮询 `TryReceive()`。标准帧 ID 范围为 0–0x7FF，扩展帧为 0–0x1FFFFFFF；十六进制数据允许空格、逗号、冒号或连字符分隔，经典 CAN 每帧最多 8 字节。

`SendFrame(id, hex)` 和 `SendExtendedFrame(id, hex)` 的发送功能默认受 `AllowTransmit=false` 保护。只有在隔离的实验台确认没有车辆、执行器或生产设备连接后，才可在属性面板显式启用；发送方法仍会校验 ID 和 8 字节载荷上限。

## 注意事项

- 组件使用 PCAN-Basic 通道 ID；例如 `PCAN_USBBUS1` 映射到 PEAK USB 通道 1。其他厂商适配器不兼容此后端。
- 组件处理的是原始经典 CAN 帧，不会解释信号缩放、字节序或应用层协议；请依据目标设备协议解析数据。
- 关闭窗口时会自动释放 CAN 通道；应用代码仍建议在停止采集流程时显式调用 `Close()`。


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

定时器的触发间隔既可以在属性面板设置，也可以直接在代码里写中文简写：

```
轮询定时器.间隔 = 500;
轮询定时器.时间 = 1000;
```

`间隔` / `时间` 都会映射到真实属性 `Interval`（1–86400000 毫秒）；代码赋值优先于属性面板。
