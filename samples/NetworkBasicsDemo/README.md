# 原创网络协议调试工作台实训

> **已并入综合工作台**：本案例已并入 [`EplNetworkSuiteWorkbench`](../EplNetworkSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

这是一个原创网络教学工作台，组合主机诊断、HTTP API、可配置 TCP/UDP 调试台、TEXT/HEX 收发、时间戳日志、保存与重放。默认目标和接收绑定均为 localhost/loopback；服务端只监听 `127.0.0.1`。自动化通信测试只使用 loopback，不依赖公网或第三方服务。

## 案例界面和操作

从“教学案例 → 网络与通讯 → 原创网络协议调试工作台实训”打开，界面包含主机诊断、HTTP、TCP/UDP 调试和持久化日志：

1. **主机诊断**：输入 `localhost`，点击域名解析或 Ping。DNS 会返回解析到的地址；Ping 的假值可能表示目标屏蔽 ICMP，而不一定代表 TCP/HTTP 不通。“查看本机 IP”显示非回环网卡地址。
2. **HTTP/HTTPS API**：GET、JSON POST 和自定义方法请求可使用默认演示网址 `https://httpbin.org/anything`，需联网时该网址才可访问；建议将 URL 改为自己的测试 API。自定义请求支持一个 `名称: 值` 请求头（不要填真实令牌）及 JSON body。HTTP 下载文件也需目标可访问，文件保存在当前用户 LocalAppData 下的 `EplStudio/NetworkDemo/response.bin`。HTTP 非 2xx 状态、连接错误和超时都会报告异常。
3. **TCP 调试**：默认目标为 `127.0.0.1:19091`，先点“启动本机服务器”，再连接并发送。目标地址、端口、超时可编辑；本机服务器始终只绑定 loopback。`TEXT` 是 UTF-8 行协议；`HEX` 支持空格、冒号、短横线或连续十六进制数字，按给定接收长度读取原始字节。HEX 接收长度需与发送帧长度一致。组件支持 `SendBytes(byte[])` / `ReceiveBytes(length)` 和 HEX 包装；单次 TCP 帧上限 1 MiB。切换文本和原始字节时不会因文本 Reader 预读丢失数据。
4. **UDP 调试**：默认向 `127.0.0.1:19092` 发送数据报，接收器默认只绑定 `127.0.0.1`。支持 UTF-8 TEXT、原始 HEX/byte[] 数据报、可配置端口和有限超时；一次接收一个完整数据报，同步等待会占用 UI。点击“本机 UDP 回环”可在当前端口完成 TEXT/HEX 本机收发，无需另开终端；端口已被占用时会显示错误。仅当你自有或获准使用局域网时，才点击“获准局域网广播”，并将接收绑定地址填写为本机网卡地址；不允许通配 `0.0.0.0` 或绑定远程地址。UDP 单个数据报上限 65507 字节。

案例中每个网络按钮都捕获并显示可预期的运行错误；网络调用也写入控制台输出。

## EPL 命令速查

```epl
文本 页面 = HTTP获取("https://example.com", 10000);
文本 响应 = HTTP提交("https://example.com/api", "name=test", "application/x-www-form-urlencoded", 10000);
文本 JSON响应 = HTTP请求("PATCH", "https://example.com/api", "{}", "Authorization: Bearer token", "application/json", 10000);
文本 文件路径 = HTTP下载文件("https://example.com/file.zip", "downloads/file.zip", 30000);
文本 地址列表 = 域名解析("localhost");
文本 本机地址 = 本机IP地址();
逻辑 可达 = 网络Ping("127.0.0.1", 3000);
UDP发送文本("127.0.0.1", 9000, "hello");
UDP发送十六进制("127.0.0.1", 9000, "00 FF 41 7E");
文本 回环文本 = UDP回环文本(9000, "本机测试", 5000);
文本 回环HEX = UDP回环十六进制(9000, "00 FF 41 7E", 5000);
文本 十六进制报文 = UDP接收十六进制("127.0.0.1", 9000, 5000);
文本 本地时间 = 本地时间戳();
UDP广播文本(9000, "device-discovery");
文本 数据报 = UDP接收文本(9000, 5000);
文本 回环数据报 = UDP监听文本("127.0.0.1", 9000, 5000);
```

HTTP 自定义头按每行 `名称: 值` 传递，可传多行。例如 `HTTP请求("PATCH", 地址, "{\"device\":\"EPL\"}", "X-Request-Id: demo-1", "application/json", 10000)` 可用于带自定义方法、请求头和 JSON 正文的 API 调用；不要将真实令牌填入请求头或提交到案例源码。`HTTP下载文件` 会先写入目标目录中的临时文件，响应成功后再替换目标文件；单次下载最多 100 MiB。HTTP、DNS 和 Ping 都是同步调用，窗体中应设置合理超时；长任务应放到工作线程并通过 UI 线程更新控件。UDP 接收也会阻塞到收到一个数据报或超时。

显式代理请求和代理下载命令见“HTTP / HTTPS 正向代理请求实训”案例。代理函数只在调用者提供 proxyUrl 时使用指定的正向代理；既有 HTTP 函数行为不变并保留 .NET 系统代理配置。代理 URL 不得包含用户名/密码。HTTP 断点续传下载与代理续传见“HTTP 断点续传下载实训”；服务器需支持 Range 并提供可验证实体标识。

TCP 使用窗体设计器中的不可视 `TcpServer` / `TcpClient` 组件：服务端提供 `Start()`、`WaitForClient()`、`SendLine(text)`、`ReceiveLine()`、`SendBytes(byte[])`、`ReceiveBytes(length)`、`SendHex(text)`、`ReceiveHex(length)`、断开和停止；客户端提供对应的连接/收发接口。客户端的远端地址、端口和超时可在连接前通过 EPL 设置。文本行使用 UTF-8 + LF；原始字节按**指定字节长度**精确读取，TCP 本身不保留消息边界，实际协议必须自行实现分帧、最大长度、超时和断线恢复。UDP API 提供同样的原始 byte[] / HEX 与文本收发，并可显式绑定 loopback 或本机网卡地址。案例源码还提供 `TCP发送沙箱原始字节("payload.bin")` 与 `UDP发送沙箱原始字节(目标地址, 端口, "payload.bin")` 示例：从案例的 FileManager 沙箱读取原始字节；调用函数前请核对目标，函数不会自动运行。兼容旧函数 `UDP接收文本(port, timeout)` 仍会绑定所有接口；新案例优先使用 `UDP监听文本(bindAddress, port, timeout)`，限制为 loopback 或本机已配置地址。

日志可在窗口中查看时间戳，点击“保存会话日志”写入应用工作区 `NetworkDebugData/network-session.log`；“重放上次发送”会读取保存在工作区中的最后一组传输类型、地址、端口、超时、格式和内容，并再次发出。重放操作会产生真实网络流量，重放前请再次核对目标；不要把敏感报文保存或共享。网络 API 同步执行；超时收发会阻塞 UI，产品代码应使用后台任务并在线程安全的方式更新界面。自动化 TCP/UDP 回环测试均只用本机。

WebSocket 的短请求/响应可用 `WebSocket请求文本(url, message[, timeoutMs])`，每次新建连接发送一条并读取一条文本响应；需要在同一连接多次收发时，在设计器添加 `WebSocketClient` 非可视组件，配置 `Url`/`TimeoutMs` 后调用 `Connect()`、`SendText(text)`、`ReceiveText()` 和 `Disconnect()`。两种接口均支持 ws/wss、UTF-8 文本和 1 MiB 消息上限；连接/发送/接收为同步操作。长连接组件在窗体关闭时自动释放，接收由调用者显式触发。

## 网络和安全说明

- 这些 API 会发起真实 DNS、ICMP、HTTP、TCP 或 UDP 网络操作。公网示例只作为演示地址，不保证随时可用；部署时请使用自己的服务并遵守其条款。
- 不要在 EPL 源码中硬编码真实凭据；敏感 HTTP 请求头不应写入共享样例或提交到版本库。
- HTTP 下载限制为 100 MiB，并不会验证文件内容可信；下载后执行任何文件前必须自行验证来源与签名。
- UDP 是无连接、不保证送达的协议；广播只适用于 IPv4 局域网，不适合作为可靠命令传输。新的 UDP 接收 API 只允许绑定 loopback 或本机已配置 IPv4 地址，不开放远程/通配绑定。
- TCP 客户端目标可编辑，示例服务端仍只监听本机 `127.0.0.1`。对外连接需先确认授权；对外提供服务需另行配置监听地址、防火墙规则、身份认证和 TLS。此处 TCP 组件不提供 TLS。
- HEX 接口是实际字节收发，不是文本转义模拟。TCP `ReceiveBytes` / `ReceiveHex` 必须知道帧长；长度错误可能等待至超时或错位后续数据。UDP 保持单个数据报的边界，但不保证交付。
- FTP/显式 FTPS（含下载和上传断点续传）、SMTP/POP3 邮件、WebSocket 长连接客户端/服务端、显式 HTTP/HTTPS 正向代理和 HTTP 断点续传均有独立教学案例。请从“教学案例 → 网络与通讯”打开对应项目；案例不会在启动时连接外部服务。
