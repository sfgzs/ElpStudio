# C# EF Core 迁移、备份与并发实训

这是 EplStudio 原生 C# 控制台工程，补齐 `OrmComparison` / `IndustrialWebWorkbench` 只用 `EnsureCreated` 留下的三个教学缺口：**版本化结构迁移、备份恢复、乐观并发冲突**。所有数据库都在系统临时目录，退出时清理；不连接数据库服务、不写入用户数据。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# EF Core 迁移、备份与并发实训”打开工程并按 F5。首次生成还原 `Microsoft.EntityFrameworkCore.Sqlite` 与 `Microsoft.Data.Sqlite` 8.0.34。

菜单顺序建议：`1` 初始化迁移 → `2` 新建工单 → `3` 用当前行版本更新 → `4` 备份 → `5` 恢复 → `0` 退出。再试一次：执行 `3` 后仍用旧行版本更新，会看到并发冲突提示。

## 迁移设计

| 版本 | 变更 | 实现 |
|---|---|---|
| 0 → 1 | 创建 `WorkOrders(Id, DeviceId, Description, CreatedAtUtc)` | 事务内执行 DDL 并写 `PRAGMA user_version = 1` |
| 1 → 2 | 增加 `Priority`、`RowVersion` 两列 | 事务内 `ALTER TABLE` 并写 `PRAGMA user_version = 2` |
| > 2 | 高于本案例支持版本 | 明确拒绝，防止旧程序误写新结构 |

这里用 `user_version` 表达版本，便于离线教学；真实项目仍应使用 EF Core 的 `dotnet ef migrations` 生成迁移历史，并在目标环境审查后执行。迁移 SQL 放在事务内，任一步失败会回滚，不会留下半升级结构。

## 并发与备份

- `RowVersion` 配置为 EF Core 并发令牌。更新时把读取到的版本作为 `OriginalValue`，成功则版本 +1；如果另一个写入者已改过，同一版本更新返回 `false`，不覆盖对方数据。
- `BackupAsync` 用 SQLite `VACUUM INTO` 生成一致性备份文件；`RestoreAsync` 在确认没有活动连接后用备份覆盖原库。
- 案例不主动破坏数据库文件；学员可手动删除原库再执行恢复，观察结构和数据是否回到备份点。这不是高负载、断电或容灾演练。

## 练习与边界

- 初始化一个手工设置 `PRAGMA user_version = 99` 的库，确认程序拒绝而不是继续写入。
- 新建两个工单，各取版本后用同一版本更新，确认只有一个成功。
- 备份后新增工单，再恢复备份，确认新增工单消失、备份点数据保留。
- 为下次迁移写一条“新增字段 + 回填默认值”的 SQL，并先写测试再执行。

行为测试位于 `src/EplStudio.Tests/EfCoreMigrationsLabTests.cs`，覆盖版本升级、幂等初始化、未来版本拒绝、乐观并发、备份与恢复。示例只验证本地 SQLite 行为，不代表生产迁移、备份策略或并发控制已经过现场验收。
