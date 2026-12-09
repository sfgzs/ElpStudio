# C# 资源释放、值类型与分配观测

补上 `CSharpBasics`（只讲类型用法）与 `AdvancedTopics`（讲泛型/异步）都没有的内存与资源专题。所有结论都用**可观察的输出**验证，而不是让学生背规则。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。不写文件、不访问网络。

| 课 | 内容 |
|---|---|
| 1 | `IDisposable` / `using` 作用域与确定释放 |
| 2 | `struct` 按值复制 vs `class` 按引用复制 |
| 3 | `Span<int>` + `stackalloc` 栈上分配，边界校验 |
| 4 | `GC.GetAllocatedBytesForCurrentThread()` 观察 `List` 与装箱的分配 |

## 教学要点

- **`using` 是 try/finally 的语法糖**：`UsingDisposes` 在作用域结束后返回 `IsDisposed == true`，即使委托抛异常也会释放。
- **值类型复制的是值**：改 `b.X` 不影响 `a.X`；`class` 赋值只复制引用，改 `b.X` 会同时改到 `a.X`。这是集合、DTO 与并发代码里最常见的混淆来源。
- **`Span<T>` 不是「更快的所有数组」**：它是 `ref struct`，不能装箱、不能存到堆上、不能跨 `await`；用 `stackalloc` 时本案例把数量限制在 1–64 并显式校验，避免栈溢出。
- **分配测量是示意**：`GC.GetAllocatedBytesForCurrentThread()` 只统计当前线程，JIT 与运行时版本会影响数值，所以测试只断言「大于零」，不写死字节数。

## 边界

不讲 finalizer/`SafeHandle`/`IAsyncDisposable`、GC 代际与 LOH 调优、弱引用或 BenchmarkDotNet；`MeasureAllocation` 不是性能基准，不用于技术选型结论。
