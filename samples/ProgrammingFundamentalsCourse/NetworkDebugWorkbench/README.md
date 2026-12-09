# C# NuGet 网络调试工作台

这是一个 EplStudio 原生 C# WPF 教学工程，使用 `project.json` 引入 NuGet 包 `System.IO.Pipelines`。窗口由纯 C# 创建，不需要 Visual Studio 工程或 XAML。TCP 通过 `PipeReader` / `PipeWriter` 演示长度前缀分帧；UDP 按一个数据报收发。界面支持 IPv4 地址、端口、超时、UTF-8 文本与 HEX、收发时间戳、会话保存和确认后重放。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# NuGet 网络调试工作台”打开工程并按 F5。首次生成时 EplStudio 会从 NuGet 还原 `System.IO.Pipelines` 10.0.15；需要可用的 NuGet 源，之后可使用本机缓存。

1. 保持默认目标 `127.0.0.1:19095`，点击“启动本机回显服务”。服务只监听 loopback，不暴露到局域网。
2. 选择 TCP 或 UDP，选择文本或 HEX，输入报文并点击“发送”。TCP 报文前有 4 字节大端长度字段，UDP 的报文边界由数据报提供。
3. 修改超时观察超时行为；文本按 UTF-8 编码，HEX 输入可用空格、逗号、冒号或连字符分隔，也可输入连续偶数位十六进制数字。
4. “保存会话”只保存最近一次的传输类型、地址、端口、格式和载荷到用户 LocalAppData 下的案例目录；“重放上次发送”会先询问确认并再次产生真实网络流量。

## 学习重点与安全边界

- TCP 是字节流，不保留写入边界。本例通过 NuGet `System.IO.Pipelines` 按固定的 4 字节大端长度前缀读取完整帧，并拒绝超过 64 KiB 的帧；这只是教学协议，不是通用工业协议。
- UDP 保持单个数据报边界，但不保证送达；单个报文限制为 65,507 字节。
- 示例服务端固定绑定 `127.0.0.1`。客户端默认也使用 loopback；如需填写其他 IPv4 地址，只能连接自己拥有或获准测试的目标。案例不扫描网段、不自动探测设备，也不接受 DNS 名称或 IPv6 地址。
- 收发和服务端异常会显示在窗口日志中；超时或取消不会伪装成成功。不要在载荷或保存的会话中放入密码、令牌等秘密。
- `NetworkProtocolRules.cs` 把长度前缀、HEX 解码、字节显示和会话校验抽成纯规则，窗口只负责 UI 与 sockets；对应测试位于 `src/EplStudio.Tests/NetworkDebugWorkbenchTests.cs`。
