# C# 异步进阶：ConfigureAwait、流式异步与超时

`AdvancedTopics` 只讲了 `async/await` 基础与临时文件读写，`ConcurrencyWorkshop` 讲了 `Task.WhenAll` / `Channel`。本案例专门补齐**异步最容易踩的坑与进阶形态**。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。所有等待都在毫秒级，不访问网络或磁盘。

| 课 | 内容 |
|---|---|
| 1 | `ConfigureAwait(false)`、`CancellationToken` 与 `OperationCanceledException` |
| 2 | `IAsyncEnumerable<T>` + `await foreach` + `[EnumeratorCancellation]` |
| 3 | `ValueTask<T>`、`Task.WhenAny` + `CancellationTokenSource` 超时组合 |
| 4 | 同步上下文死锁与 `async void` 异常无法捕获（讲解，不故意制造死锁） |

## 教学要点

- **库代码用 `ConfigureAwait(false)`**：`AsyncRules` 是类库风格代码，不假设调用方的同步上下文；应用入口一路 `async` 到顶，不要在 UI 线程对 `Task` 调 `.Result` / `.Wait()`。
- **超时不等于取消**：`WithTimeoutAsync` 用 `Task.WhenAny` 返回超时结论，但**不擅自取消底层工作**；真实项目要明确「超时后是否继续、如何释放」，不能吞掉后台任务。
- **`async void` 只留给事件处理器**：异常无法被调用方捕获。设计器生成的按钮 Lambda 是同步 `void` 方法，若在其中 `async void` 会埋雷；需要在事件里做异步时应显式 `async Task` 方法并妥善处理异常。
- `ValueTask<T>` 只在同步完成常见、分配敏感的场景使用，不要无脑替换 `Task<T>`。

## 边界

`Task.Delay(1)` 只用于演示流式异步；没有真实 I/O、没有 `SynchronizationContext` 模拟（因此不演示真实死锁现场）、没有取消后资源清理的完整模式。行为测试覆盖取消、流序列、`ValueTask`、超时与立即完成分支。
