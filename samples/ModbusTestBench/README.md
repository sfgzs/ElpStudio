# Modbus 多传输协议测试台

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例把 `Modbus` 非可视组件接入窗体设计器和 EPL。基于 NModbus 提供 Modbus TCP、UDP、RTU 主站与服务器能力，并展示标准的四类数据区：Coils、Discrete Inputs、Holding Registers 和 Input Registers。主站可连接真实 TCP/UDP 服务器；另提供进程内本机模拟从站用于离线练习。真实设备连接需要网络可达及设备正确配置。

## 离线运行和参考实现

- 运行时通过 `NModbus` 与 `NModbus.Serial` NuGet 包提供协议实现；已生成程序所需依赖随应用输出。开发机首次构建/还原时仍需 NuGet 包缓存或可用包源。
- 组件的协议和生命周期结构参考 [NModbus](https://github.com/NModbus/NModbus)：其文档和实现支持 serial RTU、TCP、UDP；主站通过 `IModbusMaster` 读写，服务器使用 `IModbusSlaveNetwork`、`IModbusSlave` 和 `ISlaveDataStore`。本组件对 EPL 暴露强类型简化接口，并使用组件自身的数据存储作为服务器映射。
- 使用 NModbus 的 MIT 许可证；重新分发请保留第三方许可证声明。

## 案例界面与操作

界面参考常见 Modbus Poll / Workbench 调试器的工作流：顶部集中展示传输、目标地址、端口、Unit ID 和连接状态；中部将单点读、单点写分区；底部展示从站地址映射和最近操作。设计借鉴通用交互模式，不复制第三方产品的品牌或素材。

1. 打开“教学案例 → Modbus RTU/TCP/UDP 非可视组件示例”。界面启动时只启动本机模拟 Server (`127.0.0.1:1502`, Unit ID 1)，不会自动连接外部设备。
2. 连接真实服务器时，在顶部填写 IP/主机名（例如 `127.0.0.1`）、端口（标准端口 `502`）、传输方式、超时及设备 Unit ID，然后点击“连接 / 重连”。端口 `502` 必须有对应服务正在监听；若目标设备是本机演示 Server，可点击“本机仿真”自动切换为 `127.0.0.1:1502`。
3. 连接成功后，在“单点读取测试”输入从 0 开始的 PDU 地址（默认 100），可分别读取线圈、离散输入、保持寄存器和输入寄存器，也可一次读取全部四类数据区。寄存器/线圈地址和 Unit ID 按设备手册填写。
4. “更新演示寄存器”会改变本机映射值，方便重复观察读取结果。地址映射卡列出功能码、数据区、读写属性和默认示例值。
5. 写入默认锁定。只有核对服务器、Unit ID、地址及值后，才勾选“授权写入（会修改目标设备数据）”执行线圈或保持寄存器写入；写权限在每次操作后立即重新锁定。真实设备写入可能改变设备运行状态，请先确认设备处于安全状态。离散输入和输入寄存器为只读数据区。
6. “连接 / 重连”按当前 TCP/UDP、端口、超时和 Unit ID 重新连接 Client；“关闭连接”关闭 Client，但保留本机教学 Server，窗体关闭时两组件都会自动释放资源。
7. 窗体顶部可直接修改服务器 IP/主机名、端口、接收超时、Unit ID 与传输方式（TCP/UDP/RTU）；选择 RTU 时在同一卡片填写串口、波特率、数据位、校验、停止位。点击“连接 / 重连”时由代码写入 `ModbusClient` 组件。RTU 必须设置实际 COM 端口、波特率、数据位、校验、停止位和匹配的 Unit ID。案例窗体的 Client 支持真实 TCP/UDP 服务器；本机模拟 Server 固定为 TCP 127.0.0.1:1502。
8. 跨设备测试时先检查布线、串口共地/RS-485 收发器、串口格式、IP/端口、防火墙及设备 Unit ID。Modbus 传输操作是同步阻塞的；应在后台线程或由应用定时/任务调度执行，而不是高频直接阻塞 UI 线程。

## 组件配置

- `ConnectionMode`: `Client`（主站）或 `Server`（从站），默认 Client。
- `TransportType`: `TCP`、`UDP` 或 `RTU`。Client 的 `RemoteAddress` 是服务器主机/IP；Server 的 `RemoteAddress` 是绑定 IP，`0.0.0.0` 表示监听所有 IPv4 网卡。真实 Modbus TCP 通常使用端口 502；本机模拟器单独使用 1502，避免与其他服务冲突。
- `Port`、`TimeoutMs`、`UnitId` 用于网络端口、I/O 超时和 Modbus 单元 ID。主站发请求时使用 `UnitId`；服务器仅服务其配置的 Unit ID。
- RTU 属性：`SerialPortName`、`BaudRate`、`DataBits`、`Parity` (`None/Odd/Even/Mark/Space`)、`StopBits` (`One/Two/OnePointFive`)。串口打开期间配置不可修改。
- Client 写入 (`WriteSingleCoil`、`WriteSingleRegister`、`WriteMultipleCoils`、`WriteMultipleRegisters`) 默认由 `AllowWrites=false` 禁止；确认目标和地址后才显式启用。服务器模式中，协议客户端按标准 Modbus 功能码写入映射内的 coils/holding registers。
- 地址是 0 起始的 PDU 地址；不能混淆设备手册中常用的 40001/00001 显示编号。单次读保持/输入寄存器最多 125 个，单次读线圈/离散输入最多 2000 个。

## EPL API

```epl
Modbus1.Open();
无符号短整数 温度原始值 = Modbus1.ReadHoldingRegister(0);
变量 多个寄存器 = Modbus1.ReadHoldingRegisters(0, 4);
逻辑 运行状态 = Modbus1.ReadCoil(0);
Modbus1.Close();
```

主站读取 API：`ReadHoldingRegister(s)`、`ReadInputRegister(s)`、`ReadCoil(s)`、`ReadDiscreteInput(s)`；复数 API 返回 `ushort[]` 或 `bool[]`。主站写 API：`WriteSingleCoil(address, value)`、`WriteSingleRegister(address, value)`、`WriteMultipleCoils(address, "1,0,1")`、`WriteMultipleRegisters(address, "100,200,300")`。批量写字符串接受逗号、分号或空白分隔；写请求默认抛出明确异常，直到 `AllowWrites=true`。

服务器数据由组件实例中的四个数据区维护：`SetCoil` / `GetCoil`、`SetDiscreteInput` / `GetDiscreteInput`、`SetHoldingRegister` / `GetHoldingRegister`、`SetInputRegister` / `GetInputRegister`。用这些方法初始化或更新服务器值后调用 `Open()`；服务端关闭并重开不会清空数据区。

## 安全和限制

Modbus TCP/UDP/RTU 本身不提供用户身份验证或加密。Server 绑定 `0.0.0.0` 会暴露在所有网络接口；生产网络请使用隔离网络/防火墙/VPN 等外部保护，不要直接暴露到互联网。`AllowWrites` 只保护此组件作为 Client 的写操作，不能阻止其他 Modbus 客户端按协议向 Server 写入。请勿在真实生产设备上未经风险评估执行写操作。

服务器请求在后台处理；主站读写调用当前是同步的，网络延迟和设备超时可能阻塞调用线程。该组件不包含设备地址自动发现、TCP 加密、鉴权、自动轮询、寄存器缩放/字节序约定或厂商私有功能码。EPL 读写返回的 16 位寄存器值需由应用按 PLC 寄存器布局处理多字节数值与字节序。


## 运行时增强（本轮完善）

在保留原有只读安全默认与写入授权机制的前提下，本轮为案例补充了运行时功能、控件与属性联动：

- **控件扩充**：新增 ComboBox 参数选择、CheckBox 开关、按钮、MultilineTextBox 滚动日志、Timer 定时器等控件，全部通过窗体设计器属性面板可配置。
- **运行时属性联动**：状态文字颜色随连接/成功/失败切换（`状态.Foreground = "#FF…"`）、按钮与下拉框 `IsEnabled` 随连接状态启停、组件属性（端口、波特率、通道、端点地址等）支持运行时赋值。
- **连接态联动明细**：连接成功后「连接」按钮禁用、「断开」与「写入授权」按钮启用；断开后反转；状态文字按 就绪／成功／警告／错误 切换 `Foreground`，相关按钮与输入框用 `IsEnabled` 启停。属性调用集中在各处理器的 `连接`／`断开`／`初始化` 子程序中。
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

## 中文属性写法与代码优先

目标地址、端口、超时以代码赋值为准，属性面板中的值只是初始值。中文写法：

```
ModbusClient.地址 = "127.0.0.1";
ModbusClient.端口 = 502;
ModbusClient.超时 = 3000;
```

`地址`→`RemoteAddress`，`端口`→`Port`，`超时`→`TimeoutMs`。RTU 模式的串口名请使用 `SerialPortName`。
