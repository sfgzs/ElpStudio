# C# 测试进阶：替身、依赖注入与集成断言

`UnitTestingBasics` 教了 AAA、`[Theory]` 和异常断言，但规则都是纯函数。本案例把测试对象换成**依赖外部状态的服务**，演示如何用替身与依赖注入让它可测。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。不连接数据库、不读系统时间以外的资源。

| 课 | 内容 |
|---|---|
| 1 | `FakeWorkOrderStore` + `FixedClock` 注入，断言重复保护与调用计数 |
| 2 | 注入 `FailOnSave` 故障，验证异常传播且不留部分数据 |
| 3 | Stub / Fake / Mock 的区别与覆盖率的局限 |
| 4 | 单元测试 vs 集成测试的分层 |

## 教学要点

- **依赖注入让「时间」和「存储」变成可替换参数**：`WorkOrderService` 只认 `IClock` / `IWorkOrderStore`，测试不需要 `DateTime.UtcNow` 或真实数据库就能覆盖重复、故障和边界。
- **Fake 有行为、Mock 校验交互**：`FakeWorkOrderStore` 维护 `Items` 并统计 `SaveCalls`，既能支撑状态断言也能支撑交互断言；`FixedClock` 是典型 Stub。
- **失败路径也要断言**：`FailOnSave` 时异常必须向上传播，`Items` 必须为空——这正是 `docs/教学案例生产化路线图.md` 要求的「不吞异常、不伪报成功」。
- 覆盖率只说明执行过，不说明断言有效；优先补边界与异常分支。

## 边界

不引入 Moq/NSubstitute 等 mocking 框架，不演示 `WebApplicationFactory` 或真实数据库集成测试；`IntegrationBoundary` 只是分层说明，不实际建库。
