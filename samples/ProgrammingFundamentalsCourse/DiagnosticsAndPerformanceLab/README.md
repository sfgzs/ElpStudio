# C# 诊断与性能：结构化日志、脱敏与测量

`CapstoneWorkshop` 用了分层配置与控制台日志，但没有单独讲「日志该长什么样、性能该怎么量」。本案例补齐工程实践里最容易被忽略的两件事。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。日志条目只写入内存 `MemoryLogSink`，不落盘、不外发。

| 课 | 内容 |
|---|---|
| 1 | `LogEntry(Level, Message, TimestampUtc)` 与内存 Sink |
| 2 | 正则脱敏 `password=` / `token=` 等凭据 |
| 3 | `Stopwatch` + `GC.GetAllocatedBytesForCurrentThread()` 观测 |
| 4 | 结构化日志与性能测量的边界 |

## 教学要点

- **结构化 > 字符串拼接**：级别、消息、UTC 时间分开存，检索与聚合才有依据；时间用 `InvariantCulture` 的 ISO 格式，与 `DesignerLocalizationWorkbench` 的 UTC 原则一致。
- **凭据绝不进日志**：`Redact` 在写入 Sink 前统一替换，避免「先记录再想起来删」。这与 `docs/教学案例生产化路线图.md` 的安全门禁一致。
- **测量只是可观测信号**：`Stopwatch` 测墙钟、`GetAllocatedBytesForCurrentThread` 测当前线程分配，JIT 与机器负载都会影响；要下性能结论需要 BenchmarkDotNet 与多轮预热。
- `MemoryLogSink` 本身就是测试替身：断言条目数、级别和时间格式都不需要真实日志框架。

## 边界

不引入 `Microsoft.Extensions.Logging`、`ILogger` 提供者、OpenTelemetry 或 BenchmarkDotNet；不演示日志文件轮转、采样、异步批量写入或分布式追踪。
