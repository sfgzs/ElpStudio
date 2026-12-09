# EtherNet/IP 外部仿真器读写案例（默认只读）

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例是可直接用 EplStudio 打开的 EPL 窗体工程。它使用 EtherNet/IP TCP 显式消息连接到**独立运行**的 HSL `AllenBradleyServer` 仿真器 `127.0.0.1:44818`，通过 CIP `Unconnected Send`（服务码 `0x52`）封装 Logix Read/Write Tag 请求。EplStudio 不会启动、托管或模拟 PLC 服务；案例首次打开时只读。写入默认关闭；用户点击“启用仿真写入”或任一写入按钮时，组件会显式启用写入。运行时组件还会为严格匹配 `127.0.0.1:44818` 的仿真器目标自动执行同一受限启用，避免旧版教学程序遗漏启用调用；其它地址/端口仍需显式配置 `AllowWrites=true`。

## 准备仿真器

1. 在本机另行安装并启动兼容 Logix 显式消息的 EtherNet/IP 仿真器。
2. 在仿真器中监听 IPv4 回环地址 `127.0.0.1`、TCP 端口 `44818`。请勿把该端口转发给真实 PLC 或生产网络。
3. 在仿真器中创建或确认存在要读写的标签，并为仿真器本身配置相应的控制器/程序作用域与访问权限。标签名称取决于仿真器工程；窗体中的地址可编辑。
4. 在 EplStudio 打开本案例并点击“生成并运行”，然后点击“连接”。若连接失败，请先确认外部仿真器正在监听该地址和端口；本案例不会自动启动服务，也不会用内置模拟数据伪装连接成功。

窗体提供目标 IP、端口、超时输入框，默认 `127.0.0.1:44818` / `3000 ms`；连接前由代码写入 `PLC.RemoteAddress`、`PLC.Port`、`PLC.TimeoutMs` 并校验端口 1–65535、超时 100–60000 ms。`AllowWrites=false` 仍为默认值。写入按钮会在发出请求前显式启用写入；运行时对该精确本机端点也提供安全兜底，旧版案例遗漏启用调用时仍可写入仿真器。写入会修改仿真器状态；确认本机端口确实由教学仿真器提供后再点击写入，切勿连接或转发到真实/生产设备。修改目标地址或端口会关闭仿真写入；只有 `127.0.0.1:44818` 允许“启用仿真写入”，远程 PLC 请使用真实 PLC 的写入授权流程。

## 界面和标签示例

界面包含连接状态、可编辑的读取/写入标签地址、BOOL/BYTE/SINT/INT/UINT/DINT/LINT/REAL/STRING 类型化读写、原始 CIP 数据读取以及写后回读校验。SHORT 对应 CIP INT，USHORT 对应 CIP UINT（编码与 INT 相同），LONG 对应 CIP LINT；整数均按小端序编解码。地址示例与 HSL Demo `FormCipServer` 中预置的标签对应：

| 地址 | 用途 |
| --- | --- |
| `A1[0]` | REAL 数组首元素 |
| `A` | INT 全局标签 |
| `B` | DINT 全局标签 |
| `C` | REAL 全局标签 |
| `D[0]` | INT 数组元素 |
| `E` | BOOL 全局标签 |
| `AB.C[0]` | INT 结构成员数组元素 |
| `F` / `G[0]` | HSL Demo 的 STRING / STRING 数组元素 |
| `M[0]` | UINT 数组元素 |
| `N` | LINT / LONG |

BOOL 写入会先读取目标标签 CIP 类型，再用 BOOL、SINT 或 INT 对应的正确写入类型发送。这样 `A` 这类 INT 标签也可以安全写入逻辑 0/1 并正确回读；REAL/DINT 等不兼容标签会被明确拒绝。若 `BoolAsInt=true`，则保留强制 INT 0/1 写入行为。

