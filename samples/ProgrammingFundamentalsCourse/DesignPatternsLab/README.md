# C# 设计模式入门：策略、工厂、仓储与装饰器

`CapstoneWorkshop` 用了依赖注入、`UnitTestingBasics` 把规则拆成纯函数，但课程里没有一处专门讲「为什么这样拆」。本案例用**同一个工单域**把四个最实用的模式串起来。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。全部为内存对象，不连数据库。

| 课 | 模式 | 对应 SOLID |
|---|---|---|
| 1 | 策略 `IDiscountStrategy` + 简单工厂 `StrategyFactory` | O / D |
| 2 | 仓储 `IWorkOrderRepository` + 内存实现 | S / D |
| 3 | 装饰器 `LoggingRepository` 记录调用 | O / S |
| 4 | 用 SOLID 逐条解释前三课的拆分 | — |

## 教学要点

- **策略替代 `if/else`**：`Quote` 只依赖 `IDiscountStrategy`，新增客户类型不必改业务函数；工厂负责「选哪个实现」，未知类型显式抛异常而不是静默走默认分支。
- **仓储隔离持久化**：`PatternRules.PendingOrders` 只认接口，测试可以传内存实现，不需要 SQLite。这就是 `CapstoneWorkshop` 能不启动数据库做测试的原因。
- **装饰器不改原对象**：`LoggingRepository` 实现同一接口、包装原仓储，`Calls` 记录调用但底层数据仍由 `InMemoryWorkOrderRepository` 持有。
- 全部规则都是纯函数/内存对象，可直接写 `[Theory]`：`Quote` 覆盖 regular/vip/非法类型/负金额，`PendingOrders` 覆盖空仓储与混合状态，装饰器断言调用日志条数。

## 边界

只演示四个模式的最小形态；不涉及 DI 容器注册、生命周期、泛型仓储、UnitOfWork、AOP 代理或 23 种 GoF 模式的完整清单。工厂是简单静态工厂，不是抽象工厂/工厂方法。
