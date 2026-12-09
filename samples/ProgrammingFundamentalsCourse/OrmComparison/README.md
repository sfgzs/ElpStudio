# C# ORM 对照：EF Core 与 Dapper

这是一个 EplStudio 原生 C# 控制台教学工程，使用 `project.json` 引入 `Microsoft.EntityFrameworkCore.Sqlite`、`Dapper` 和 `Microsoft.Data.Sqlite`。同样一批工单分别经 EF Core 与 Dapper 写入本机临时 SQLite，再按相同规则对照查询结果。案例不依赖 Visual Studio `.csproj`、数据库服务、账号凭据或真实设备。

## 先修条件与学习目标

- 先修：`SqliteDataAccess`（ADO.NET、参数绑定、事务）与 `CSharpBasics` 的第 12 课（工单模型）。
- 学会区分：EF Core 的变更跟踪、`DbContext`/`DbSet`、`EnsureCreated` 与显式事务；Dapper 的连接生命周期、参数化 SQL、显式事务与结果映射。
- 学会把校验、时间格式和结果比较抽成共用规则，避免把规则差异误判为 ORM 差异。
- 明白本例只验证本地文件数据库行为，不是性能测试、迁移方案或生产 ORM 选型结论。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# ORM 对照：EF Core 与 Dapper”打开工程并按 F5。

1. 首次生成会还原固定版本包：`Microsoft.EntityFrameworkCore.Sqlite` 8.0.34、`Dapper` 2.1.66、`Microsoft.Data.Sqlite` 8.0.34。需要可用的 NuGet 源；之后可使用本机包缓存。还原失败时应检查网络和包源，不会静默降级版本。
2. 程序菜单输入 `1` 运行 EF Core 写入/查询，输入 `2` 运行 Dapper 写入/查询，两项都完成后输入 `3` 查看对照，输入 `0` 退出并清理临时数据库。
3. 也可带 `--all` 参数一次运行两种实现并输出对照。两种方式都在系统临时目录创建独立 SQLite 文件，退出时删除。

预期输出类似：

```text
C# ORM 对照：EF Core 与 Dapper（本机临时 SQLite）
[EF Core] 查询到 3 条工单：
  1 | P-101 | 更换轴承 | 2026-12-05T...
  2 | C-204 | 检查护罩 | 2026-12-05T...
  3 | A-010 | 压力表校验 | 2026-12-05T...
[Dapper] 查询到 3 条工单：
  ...
[对照] 结果一致：两种实现均返回 3 条工单
```

## 代码结构与知识点

| 文件 | 演示内容 |
|---|---|
| `WorkOrder.cs` | 输入草稿与持久化实体；EF Core 需要无参构造和可写属性 |
| `WorkOrderRules.cs` | 共用校验、UTC 时间戳格式和结果对照规则 |
| `EfCoreWorkOrderStore.cs` | `DbContext` 配置、`EnsureCreated`、`AddRange`/`SaveChanges`、`AsNoTracking` 与事务 |
| `DapperWorkOrderStore.cs` | `CREATE TABLE IF NOT EXISTS`、命名参数绑定、`BeginTransaction`、`Query<T>` 与手工映射 |
| `Program.cs` | UTF-8 输出、菜单、`--all` 入口、临时目录清理与失败提示 |

两个实现写入相同的表结构 `WorkOrders(Id, DeviceId, Description, CreatedAtUtc)`。EF Core 用模型配置表达字段约束；Dapper 用 SQL 的 `TEXT NOT NULL` 和案例代码的 `EnsureValid` 落实同样约束。SQLite 将 `DateTime` 存为 TEXT，案例统一用 UTC 往返格式写入和解析，比较时忽略数据库生成的 `Id`。

## 安全边界与练习

- 只在系统临时目录创建 SQLite 文件，不连接真实数据库、局域网地址或云端服务；不写入凭据。首次 NuGet 还原是唯一需要网络的步骤。
- 示例展示参数绑定（`@...`）而不是拼接 SQL；可把设备编号写成 `x';DROP TABLE WorkOrders;--`，它只会作为普通文本保存。
- 传入空白设备编号或描述会在批量写入前被拒绝，事务不会留下半批数据。这是离线校验练习，不替代数据库约束、并发控制或应用审计。
- `EnsureCreated` 适合教学初始化，不生成迁移历史；真实项目要评估迁移、索引、并发和备份恢复。Dapper 也不自动建表或迁移，这部分由应用负责。
- 本案例不是 ORM 性能基准，也不构成 EF Core/Dapper 的生产选型结论；不要在载荷或工单描述中填写真实敏感信息。
