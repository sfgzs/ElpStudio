# Siemens OPC UA 读写教学案例

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例是可直接用 EplStudio 打开的 EPL 窗体工程，可连接 Siemens S7-1200/S7-1500（或兼容服务器）的真实 OPC UA Server，也可先运行由 OPC Foundation .NET OPC UA Server 实现的本机教学模拟服务器。模拟服务器只绑定 `127.0.0.1:4840`，仅在点击“启动本机模拟服务器”后监听；不会自动连接或自动启动服务。

## 先用本机模拟服务器

1. 点击“启动本机模拟服务器”。只有显式启动时才会在 `opc.tcp://127.0.0.1:4840` 监听；地址固定为 IPv4 回环，不接受远程连接。该本机教学端点使用 OPC UA `SecurityPolicy=None`，不要将其作为生产服务或改成外部监听。
2. 点击“连接”，在 NodeId 输入框保留 Objects 文件夹 `i=85` 并点“浏览子节点”，将列表中的 `Demo` NodeId 复制到输入框后再次浏览。`Counter` 是 Int32 可读写变量，`Temperature` 是每秒变化的只读 Double。对 `Counter` 可先读取；写入前仍需点击“显式启用写入”。对 `Temperature` 使用订阅/取消订阅验证变化。
3. 点击“停止模拟服务器”会断开客户端并关闭本机监听。应用退出时也会释放模拟服务器。

## 连接 Siemens PLC

1. 在 PLC 工程中启用 OPC UA Server，确认 CPU 固件、许可证/安全策略及 OPC UA 用户权限满足要求。
2. 从设备网络确认 PLC 的 OPC UA endpoint URL。案例默认 `opc.tcp://127.0.0.1:4840`；若连接远程 PLC，请先停止本机模拟服务器，在窗体“端点地址”和“超时 ms”输入框填写 PLC 的可达地址、端口与超时，点击“应用端点”（连接时也会自动应用），代码会写入 `SiemensUa.EndpointUrl` 与 `SiemensUa.TimeoutMs`。模拟服务器和真实服务器不可同时占用同一端口。
3. 按 PLC 地址空间检查 NodeId。示例 `ns=3;s=DataBlock.Enable` 只是格式示范，命名空间索引、标识符、访问权限和类型因项目配置而异。不要假定 Siemens PLC 一定使用 namespace index 3。
4. 在 EplStudio 打开案例并“生成并运行”，不会自动连接；先点击“连接”，再浏览指定对象的子节点，或用与节点数据类型匹配的读取按钮。点击“订阅变化”后，值通知会实时显示在结果区域；可使用“取消订阅”或“断开”停止。匿名连接仅在服务器允许匿名访问时可用；如需用户名认证，可在 EPL 中使用 `SiemensUa.Connect("用户名", "密码")`。不要把密码硬编码进共享工程。
5. 证书安全端点默认关闭。客户端仍拒绝未受信任证书；若启用服务器安全端点，应根据 PLC 配置设置安全模式/证书信任。仅在通过独立渠道核验服务器证书后，才考虑启用“接受未受信任的服务器证书”。

## 写入安全

组件的 `AllowWrites` 默认是 `false`。写入前必须确认 PLC、端点、NodeId、变量类型和设备安全状态，再点击“显式启用写入”。启用后示例提供 BOOL True、Int32 和字符串写入，并尝试回读；PLC 端拒绝写入、权限不足、类型不匹配或回读不同都会显示失败/结果。写入会改变真实 PLC 数据，**不要在生产设备或未授权的 PLC 上运行写入按钮**。再次打开项目时写入授权仍以工程配置为准，建议保持 `AllowWrites=false`，使用时在运行逻辑内由操作员明确授权。

## EPL 接口示例

```epl
SiemensUa.Connect();
逻辑 启用 = SiemensUa.ReadBool("ns=3;s=DataBlock.Enable");
整数 计数 = SiemensUa.ReadInt32("ns=3;s=DataBlock.Counter");
文本 状态 = SiemensUa.ReadString("ns=3;s=DataBlock.Message");
SiemensUa.Disconnect();
```

写入需在属性面板显式启用 `AllowWrites`，或由工程逻辑显式设置后再调用：

```epl
SiemensUa.AllowWrites = true;
SiemensUa.WriteValue("ns=3;s=DataBlock.Counter", 123);
```

支持 `BrowseNodes(nodeId)` 浏览当前节点的一层层级子节点，返回 NodeId、BrowseName、DisplayName 和节点类别；教学窗体使用 `BrowseNodeDescriptions(nodeId)` 显示格式化列表；`ReadValue`、`ReadBool`、`ReadSByte`、`ReadByte`、`ReadInt16`、`ReadUInt16`、`ReadInt32`、`ReadUInt32`、`ReadInt64`、`ReadUInt64`、`ReadFloat`、`ReadDouble`、`ReadString` 和通用 `WriteValue`；`SubscribeToControl(nodeId, controlName)` 实时推送监视值，`Unsubscribe(nodeId)` 停止单节点订阅。运行时 API 也提供 `Subscribe(nodeId, callback, samplingIntervalMs)` 和 `ValueChanged` 事件。返回 OPC UA 状态码为坏状态、连接失败、NodeId 无效或数据无法转换时会明确报错，不会以模拟值代替服务器响应。

## 参考

- [OPC Foundation UA-.NETStandard：官方 .NET Standard OPC UA 实现与示例](https://github.com/OPCFoundation/UA-.NETStandard)
- [Siemens S7-1200/S7-1500 OPC UA 文档入口](https://support.industry.siemens.com/)

端点、安全策略、证书、用户认证、NodeId 和数据写入权限以具体 CPU/固件及 TIA Portal 项目配置为准。此案例是客户端教学起点，不是自动浏览/配置 PLC 地址空间的工具。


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

端点地址与超时以代码赋值为准，属性面板中的值只是初始值。中文写法：

```
SiemensUa.地址 = "opc.tcp://127.0.0.1:4840";
SiemensUa.超时 = 5000;
```

`地址`→`EndpointUrl`，`超时`→`TimeoutMs`。
