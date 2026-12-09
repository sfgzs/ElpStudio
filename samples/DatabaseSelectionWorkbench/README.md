# 数据库选型与 SQLite 操作实训

> **已并入综合工作台**：本案例已并入 [`EplDataSuiteWorkbench`](../EplDataSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

这是一个可操作的离线教学案例：介绍关系型、NoSQL、时序数据库和 .NET 数据访问技术，并把工具箱中的 `DataGrid`、`DatabaseTable`、`TextBox`、`Button`、`CheckBox`、`FileManager` 等控件放进工作流，演示本地 SQLite 初始化、迁移、参数化增删改查和只读表格浏览。MongoDB、Redis 等服务只作选型介绍，不安装驱动、不收集凭据、不建立远程连接。

## 页面布局

窗体默认大小为 880 × 660，可调整大小；三个标签页分别承载“数据库选型”“SQLite CRUD”“只读样例与评审”。将可写台账和只读样例分开，避免在单页同时堆叠大块说明和两张表格。可在页签之间切换；若表格列超出可视范围，使用表格自身滚动条。若任一教学窗体画布超出当前屏幕工作区，EPL 运行时会限制窗口尺寸并显示水平/垂直滚动条。

## 数据库教学案例路径

| 案例 | 适合学习 | 实际操作 |
|---|---|---|
| `DatabaseSelectionWorkbench`（本案例） | 数据库类型、访问技术、选型检查；SQLite 入门 CRUD | 本地 SQLite 迁移、参数化增删改查、删除确认、DataGrid 与只读 DatabaseTable 对比 |
| `DatabaseTableViewerDemo` | 数据库控件及表/视图只读浏览 | 读取随案例提供的 SQLite 设备表和重点巡检视图 |
| `SqliteAssetLedger` | 面向数据应用的完整本地流程 | 迁移、参数化 CRUD、筛选/排序/分页、表格编辑提交/撤销、事务、备份/恢复副本和 CSV 导入导出 |
| `RemoteDatabaseConnectivityLab` | 连接配置与远程连接安全边界 | 用户显式点击后测试 MySQL、SQL Server、Access 连接；MySQL/SQL Server 执行固定只读 `SELECT 1` |
| `IndustrialWorkOrderQualityLab` | 离散制造 MES 数据流程 | 工单建档、幂等报工、抽检、最近检验判定放行、事务和追加审计 |
| `IndustrialRecipeBatchTraceDemo` | 配方与批次谱系 | 配方版本快照、物料批次追溯、完工状态机 |
| `IndustrialMaintenanceWorkOrderDemo` | 设备维修管理 | 派工/处理中/完工流转与操作事件历史 |
| `IndustrialAlarmEventDemo` | SCADA 报警数据闭环 | 报警确认、恢复状态、等级筛选、事件流水 |
| `IndustrialHistorianDemo` | 设备历史数据 | WAL、时间索引、批量事务采样、时间窗查询、曲线回放、备份校验 |
| `IndustrialOeeAndonDemo` | 产线绩效与停机事件 | 生产快照、停机/恢复/不良事件、OEE 口径说明 |
| `IndustrialEnergyMonitoringDemo` | 能源管理 | 表计周期增量、累计值、费率估算和趋势 |
| `IndustrialSpcQualityDemo` | 过程质量统计 | 子组、冻结基线、控制限与越界记录 |

建议依次打开：本案例 → `DatabaseTableViewerDemo` → `SqliteAssetLedger` → `IndustrialWorkOrderQualityLab` → 配方/报警/维修/historian/OEE/能源/SPC 专项实训 →（已有自有测试环境后）`RemoteDatabaseConnectivityLab`。工业案例各自使用独立本地 SQLite 工作区，并非一个已集成的 MES。点击远程测试会真正访问所配置的服务器；未配置时请勿尝试连接。当前运行时远程连接器仅支持 MySQL、SQL Server 和 Access；SQLite 使用独立本地 API。MongoDB、Redis、Cosmos DB、Cassandra、RavenDB、InfluxDB、PostgreSQL 等在本案例中仅作技术介绍，不表示已接入运行时。

## 使用方式

1. 从“文件 → 教学案例 → 工具箱控件实训 → 数据库与工业数据实训 → 数据库选型与访问基础（SQLite CRUD）”打开。案例窗体的非可视组件区包含 MySQL、SQL Server、Access 三个未配置连接资料实例；打开案例不会连接这些服务。已存在的旧案例副本会保留，菜单打开时自动并存安装新版本。
2. 在设计器选择一个连接资料实例，可在右侧属性中配置 provider、地址、端口、数据库名、超时与 TLS；密码通过“保护密码并保存到文件…”使用 Windows 当前用户 DPAPI 保护，项目只引用密文文件路径。
3. 点击技术类别和场景按钮，查看技术说明、候选方案及需要评审的风险。
3. 左侧 SQLite 实训区可新增记录；修改时从表格查看编号并填写。删除必须先勾选确认框；名称、分类及编号会在写入前校验。
4. 每次新增、修改或删除都使用 `$p0`、`$p1` 等 SQL 参数，不把用户输入拼接进 SQL。DataGrid 刷新后可检查实际记录和操作结果。
5. 右侧 `DatabaseTable` 从随案例提供的 SQLite 文件只读显示 `Assets` 表；刷新按钮重新读取样例。它与左侧可写工作区数据库相互隔离，可对比只读浏览控件和由 EPL 显式写入的 DataGrid 流程。
6. 所有可写内容位于案例自己的 `DatabaseSelectionData/selection-lab.db`；重开案例时记录会保留。想清空演示数据，可关闭案例后删除该工作区中的这一个文件。

## 技术概览

| 类型 | 示例 | .NET 访问方式/注意事项 |
|---|---|---|
| 关系型 | SQLite、SQL Server、PostgreSQL、MySQL/MariaDB | EF Core provider、Dapper 或 ADO.NET；验证事务、迁移、索引、备份和目标版本兼容 |
| 文档型 | MongoDB、RavenDB | MongoDB.Driver 或 RavenDB .NET 客户端；按查询模式建模，评估索引、文档演进、事务及备份 |
| 键值/缓存 | Redis | StackExchange.Redis；明确 TTL、淘汰、持久化、重连、降级；不要默认将缓存作为权威数据源 |
| 托管多模型 | Azure Cosmos DB | Microsoft.Azure.Cosmos；核对所选 API、区域、一致性、吞吐和费用 |
| 分布式宽列 | Cassandra | 选用当前受支持的社区 .NET 驱动；以查询设计数据模型，并规划复制、修复和运维 |
| 时序 | InfluxDB、TimescaleDB | 核对保留/降采样、基数、压缩、分区与容量；TimescaleDB 可经 PostgreSQL/Npgsql 访问 |

数据访问技术不是数据库产品本身：EF Core 提供 LINQ/迁移；Dapper 是轻量映射，保留显式 SQL 控制；NHibernate 是功能完整 ORM；ADO.NET 提供 DbConnection/DbCommand 底层 API。SQLite + Dapper、SQL Server + EF Core、PostgreSQL/Npgsql、MySQL/MariaDB、Redis 和 MongoDB 都只是可能的起点，需用项目需求、运维能力、成本、许可、负载测试和恢复演练来验证。

`Microsoft.EntityFrameworkCore.InMemory` 是测试 provider，不是生产数据库；它不能代替真实关系数据库验证 SQL、事务隔离、约束或 provider 特定行为。集成测试应优先采用与生产一致的数据库 provider/版本和隔离实例；SQLite 只能在行为兼容且差异已知时作为替代。

## 分阶段完善计划

| 阶段 | 交付 | 验收 |
|---|---|---|
| 1（本版） | 离线选型说明；SQLite 工作区迁移、参数化 CRUD；DataGrid 和只读 DatabaseTable 对照 | 案例控件解析/转译；SQLite 写入参数化；隔离测试验证建表和 CRUD 行为；资源数据库随案例复制 |
| 2 | 为 SQLite 实训增加分页/过滤、事务提交与回滚、备份/恢复副本操作 | 临时数据库验证事务原子性、分页边界、备份完整性和恢复不覆盖原库 |
| 3 | 按用户指定服务逐个新增可选连接案例（MongoDB、Redis 等单独项目，不将所有驱动塞进本例） | 明确服务端版本/依赖、连接配置安全、超时/取消、断连/重试策略及隔离集成测试；默认禁用远端连接 |
| 4 | 增加运维与生产准备主题：观测、权限、迁移与性能 | 失败恢复、数据隔离、权限最小化、代表性负载及文档验收；不把教学演示等同生产认证 |

进入后续阶段前，应逐个确定目标数据库版本、运行环境与学习目标；不在没有目标服务的情况下引入依赖或要求用户提供生产凭据。

> **阶段 2-4 的教学版已补齐**：分页/过滤、事务提交与回滚、备份恢复、选型对照、迁移清单与远程连接检查清单，已由 [`EplDataSuiteWorkbench`](../EplDataSuiteWorkbench/README.md) 的 `SqliteCrudLab` / `DbSelectionLab` / `RemoteCheckLab` 子窗口以离线计划与规则表形式覆盖。这些是**教学演示**，不替代在真实目标服务上的集成测试、备份恢复演练与代表性负载验证；真实连接案例仍需按上表逐阶段单独建设。

## 安全边界

所有 UI 内容和推荐都是静态教学信息。本案例不创建数据库连接，不扫描网络，不接受连接字符串，也不包含真实业务数据。实际服务连接应在目标项目中使用秘密管理、最小权限、TLS/网络控制及专用测试实例，并先验证备份恢复与故障路径。
