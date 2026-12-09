# 欧姆龙 FINS UDP/TCP 教学案例

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例界面按常见 PLC 通讯测试工具的紧凑布局组织：顶部连接参数，中部左右分栏的字读取/写入测试区，底部地址示例、协议说明和安全须知分页。默认目标是 `127.0.0.1:9600`，启动不自动连接，项目不包含 PLC 仿真器。

## 操作

1. 选择 UDP 或 TCP，设置目标 IPv4、端口、超时、目标节点 DA1、源节点 SA1 和服务 ID，再点击“创建连接”。默认 `127.0.0.1:9600` 只连接运行本程序的这台电脑；只有 PLC、FINS 网关或模拟器确实在本机监听时才能使用。UDP 没有握手，套接字创建成功不代表设备可达；需收到有效读响应。
2. 输入 FINS 字地址（例如 `DM100`、`CIO100`、`CIO100.3`、`W100`、`H100`、`A100`、`EM100`、`EM0._100`、`TIM0`、`CNT0`、`IR0`、`DR0`），选择数据类型后读取。`WORD` 支持 1-199 字并可选择 Dec/Hex；BOOL、INT、UINT 占 1 字，DINT、UDINT、REAL 占连续 2 字。“字数”只用于 WORD 数组。运行库 `ParseAddress` 支持的完整地址类型见“地址示例 / TIM-CNT-IR-DR-CF”分页。
3. 单值写入前核对连接目标、节点号、区域、地址、类型和值，在隔离测试设备上勾选一次性授权后点击“写入”。BOOL 接受 `1/0`、`true/false` 和 `是/否`（不区分英文大小写）；其他值会在发送前明确报错。程序收到写入应答后立即锁回写权限，再按相同类型读取该地址；BOOL 回读与目标不一致会报告校验失败，不能仅凭 FINS 写入应答判断成功。若写入应答成功但回读失败，先检查 PLC 当前值，不要盲目重复写入。
4. 十六进制 WORD 读数使用 4 位大写格式显示（例如 `0x00AF`），由案例内的 EPL 函数格式化。32 位类型按高字在前组合，REAL 按 IEEE-754 binary32 解释。
5. 测试完毕，选择当前协议后点击“关闭”。

BOOL 在本案例中表示一个逻辑点。对 `D/CIO/W/H/A/E` 字区追加 `.0`–`.15` 位号（如 `CIO100.3`）时，BOOL 按该位读写；不带位号时按整字非零判断（0 为 false，非零为 true），写入只写 0 或 1。`DM/EM` 属于字区，BOOL 仍按整字判断，不要写 `.bit`。TIM/CNT 地址的 BOOL 读取的是完成标志（位 0），为只读。字符串读写、批量历史表与实时性能统计**在本组件的真实设备读写路径上仍未实现**；它们的离线教学版（LEN+DATA 布局、批量历史表结构、五项性能统计）已由 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的 `OpcFinsLab` 子窗口补齐，但那里只生成结构与计划，不连接真实 PLC。趋势曲线请改用 `TemperaturePressureTrend` / `IndustrialHistorianDemo`。

## 协议和安全边界

- FINS 命令为 Memory Area Read (`0x0101`) 与 Memory Area Write (`0x0102`)。读操作支持 1-199 个字，写操作仅支持单字。
- 写入默认关闭。授权勾选仅是一次性操作确认，不替代账户权限、PLC 联锁或现场安全流程。
- PLC 写入可能改变设备状态。仅在隔离测试 PLC 或可信仿真环境练习，不要在生产设备上试写。
- 地址范围、内存区支持、网络节点配置及 FINS/TCP 节点协商行为与设备型号有关；请以 PLC 手册为准。案例没有内置模拟器，不能仅凭 TCP 握手成功认定设备兼容。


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
FinsUdp.地址 = "127.0.0.1";
FinsUdp.端口 = 9600;
FinsTcp.地址 = "127.0.0.1";
FinsTcp.端口 = 9600;
```

`地址`→`RemoteAddress`，`端口`→`RemotePort`，`超时`→`TimeoutMs`；UDP 与 TCP 分别配置。
