# C# 实时推送：Channel 广播回环

`IndustrialWebWorkbench` 用 `BackgroundService` 生成确定性遥测，`ConcurrencyWorkshop` 教了 `Channel<T>`。本案例把两者接起来，演示**服务端向多个客户端广播**的语义，并对应到 SignalR 的核心概念。

## 运行

打开工程按 F5，输入 1–3 运行单课、0 全部、`q` 退出，或带 `--all`。全部在单进程内存完成，不绑定端口、不访问网络。

| 课 | 内容 |
|---|---|
| 1 | 单订阅者：发布 → 读取 → 断言内容一致 |
| 2 | 3 个订阅者同时收到同一条消息（扇出） |
| 3 | `Stop()` 后拒绝新订阅，并给出 SignalR 概念对照 |

## 与 SignalR 的对应关系

| 本案例 | SignalR |
|---|---|
| `RealtimeHub` | `Hub` 子类 |
| `Publish(message)` | `Clients.All.SendAsync(...)` |
| `Subscribe()` 返回 `ChannelReader` | 一个客户端连接 |
| 每个订阅者独立的 `Channel` | 每个连接的发送队列 |
| `Stop()` / `TryComplete()` | 连接关闭、取消令牌 |

`RealtimeRules.Format` 用 `InvariantCulture` 与 UTC，格式稳定可断言；`TryParseSample` 演示推送报文的字段校验。

## 为什么不用真实 SignalR

EplStudio 的 C# 工程以 `project.json` 直接编译，引入 ASP.NET Core / SignalR 包会增加还原与宿主配置负担。本案例刻意用 `System.Threading.Channels`（.NET 内置）复刻**广播语义**，让学员先理解「扇出、订阅、停止」；真实 SignalR 还要处理传输协商、重连、分组、粘滞会话与横向扩展背板，属于后续 Web 专题，不在本案例范围。

## 边界

没有真实网络、没有持久化、没有背压策略（用的是无界 Channel）、没有客户端断开检测；`RealtimeHub` 的订阅列表用锁保护，但不是生产级连接管理器。
