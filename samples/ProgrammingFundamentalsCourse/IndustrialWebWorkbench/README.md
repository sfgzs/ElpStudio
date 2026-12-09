# C# 工业 Web 工作台：本机 API + SQLite + 仿真设备

这是 EplStudio 原生 C# Web 教学工程，把三个阶段的能力串在同一条可复现路径上：**ASP.NET Core 本机 REST API → SQLite 持久化 → 离线工业仿真**。服务只绑定 `http://127.0.0.1:5091`，数据在启动时创建的系统临时 SQLite 文件中，退出时删除；不连接真实 PLC、串口、数据库服务、局域网或公网，也不需要账号凭据。

## 先修条件与学习目标

- 先修：`AspNetStarter`（路由、JSON 校验、状态码）、`SqliteDataAccess` / `OrmComparison`（参数化与事务）、`IndustrialDesktop`（事件与取消）。
- Web：用最小 API 表达资源、状态码、请求体大小限制和 JSON 校验。
- 数据库：用 EF Core `EnsureCreated` 初始化本机 SQLite，把工单、遥测和报警落库，并由统一仓储串行化访问。
- 工业：用 `BackgroundService` 做确定性仿真，按固定公式生成温度/压力，超过阈值时产生教学报警并支持确认（active → acknowledged）。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# 工业 Web 工作台”打开工程并按 F5。首次生成会还原固定版本 `Microsoft.EntityFrameworkCore.Sqlite` 8.0.34；之后可用本机包缓存。IDE 输出显示实际监听地址。

也可加 `--self-test` 参数运行一次本机回环客户端：启动临时服务、等待仿真遥测、创建工单、读取列表、确认活动报警并清理数据库；不需要外部浏览器或 curl。

## 路由速查

| 方法与路径 | 行为 |
|---|---|
| `GET /` | 中文说明页 |
| `GET /api/health` | 本机服务状态 |
| `GET /api/devices` | 三台仿真设备的最新温度、压力与状态 |
| `GET /api/telemetry?deviceId=P-101&take=20` | 指定设备的近期遥测，最多 100 条 |
| `GET /api/work-orders` | 已创建工单 |
| `POST /api/work-orders` | 创建工单；`application/json`，字段 `deviceId`、`description` |
| `GET /api/alarms` | 活动与已确认报警 |
| `POST /api/alarms/{id}/ack` | 确认活动报警；重复确认为 409 |

PowerShell 客户端示例（目标明确是本机回环地址）：

```powershell
$body = @{ deviceId = 'P-101'; description = '更换轴承' } | ConvertTo-Json
Invoke-RestMethod -Uri http://127.0.0.1:5091/api/work-orders -Method Post -ContentType application/json -Body $body
Invoke-RestMethod -Uri http://127.0.0.1:5091/api/devices
```

创建工单仅接受清单中的 `P-101`、`C-204`、`A-010`，描述 1–120 字符。缺字段/超长返回 400 validation problem，损坏 JSON 返回 400 `invalid_json`，非 JSON 内容类型返回 415，请求体超过 16 KiB 返回 413，未知设备/报警返回 404。

## 代码结构

| 文件 | 知识点 |
|---|---|
| `IndustrialModels.cs` | 实体与 DTO 分离；API 不直接暴露数据库实体 |
| `IndustrialDbContext.cs` | EF Core 表映射、Guid/DateTime 存储与本地连接串 |
| `IndustrialDataStore.cs` | 串行化 SQLite 访问、最新遥测查询、工单与报警状态迁移 |
| `IndustrialSimulator.cs` | 确定性仿真、报警去重、`CancellationToken` 取消 |
| `IndustrialWebApi.cs` | loopback 地址校验、最小 API、JSON 校验与状态码 |
| `IndustrialWebSelfTest.cs` | 无需外部工具的本机端到端演练 |
| `Program.cs` | UTF-8 输出、服务入口与 `--self-test` 分支 |

## 安全边界与练习

- 地址校验拒绝 `0.0.0.0`、HTTPS、非 127.0.0.1 主机、路径/查询/片段；不要把示例改为监听局域网或公网。
- 仿真设备不读取真实传感器、不写 PLC、不访问 MQTT/OPC UA 服务；温度与压力是公式值，报警是教学状态，不是工业联锁或质量放行依据。
- 工单/报警数据只在临时 SQLite 中；真实项目还要补迁移、索引、备份恢复、并发冲突、权限与审计。
- 不要在请求体或工单描述中放入密码、令牌或真实生产数据。停止服务后临时文件自动删除；若进程异常退出，可在系统临时目录查找 `epl-industrial-web-*.sqlite` 并手动清理。
