# C# ADO.NET 与本机 SQLite

此 EplStudio 原生 C# / .NET 8 控制台工程用 `Microsoft.Data.Sqlite` 展示连接/命令/读取器生命周期、参数化 SQL、显式事务和本机数据读取。工程清单使用 `project.json`，NuGet 包由 EplStudio 还原，不使用 Visual Studio `.csproj`。SQLite 是本机文件，无需公网、数据库服务或连接凭据。每次运行在系统临时目录创建唯一数据库，结束后删除；不要替换成重要数据路径。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → ADO.NET 与 SQLite 数据访问”打开工程，首次生成时 EplStudio 会从 NuGet 还原 `Microsoft.Data.Sqlite` 8.0.34。包还原需要 NuGet 源可用；之后可使用本机缓存离线生成。按 F5 运行后，控制台应显示结构迁移与重复初始化、事务提交、失败批次回滚、参数化输入，以及三条工单数据；若任一断言失败，程序会明确报错，不会伪报成功。

## 学习步骤

1. 阅读 `SqliteWorkOrderStore.Initialize()`：以 `PRAGMA user_version` 追踪结构版本，在事务内创建表并升级版本；重复初始化安全，未知的较新版本会明确拒绝。
2. 阅读 `AddBatch()`：用 `$deviceId` 等绑定参数而非字符串拼接；同一批写入共用事务，只有全部成功才 `Commit()`。
3. 观察第二个批次包含空设备号：写入过程中抛出参数验证错误，事务释放时回滚；数据库记录数仍为两条。
4. 观察看起来像 SQL 命令的设备号：它作为参数写入普通文本，不会删除表。
5. 阅读 `GetAll()`：`SqliteDataReader` 顺序读取并映射为类型化记录；连接和读取器都会释放。

## 设计与边界

- 连接字符串由数据库文件路径构造，连接不跨调用长期持有；临时文件名带随机标识，避免改写用户现有数据库。
- 数据输入同时经过应用层验证和 SQLite `CHECK` 约束；参数绑定只适用于值，不能拿参数代替表名/列名。
- 批处理失败不吞异常；事务不提交即由 provider 回滚，不会返回成功形状的结果。
- SQLite 文件适合本地练习，不等同远程数据库。生产场景还需评估并发、备份、权限、迁移策略和目标数据库 provider。
- `Microsoft.EntityFrameworkCore.InMemory` 是测试 provider，不能验证 SQLite/SQL Server 的 SQL 方言、事务或 provider 特定行为。需要测试数据库行为时，使用临时 SQLite 文件并清理。
