# MQTT 工业消息工作台

> **已并入综合工作台**：本案例已并入 [`EplProtocolSuiteWorkbench`](../EplProtocolSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例把 `Mqtt` 非可视组件接入窗体设计器和 EPL，涵盖内嵌 Broker Server、Client 发布/订阅、带 correlation ID 的 RPC 请求/响应，以及单文件 MQTT 消息传输。默认仅使用本机 `127.0.0.1:18883`，无需公网 Broker 或互联网连接；Broker/Client 地址、端口、Client ID、订阅与发布主题都可以在窗体上修改，代码在打开连接前写入 `MqttBroker` / `MqttClient` / `MqttRpcServer` 组件。

## 操作流程（多窗口版）

本案例是**多窗口工作台**：一个连接中枢窗 + 四个功能子窗，用 `窗体名.窗口打开;` 互相跳转，共享状态集中在 `main.e`。窗体启动时仅启动回环地址上的内嵌 Broker，不访问网络外部目标。

1. **连接中枢（MainForm）**：设置 Broker/Client 地址端口（默认 `127.0.0.1:18883`）、TLS、保活、遗嘱，点“应用参数”再点“连接 Client”。案例创建两个 MQTT 客户端：一个用于业务主题与文件，一个订阅 `epl/rpc/+/request` 作为 RPC 服务端。
2. 点中枢上的四个导航按钮，分别打开 **发布订阅窗 / Rpc调用窗 / 文件传输窗 / 日志统计窗**；各子窗共享同一个 Client 连接，“返回连接中枢”可跳回。
3. **发布订阅窗**：填发布主题和内容，选 QoS、勾选保留消息，点“发布消息”；按“最近消息”查看主题和 payload；也可额外订阅/取消订阅其它主题。
4. **Rpc调用窗**：输入内容点“发送 RPC 请求”。Client 发布 `echo` 请求并按 correlation ID 等待返回；RPC Client 的 `处理RPC请求` 子程序读取 `LastRpcRequestId` / `LastRpcPayload` 并调用 `ReplyRpc`。
5. **文件传输窗**：填本机待发送文件路径，点“发送文件”；接收端订阅 `factory/line1/#` 后最近消息含原始文件字节，点“保存最近文件”写入 `MqttReceivedFiles`。文件名取主题最后一级，路径穿越和 Windows 保留设备名会被拒绝，不覆盖同名文件。
6. **日志统计窗**：集中显示带时间戳的操作日志和发布/收到/RPC 三个计数，每 0.5 秒自动刷新，可清空日志或清零统计。
7. 回到连接中枢点“停止 Broker”停止本机服务。关闭主窗体释放所有组件。

> **跨窗调用约定**：Mqtt 组件和操作逻辑（`执行发布` / `执行订阅` / `执行RPC` 等）都集中在 MainForm，子窗通过 `引用 MainForm;` 后用**裸名**调用这些方法；共享计数与日志缓冲放在 `main.e` 的静态变量，子窗通过 `引用 main;` 读写。所有子程序名跨代码页全局唯一。

## 设计器配置与 EPL API

在工具箱“通讯”类别添加 `Mqtt`。属性面板可配置默认值；运行中的实际值由窗体“应用参数”“连接 Client”写回。属性包括 `Role` (`Client` / `Server`)、地址、端口、超时、Client ID、RPC 主题前缀及可选 `MessageReceived` 处理子程序。Server 需要 IPv4 绑定地址，默认 `127.0.0.1`；Client 使用 TCP 连接。

```epl
MqttBroker.Open();
MqttClient.Open();
MqttClient.Subscribe("factory/line1/#");
MqttClient.Publish("factory/line1/status", "online");

MqttRpcServer.Open();
MqttRpcServer.EnableRpcServer();
文本 回复 = MqttClient.RequestRpc("echo", "hello");
MqttRpcServer.ReplyRpc(MqttRpcServer.LastRpcRequestId, "ok");

MqttClient.PublishFile("sample.bin", "factory/line1/files");
文本 保存位置 = MqttClient.SaveLastFile("MqttReceivedFiles");
```

支持方法：`Open` / `Close`、`Subscribe(topic)`、`Publish(topic,payload)`、`EnableRpcServer()`、`RequestRpc(method,payload)`、`ReplyRpc(correlationId,payload)`、`PublishFile(path,topic)`、`SaveLastFile(directory)`。Client 的发布订阅为 QoS 1；RPC 使用请求主题 `prefix/method/request`、响应主题和关联 ID。接收事件在 MQTT 网络回调线程触发；事件处理子程序避免直接操作 WPF 控件，UI 更新请使用应用提供的 UI 调度机制。

## 边界与安全

- MQTTnet 4.3.7 提供客户端与嵌入式 Broker。依赖由 Runtime NuGet 包提供；已还原/发布的应用不要求运行时再联网取库，开发者第一次还原包仍需本机 NuGet 缓存或可用包源。
- Broker 默认绑定 `127.0.0.1`，且示例不配置用户名/密码或 TLS。不要把未认证明文 Broker 暴露给不可信网络；跨设备部署前必须自行实施网络隔离、访问控制、认证和 TLS，并确认端口已获授权开放。
- 文件通过单条二进制 MQTT 消息发送，限制为 10 MiB；接收端按主题末级安全文件名落盘，不覆盖同名文件。大文件/断点续传不在此示例范围内。
- RPC、文件和网络操作为同步调用并受连接超时限制，避免在高频 UI 操作中直接调用。真实 Broker/跨设备部署需实际验证防火墙、证书与账户策略。

## 参考与许可

组件使用 MQTTnet（MIT License）。协议工作流参考 MQTT 发布/订阅和 request/response 常见模式；案例 UI 使用原创布局与通用工业信息面板交互，不复制特定产品素材。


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

Broker / Client / RPC 服务的地址与端口以代码赋值为准，属性面板中的值只是初始值。中文写法：

```
MqttBroker.地址 = "127.0.0.1";
MqttBroker.端口 = 18883;
MqttClient.地址 = "127.0.0.1";
MqttClient.端口 = 18883;
```

MQTT 的 `地址`→`Host`（不是 RemoteAddress），`端口`→`Port`。
