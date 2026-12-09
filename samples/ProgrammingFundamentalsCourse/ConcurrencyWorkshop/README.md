# C# 并发与聚合实训

这是 EplStudio 原生 C# 控制台工程，演示三个容易互相混淆的概念：用 `Task.WhenAll` 并发执行但限制并发度、用 `Channel<T>` 做有界生产者/消费者聚合、在多个任务失败时收集全部错误而不是只看第一个异常。所有数据都在内存中，不写文件、不联网、不访问设备。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# 并发与聚合实训”打开工程并按 F5。

- 输入 `1`：8 个平方任务以最多 3 个并发执行，输出全部结果与观察到的最大并发数。
- 输入 `2`：3 个生产者各写 20 条到有界 `Channel`，2 个消费者求和并按 `value % 3` 分桶。
- 输入 `3`：5 个任务中有 2 个模拟失败，输出成功值和两条错误信息。
- 输入 `0`：退出。

## 代码结构

| 文件 | 知识点 |
|---|---|
| `ConcurrencyRules.cs` | `SemaphoreSlim` 限流、`Interlocked`/`Volatile` 观测并发、`Channel<T>.WriteAsync`、`ReadAllAsync`、`ConcurrentDictionary`、逐任务异常收集 |
| `Program.cs` | UTF-8 控制台菜单、示例输入与错误显示 |

`RunLimitedAsync` 先 `Task.WhenAll` 所有任务，但每个任务进入临界区前先等信号量；因此总耗时接近 `ceil(N/degree)` 批，而不是 N 批或完全无界。`AggregateViaChannelAsync` 用 64 条有界队列让生产者在消费者慢时等待，避免无界内存增长。`CollectErrorsAsync` 逐个 `await` 已完成或失败的任务，把 `OperationCanceledException` 重新抛出，其余异常汇总成列表。

## 练习与边界

- 把并发度从 3 改成 1，确认最大并发变成 1 且结果顺序不变。
- 把 `Channel` 容量从 64 改成 1，观察生产者等待但总和不变。
- 传入已取消的 `CancellationToken`，确认三个规则都会抛出 `OperationCanceledException`，不会伪装成功。
- 把消费者数量改为 0，规则会拒绝参数而不是静默丢失消息。

示例不含真实设备、线程优先级或死锁排查工具；`Interlocked`/`Volatile` 只用于教学观测，不能替代并发设计评审。行为测试位于 `src/EplStudio.Tests/ConcurrencyWorkshopTests.cs`。