Logix STRING 采用 `LEN` + `DATA` 布局；读时校验长度后解码，默认 UTF-8，也可显式传入 `"ASCII"`、`"UTF-8"` 等 .NET 编码名称。写时先更新 `.DATA[0]`，再写 `.LEN`，并拒绝超出已知数据区容量的值。HSL Demo 的 `F` 标签在线路上以 CIP `0xD0` 返回“16 位字节长度 + 文本”，响应不暴露最大容量；写入时需传已确认的容量参数。案例界面提供“容量字节”输入，HSL Demo 的 `F` 标签按其 `AddTagValue("F", "12345", 100)` 定义时填 `100`；如果服务端配置不同，必须填写实际容量。D0 字符串按长度前缀 + 固定容量缓冲区写入；HSL Demo 的 DATA 写入实现按 ASCII 处理，因此非 ASCII 写入不能保证无损；其他 PLC 的字符串编码/结构和容量应按设备配置确认。
BYTE/SINT 都使用 CIP `0xC2`，但分别按无符号/有符号解释；样例没有默认 SINT 标签，需在仿真器中另建适配标签。INT/UINT 都使用 CIP `0xC3`，按有符号/无符号解释。

Logix 符号路径支持全局标签、程序作用域、结构成员及数组下标；截图中 `type=...`、`class=...`、`slot=...` 一类厂商专用地址扩展不属于当前支持范围。

## GitHub 参考

实现按 EtherNet/IP 显式消息流程建立/注销会话，并按 HSL `AllenBradleyNet` 的格式将 CIP 标签读写请求封装到 `Unconnected Send` 中。参考了 GitHub 上 HSL 的 [AllenBradleyNet helper](https://github.com/HslCommunication-Community/HslCommunication-Community/tree/master/HslCommunication_Net45/Profinet/AllenBradley) 和 [Demo FormCipServer](https://github.com/dathlin/HslCommunication/tree/master/HslCommunicationDemo/PLC/AllenBrandly)，以及 [EEIP.NET](https://github.com/rossmann-engineering/EEIP.NET)、[pycomm3](https://github.com/ottowayi/pycomm3) / [libplctag](https://github.com/libplctag/libplctag) 的会话生命周期、Logix 标签地址、读写和错误处理思路。HSL 服务端字符串结构参考其 `AllenBradleyServer.ReadString/Write` 的 `LEN` + `DATA` 布局；本案例没有复制这些项目代码，也不是完整 PLC 浏览器，不支持标签枚举、任意 UDT 解析、分片读写或 Multiple Service Packet。

- [HSLCommunication：AllenBradleyNet 与 CIP helper](https://github.com/HslCommunication-Community/HslCommunication-Community/tree/master/HslCommunication_Net45/Profinet/AllenBradley)
- [HSLCommunication Demo：FormCipServer](https://github.com/dathlin/HslCommunication/tree/master/HslCommunicationDemo/PLC/AllenBrandly)
- [EEIP.NET：EtherNet/IP 显式/隐式消息示例](https://github.com/rossmann-engineering/EEIP.NET)
- [pycomm3：LogixDriver 使用说明](https://pycomm3.readthedocs.io/en/latest/usage/logixdriver.html)
- [pycomm3：标签读取/写入示例](https://pycomm3.readthedocs.io/en/latest/examples/basic_rw_examples.html)
- [libplctag：API 与 tag 生命周期](https://github.com/libplctag/libplctag/wiki/API)


## 运行时增强（本轮完善）

在保留原有只读安全默认与写入授权机制的前提下，本轮为案例补充了运行时功能、控件与属性联动：

- **控件扩充**：新增 ComboBox 参数选择、CheckBox 开关、按钮、MultilineTextBox 滚动日志、Timer 定时器等控件，全部通过窗体设计器属性面板可配置。
- **运行时属性联动**：状态文字颜色随连接/成功/失败切换（`状态.Foreground = "#FF…"`）、按钮与下拉框 `IsEnabled` 随连接状态启停、组件属性在连接前由代码赋值：`PLC.RemoteAddress` / `PLC.Port` / `PLC.TimeoutMs`。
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

属性面板中的地址、端口、超时只是**初始值**；运行时以代码赋值为准（代码赋值发生在组件创建之后）。
代码里可直接写中文简写，例如：

```
PLC.地址 = "127.0.0.1";
PLC.端口 = 44818;
PLC.超时 = 3000;
```

`地址`→`RemoteAddress`，`端口`→`Port`，`超时`→`TimeoutMs`；英文属性名同样可用。
