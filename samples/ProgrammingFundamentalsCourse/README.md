# EPL 编程基础与应用课程

这是面向初学者的可运行 EPL 课程入口：从“教学案例 → 编程基础与应用课程”打开窗体，按阶段学习；修改姓名/分数并运行练习，观察输入校验、数组遍历、分支、方法、类/对象和异常处理。窗体下方有 EPL 运算练习。

**C# 是独立学习路径，不是 EPL 语法的一部分。** 本课程的 C# 案例均使用 EplStudio 原生 `project.json` 工程和普通 `.cs` 源码；在教学菜单中打开案例后，可在 EplStudio 内编辑、生成、运行和调试，不需要 Visual Studio `.csproj`。从 [`CSharpBasics/README.md`](CSharpBasics/README.md) 学习 C# 基础，从 [`CSharp学习路线.md`](CSharp学习路线.md) 查看学习计划；所有案例分类见 [`samples/README.md`](../README.md)。

## 15 项 EPL 课程路线

| 序号 | 学习内容 | 动手要点 / 示例入口 |
|---|---|---|
| 1 | 程序基础：输出、读取输入、注释 | C# 完整入口示例：`CSharpBasics/Program.cs`，包含 `Console.WriteLine` / `ReadLine`、`//` 和 `/* */` 注释；文件顶部展示传统 `Main` 与顶级语句。EPL 控制台：`输出("姓名："); 文本 姓名 = 输入();`；注释用 `'` 或 `//`。 |
| 2 | 变量：整数、小数、布尔、字符串 | `整数 数量 = 3; 小数 单价 = 12.5; 逻辑 已确认 = 真; 文本 品名 = "阀门";` |
| 3 | 运算符：计算、比较、逻辑判断 | `整数 和 = A + B; 整数 差 = A - B; 整数 积 = A * B; 整数 整数商 = A / B; 整数 余数 = A % B; 小数 商 = (A * 1.0) / B; A++; B--;`；界面练习会检查整数输入和除数不能为 0。整数除法舍去小数；乘以 `1.0` 后再除可得到小数商。`A++` 等价于 A 加 1，`B--` 等价于 B 减 1；EPL 中可独立成句，也可用于循环更新。 |
| 4 | 分支 | `如果 (分数 >= 60) { 输出("通过"); } 否则 { 输出("补习"); }`；注意分支写作 `否则 如果`。 |
| 5 | 循环 | `循环 (计数 < 3) { 输出(计数); 计数++; }`；也可用 `C循环`、`遍历`、`跳出`、`继续`。 |
| 6 | 数组：保存一组固定数据 | `整数[] 分数 = {68, 82, 95};`；通过 `遍历(整数 项目 在 分数)` 读取固定数据。 |
| 7 | 集合：动态保存数据 | EPL 可声明常见 `List<T>` 并调用 `.Add()`；例如 `List<string> 标签 = new List<string>(); 标签.Add("待检");`。这只是已支持的子集，更多集合 API 在 C# 模式使用。 |
| 8 | 字符串处理 | 已声明的文本变量可依次调用 `Trim()`、`Replace(旧, 新)`、`ToUpper()`、`ToLower()`、`Contains()`、`IndexOf()` 等方法；检查空字符串和用户输入边界。例如 `文本 清理名 = 输入名.Trim(); 清理名 = 清理名.Replace("旧", "新"); 清理名 = 清理名.ToUpper();` |
| 9 | 方法 | `子程序 取得评价(分数) { 如果 (分数 >= 60) { 返回 "合格"; } 返回 "复习"; }`；将重复逻辑提取为子程序。 |
| 10 | 面向对象：类、对象、属性、继承、多态 | EPL 的 `学习者` 类展示对象和实例方法；C# 构造函数、属性、接口与继承单独见 [`CSharpBasics`](CSharpBasics/README.md)，进阶多态见 `AdvancedTopics/Program.cs`。 |
| 11 | 异常：处理输入错误 | 练习用 `尝试 { 分数 = Convert.ToInt32(文本); } 捕获(异常 错误) { … }` 处理非数字输入，并验证 0-100 范围。 |
| 12 | LINQ：筛选集合数据 | 见 `AdvancedTopics/Program.cs`：`Where` 筛选、`Select` 投影。EPL 当前不支持 Lambda 查询表达式，LINQ 示例使用 C#。 |
| 13 | 进阶：异步、文件、泛型 | 见 `AdvancedTopics/Program.cs`：泛型方法和 `async/await` 文件读写。EPL 仅开放规范列出的部分文件 API；不支持 `async/await` 或泛型定义。 |
| 14 | 应用：控制台、WPF、ASP.NET | 本课程窗体是 EPL/WPF；C# WPF 数据绑定与异步桌面示例见 `IndustrialDesktop`，C# 控制台基础看 `CSharpBasics`，LINQ/异步进阶看 `AdvancedTopics`；本机 REST API、路由、JSON 校验与状态码见 `AspNetStarter`。已有 EPL 控制台入门为 `samples/示例工程`；工业 WPF 实训见下方推荐案例。 |
| 15 | 数据库与数据访问选型 | 窗体中的“数据库与选型”按钮提供 NoSQL/时序数据库、EF Core/Dapper/NHibernate/ADO.NET 和常见场景速选概览；本项为技术讲解，不连接数据库服务。 |

## 运行配套代码

- **WPF + EPL**：本工程 `project.json`，直接从教学案例菜单打开。顶部按钮可切换课程主题；点击“数据库与选型”阅读数据库分类与选型建议，底部状态栏显示当前主题。窗体为固定坐标布局，避免调整尺寸后控件错位。运行窗体后，在下方“运算符练习”区域输入两个整数，例如 A=10、B=3，点击“计算运算”；可观察加、减、乘、整数除法、余数、小数除法，以及 `A++` / `B--` 的结果。再试 B=0 和非整数，查看除零保护与异常提示。自增/自减使用 A、B 的副本演示，不修改原输入值。

### 数据库与数据访问选型

点击窗体“数据库与选型”按钮可查看概要；以下是选型起点，不是脱离业务的绝对规则：

| 技术/类别 | 适用方向 | 选择前要验证 |
|---|---|---|
| MongoDB / `MongoDB.Driver` | 文档型 JSON/BSON 数据及其 .NET 驱动 | 文档建模、索引、事务需求、备份与运维 |
| Redis / StackExchange.Redis | 缓存、键值和受控队列场景 | 持久化策略、过期/淘汰、可用性；不能默认把缓存当主数据源 |
| Azure Cosmos DB / `Microsoft.Azure.Cosmos` | Azure 托管多模型/分布式数据服务及 .NET SDK | 云区域、API/模型、延迟、一致性、吞吐和费用 |
| Cassandra / 社区 .NET 驱动 | 分布式宽列与高写入规模 | 查询驱动的数据模型、驱动维护状态、复制、修复和运维能力 |
| RavenDB / .NET 客户端 | 文档数据库及其 .NET 客户端生态 | 部署/托管方式、许可、索引和备份恢复 |
| InfluxDB / TimescaleDB | 时序数据与时间窗口查询；TimescaleDB 可经 PostgreSQL `Npgsql` 访问 | 保留策略、降采样、压缩、分区与容量规划 |
| EF Core | .NET 业务数据、LINQ 与迁移 | 提供真实数据库 provider；迁移需审查并在目标环境验证 |
| Dapper | 显式 SQL 与轻量对象映射 | SQL、参数、事务及结果映射由应用负责 |
| NHibernate | 需要成熟映射、缓存和 ORM 能力的系统 | 映射/会话生命周期、学习成本及部署支持 |
| ADO.NET | 直接使用 `DbConnection` / `DbCommand` | 连接释放、参数绑定、事务和错误处理需自行落实 |

**粗略起点**：单机本地数据可评估 SQLite（是否配 Dapper 取决于项目）；工厂 MES/企业业务可评估 SQL Server + EF Core；Linux 后端可评估 PostgreSQL；普通 Web 业务可比较 MySQL/MariaDB；缓存可评估 Redis；文档型 JSON 可评估 MongoDB。项目选型还要结合一致性/事务、规模与访问模式、HA、备份恢复、部署和监控、许可/成本、安全要求、团队技能和迁移退出方案；应做目标版本的原型、压测及恢复演练。

`Microsoft.EntityFrameworkCore.InMemory` 是测试 provider，不是关系型数据库，也不能验证真实 SQL、事务语义或 provider 专属行为；需验证数据库行为时，优先使用与生产一致的数据库类型（或明确受限的 SQLite 测试），不要把 InMemory 当生产存储。NuGet 客户端/驱动也不是数据库服务本身：本课程没有添加 MongoDB、Redis、Cosmos DB、Cassandra、RavenDB 或 InfluxDB 服务连接和凭据。先在 `NuGetPackageDemo` / `EplNuGetPackageDemo` 学包引用，再针对具体目标服务建立独立案例。

- **EplStudio C# 基础分课**：在“文件 → 教学案例 → C# 与 .NET”打开“C# 基础与分课练习”，按 F5 后在程序控制台输入 1-13 运行单课、0 运行全部、`q` 退出。第 1、10 课会提示输入；第 12 课用本地内存数据演练设备工单，第 13 课演示本地 UTF-8 文件、JSON 和配置校验。详见 `CSharpBasics/README.md`。
- **EplStudio C# 进阶示例**：在同一菜单打开“C# 进阶：泛型、LINQ 与异步”，按 F5 运行。演示泛型、LINQ、继承/多态、取消令牌和临时文件异步读写；临时文件位于系统临时目录，运行后清理。
- **C# NuGet 网络调试工作台**：在“C# 与 .NET”菜单打开，使用 NuGet `System.IO.Pipelines` 实现 TCP 长度前缀分帧，提供 UDP 数据报、文本/HEX、时间戳日志、保存与确认重放；默认只用 `127.0.0.1`，本机回显服务不接受外部连接。详见 `NetworkDebugWorkbench/README.md`。

所有可运行的 C# 控制台课程入口都会在输出前显式设置 UTF-8；IDE 的程序控制台也按 UTF-8 解码重定向输出，因此中文不会依赖 Windows 当前活动代码页。独立编写的 C# 控制台程序若要在重定向输出时稳定显示中文，也应在入口设置 `Console.OutputEncoding = new UTF8Encoding(false);`。
- **ASP.NET Core 本机 REST API**：在“文件 → 教学案例 → C# 与 .NET”打开“ASP.NET Core 本机 REST API”，按 F5 运行；仅绑定 `127.0.0.1`，用于本机安全演示。路由和验证细节见 `AspNetStarter/README.md`。
- **Windows C# WPF 桌面练习**：从教学菜单打开“WPF 工业点检模拟台”，按 F5 运行。窗体由 C# 代码创建，不使用 XAML/VS 工程；演示数据绑定、命令、异步点检和取消，只操作模拟设备。详见 `IndustrialDesktop/README.md`。
- **C# ADO.NET + SQLite**：打开“ADO.NET 与 SQLite 数据访问”后按 F5。EplStudio 根据 `project.json` 还原 SQLite NuGet 包；练习结构版本、参数化 SQL、事务回滚和读取器，详见 `SqliteDataAccess/README.md`。
- **C# 综合实训**：打开“配置、日志与数据库综合实训”后按 F5。组合配置、结构化日志、异步取消和 SQLite 工单事务；详见 `CapstoneWorkshop/README.md`。
- **C# ORM 对照**：打开“C# ORM 对照：EF Core 与 Dapper”后按 F5。菜单输入 1、2 分别运行 EF Core 与 Dapper，输入 3 对照结果；也可带 `--all` 一次运行。两套实现写入本机临时 SQLite，首次生成需还原固定版本 NuGet 包；详见 `OrmComparison/README.md`。
- **C# 工业 Web 工作台**：打开“C# 工业 Web 工作台”后按 F5，服务仅监听 `127.0.0.1:5091`；可用浏览器访问 `/api/devices`、`/api/alarms`、`/api/work-orders`，也可带 `--self-test` 做一次本机端到端演练。数据写入临时 SQLite，退出清理；详见 `IndustrialWebWorkbench/README.md`。
- **C# 单元测试入门**：打开“C# 单元测试入门”后按 F5，输入“金额 客户类型 [优惠券]”观察规则结果；配套 xUnit 用例演示 AAA、`[Theory]` 和异常断言，详见 `UnitTestingBasics/README.md`。
- **C# 并发与聚合实训**：打开后按 F5，菜单 1/2/3 分别演示限流并发、Channel 聚合与异常收集；全内存数据，无外部依赖，详见 `ConcurrencyWorkshop/README.md`。
- **C# EF Core 迁移、备份与并发实训**：打开后按 F5，菜单 1→2→3→4→5 依次演练结构升级、乐观并发、备份与恢复；临时 SQLite 退出清理，详见 `EfCoreMigrationsLab/README.md`。
- **C# Modbus TCP 回环与帧解析**：打开后按 F5，本机服务端自动启动，菜单 1/2/3/4 演示正常读取、非法地址/功能码与超时；不连接真实 PLC，详见 `ModbusTcpLoopback/README.md`。
- **C# 设计器驱动项目**：打开后在窗口设计器里编辑 `MainForm`，按 F5 后编译器从 `forms/MainForm.json` 生成界面 partial，您在 `MainForm.cs` 里写事件逻辑；详见 `CSharpDesignerWorkbench/README.md`，方案背景见 `../../docs/CSharp设计器方案调研.md`。
- **C# 设计器案例族（第 12 阶段）**：`DesignerDataGridWorkbench`（DataGrid/ComboBox/CheckBox + 集合筛选）、`DesignerMultiWindowWorkbench`（3 个设计器窗体导航与传参）、`DesignerMvvmWorkbench`（同一界面 code-behind / MVVM 对照）、`DesignerTrendWorkbench`（Border 占位容器 + 实时曲线）、`DesignerLocalizationWorkbench`（多语言、CultureInfo 与 UTC），详见各案例 README。
- **C# 语言核心（第 13 阶段）**：`DelegatesAndEventsLab`、`ModernCSharpSyntaxLab`、`AsyncPitfallsLab`、`MemoryAndDisposalLab`、`ReflectionAndAttributesLab`、`DesignPatternsLab`；均按 F5 后输入课程序号运行，或带 `--all` 一次跑完并输出自测结论。
- **C# 工程实践（第 14 阶段）**：`TestingAdvancedLab`、`DiagnosticsAndPerformanceLab`、`SecurityByDesignLab`、`PackagingAndCiLab`；覆盖测试替身、结构化日志与脱敏、安全编码和发布门禁清单。
- **C# 扩展与对照（第 15 阶段）**：`EplToCSharpTranslationLab`（EPL↔C# 逐条翻译）、`SignalRRealtimeWorkbench`（Channel 广播，对应 SignalR）、`CsvXmlSerializationLab`、`GlobalizationLab`。
- **多语言专题（第 25 阶段）**：`LocalizationCourse`（六节：resx 资源与回退、ILanguageService、在线翻译补全、发布打包校验、故障排查、优化方案）。


## EPL 语言能力实训（第 16 阶段）

本轮补齐的是 **EPL 自己** 的教学案例，不是 C# 路径的延续。它们覆盖 `docs/语言规范.md` 里已实现、原先没有专门案例的能力，并从 IDE「文件 → 教学案例 → EPL 语言与能力实训」打开。完整清单见 [`samples/README.md`](../README.md) 的 `I. EPL 语言与能力实训`。

| 分组 | 案例 | 入口 |
|---|---|---|
| P0 属性代码控制 | `EplDesignerPropertyWorkbench` | 窗体：设计器属性面板 + `设置窗体属性 / 取窗体属性` |
| P0 语法分课 | `EplSyntaxLessons` | 控制台：`--all` / 课号 1-8，每课 `[通过]` 断言 |
| P1 类型 / 异常 / 线程 / 正则 | `EplOopTypesLab`、`EplExceptionHandlingLab`、`EplThreadingLab`、`EplRegexLab` | 控制台分课 |
| P2 报表 / 指针 / 窗体运行时 | `EplReportPrintLab`、`EplUnsafeInteropLab`、`EplWindowRuntimeLab` | 前两个控制台，第三个窗体 |
| P3 自测 / 边界 / 排错 | `EplCaseSelfTestLab`、`EplCapabilityBoundaryLab`、`EplCompileErrorClinic` | 控制台分课 |

**与 C# 路径的分工**：`EplToCSharpTranslationLab`（C# 侧 16 项翻译）与 `EplCapabilityBoundaryLab`（EPL 侧 16 条对照）互为补充；需要 LINQ、泛型定义、`async-await`、自定义构造函数、反射、EF Core 迁移等能力时，仍应切到 C# 工程。`EplSyntaxLessons` 的 8 课是课程 15 项路线的补充练习，课程窗体本身保持不变。

12 个案例全部通过编译宿主真实构建（0 错误 0 警告），10 个控制台案例实跑 `--all` 自测；`forms/*.json` 未改动，保护学习者已在设计器中调整过的窗口尺寸。

## EPL 多窗口综合实训（第 17 阶段）

第 16 阶段的 12 个能力案例与 A–G 各组的同类单窗体案例，存在**题材重复、各自只覆盖一半能力**的问题。本阶段新建 7 个多窗口综合工作台，把 68 个案例按主题整合到同一工程的不同子窗口，并补齐原先标注「未实现 / 后续阶段」的缺口。完整清单与归并映射见 [`samples/README.md`](../README.md) 的 `J. EPL 多窗口综合实训`。

| 工作台 | 窗体 | 重点 |
|---|---|---|
| `EplNetworkSuiteWorkbench` | 6 | 分帧粘包、退避心跳、WebSocket 三合一、HTTP 代理+续传、FTP/邮件配置 |
| `EplProtocolSuiteWorkbench` | 6 | 串口/Modbus 帧、MQTT 主题、OPC UA/FINS（含字符串与批量历史补齐）、EtherNet/IP/CAN、参数比对 |
| `EplDataSuiteWorkbench` | 6 | CSV 转义、只读表边界、参数化 CRUD 与事务、选型对照、远程连接清单 |
| `EplIndustrialBusinessSuiteWorkbench` | 6 | OEE 三率、SPC 控制限、能耗占比、趋势回放、批次追溯与报警闭环 |
| `EplWindowUiSuiteWorkbench` | 6 | 布局计算、输入校验、向导状态机、统一属性 API、配置持久化 |
| `EplMediaGameSuiteWorkbench` | 5 | 缩放与 ROI、2D 碰撞、答题计分、生态仿真 |
| `EplCapabilitySuiteWorkbench` | 7 | 八课语法、类型、诊断、真实报表 API、属性读写、能力边界与排错 |

**与第 16 阶段的关系**：控制台案例保留为可脚本化 `--all` 自测版；`EplCapabilitySuiteWorkbench` 是它们的可交互多窗口版本，两者互补，不是替换。全部原案例目录保留，README 顶部已加「已并入综合工作台」指引，`forms/*.json` 未改动。

**技术约定**：多窗体工程的 `FormNames` / `MainFormName`；所有 `forms/*.e` 合并成同一 EPL 程序，控件名与子程序名必须全局唯一；`引用 main;` + `<窗体名>.窗口打开;` 导航。字符串变量请显式声明为 `文本` / `字符串`；本轮已修复 `Length` 被误判为窗体控件属性（第 18 阶段），未声明类型的 `变量` 仍会走控件属性校验；循环上界用变量而不是函数调用，避免 `<` 被解析成泛型尖括号。

7 个工程均经真实编译宿主构建（0 错误 0 警告），由 `EplMultiWindowSuiteTests` 断言清单、窗体数、全局唯一性、事件绑定与文档完整性。

## EPL 字符串能力实训（第 18 阶段）

对照 C# 常用字符串操作清单，补齐 EPL 的**语言能力**而非再堆题材。逐项对照表与边界说明见 [`EplStringSuiteWorkbench/README.md`](../EplStringSuiteWorkbench/README.md)。

| 分类 | 本轮补齐 |
|---|---|
| 取值 / 查找判断 | `Length` / `[i]` 修复；`LastIndexOf` 及五个查找方法的中文别名 |
| 提取拆分 / 修改整理 | `Split` / `Insert` / `Remove`；`PadLeft` / `PadRight` / `Normalize` / `ToUpperInvariant` / `ToLowerInvariant` / `ToCharArray` |
| 判空 / 格式化 / 拼接 / 比较 | `文本.判空` / `判空白` / `格式化` / `拼接` / `连接` / `比较` / `相等` / `空文本` |
| 插值与字面量 | `$""` / `@""` / `"""..."""` / `$@""`、插值花括号转义、`??` 空合并 |
| 编码 / 格式串 / 解析 | `编码.UTF8.取字节` / `取文本` / `取字节数`；`ToString("F2")` / `ToString("yyyy-MM-dd HH:mm:ss")`；`TryParse` 安全性对比 |

**两个案例**：`EplStringSuiteWorkbench`（7 窗体交互版）与 `EplStringLessons`（10 课控制台自测版，52 条 `[通过]`）。三个重点分别落在插值与格式化子窗口、ToString 格式课、Parse/TryParse 对比课。

**真实修复**：`字符串` 别名未被转译器收集导致 `Trim()` / `Length` 报 `EPL3001`；数组/集合/字符串变量的 `Length` / `LongLength` / `Count` 被误判为窗体控件属性；`ToString` 从「强制 0 参数」放开到「最多 1 个格式串」。

**边界**：`Trim` 系只去空白；插值转译为等价 `string.Concat` 拼接；原始字符串按逐字语义生成、不实现缩进裁剪；强类型 `文本` 保证非 null，`??` 需配合 `文本?` / `变量`。全部离线运行。

两案例经真实编译宿主构建 0 错误 0 警告，控制台 `--all` 全部 `[通过]`；`EplStringCapabilityTests` 纳入回归。课程版本 `1.5.3 → 1.5.4`，`forms/*.json` 未改动。

## EPL 时间与日期能力实训（第 19 阶段）

对照 C# 常用 DateTime / TimeSpan / DateTimeOffset 清单，补齐 EPL 的**时间语言能力**。逐项对照表与边界说明见 [`EplDateTimeSuiteWorkbench/README.md`](../EplDateTimeSuiteWorkbench/README.md)。

| 分类 | 本轮补齐 |
|---|---|
| 当前时间三态 | `日期时间.当前 / UTC / 今天`、`带时区时间.当前 / UTC`、`最小值 / 最大值 / 零` |
| 属性分解 | 年 / 月 / 日 / 时 / 分 / 秒 / 毫秒 / 星期 / 年内第几天 / 日期部分 / 当天时间 / 刻度 / 时间种类 / 时区偏移 |
| Add 增加时间 | `加年 / 加月 / 加天 / 加小时 / 加分 / 加秒 / 加毫秒`（含跨月跨年进位） |
| Subtract 时间差 | `时间差 / 减` → `时间间隔`；`总天数 / 总小时数 / 总分钟数 / 总秒数` |
| TimeSpan 表示间隔 | `由天数/小时数/分钟数/秒数/毫秒数/刻度创建`、`加上 / 取反 / 绝对值` |
| ToString 显示格式 | `yyyy-MM-dd` / `HH:mm:ss` / `yyyy-MM-dd HH:mm:ss` / `yyyy/MM/dd` / `MMMM` / `dddd` / 自定义格式 |
| Parse / TryParse / TryParseExact | `日期时间.Parse`、`TryParse` 安全对比、`按格式解析` 严格匹配 |
| DateTimeOffset 时区 | `时区偏移`、`转本地时间 / 转UTC时间`、`无时区时间`；静态 `是否闰年 / 月天数 / 比较` |

**两个案例**：`EplDateTimeSuiteWorkbench`（7 窗体交互版）与 `EplDateTimeLessons`（10 课控制台自测版，50 条 `[通过]`）。核心三组操作分别落在增加时间子窗口、时间差与间隔子窗口、格式化显示子窗口；安全解析落在解析转换子窗口。

**真实修复**：时间值类型变量的成员访问（`.Year` / `.AddDays()` 等）原会走窗体控件属性分支报 `EPL3001`；现新增 `_timeInstanceVariables` 集合，声明为 `日期时间` / `时间间隔` / `带时区时间` 的变量（含子程序参数）会被识别并映射到 C# 成员名。

**边界**：方法调用后不能直接链式取属性，须先赋中间变量；`MMMM`/`dddd` 随 `CurrentCulture` 变化；`DateTime.Now` 每次读取都可能变化；全部离线运行。课程版本 `1.5.4 → 1.5.5`，`forms/*.json` 未改动。

两案例经真实编译宿主构建 0 错误 0 警告，控制台 `--all` 全部 `[通过]`；`EplDateTimeCapabilityTests` 纳入回归。

## EPL 数值、数学与集合能力实训（第 20 阶段）

对照《ELP完善计划书》整套基础清单（附件 1684 行 C# 知识点），先把清单重新规划为 33 个主题块的处置计划，再把其中**属于 EPL 语言子集**的 4 块真实补齐。逐块处置决策与进度见 [`../../docs/ELP完善计划书.md`](../../docs/ELP完善计划书.md)，逐项能力对照见 [`../EplBasicsSuiteWorkbench/README.md`](../EplBasicsSuiteWorkbench/README.md)。

| 分类 | 本轮补齐 |
|---|---|
| 数学 | `数学.四舍五入/向下取整/向上取整/绝对值/取较大值/取较小值/平方根/幂运算/截尾/取符号`，常量 `圆周率` / `自然常数` |
| 转换 | `转换.转整数/转小数/转文本/转布尔/转长整数/…` 中文别名，`转文本(值,16)` 进制重载 |
| 数组 | `数组.排序/反转/查找位置/存在/清空` → `Array.Sort/Reverse/IndexOf/Clear` |
| 集合类型 | 新增 `队列<>` / `堆栈<>` / `排序集合<>` / `排序列表<>`；`字典<>` / `集合<>` 纳入集合识别 |
| 集合方法 | `添加/批量添加/移除/按位置移除/清空/包含/查找位置/排序/反转/数量` 等中文别名 |
| 索引修复 | 文本字面量/文本变量作字典键不再被强制 `Convert.ToInt32` |

**两个案例**：`EplBasicsSuiteWorkbench`（7 窗体交互版）与 `EplBasicsLessons`（10 课控制台自测版，57 条 `[通过]`）。

**不实现的部分已归档**：清单后 2/3（LINQ、泛型定义、async-await、EF Core、ASP.NET Core、DI、JWT、Swagger、xUnit、设计模式、Docker、性能、安全、VS 调试、项目分层、Git）是 .NET 生态与工程实践，不是 EPL 语言能力，走 C# 独立路径；理由与映射见计划书「二、处置分类」与语言规范第 7 节。

**边界**：`数组.排序/反转/清空` 必须写成独立语句；EPL 不支持 Lambda/Predicate，`Array.Find/Exists(谓词)` 走 C#；`数量` 是属性；`转换.转文本(值,16)` 为小写。课程版本 `1.5.5 → 1.5.6`，`forms/*.json` 未改动。

两案例经真实编译宿主构建 0 错误 0 警告，控制台 `--all` 全部 `[通过]`；`EplBasicsCapabilityTests` 纳入回归。

## EPL 窗口流与传值实训（第 21 阶段）

对照《ELP完善计划书》第 21 阶段（附件为 WPF 窗口清单五节：窗口生命周期 / 窗口传值 / 弹窗消息框 / 资源与样式 / 数据绑定进阶）。先盘点 EPL 既有窗口能力与清单差距，再补齐语言缺口并配两个案例。

| 分类 | 本轮补齐 |
|---|---|
| 消息框封装 | `弹出询问` / `弹出确认` 返回逻辑（是/否、确定/取消）；`弹出警告` / `弹出错误` / `弹出提示`；均支持可选标题，仅窗口程序可用 |
| 枚举直通 | `MessageBoxButton` / `MessageBoxImage` / `MessageBoxResult`（含中文别名 `消息框按钮` / `消息框图标` / `消息框结果`，成员支持 `是/否/确定/取消/警告/询问/提示`） |
| 静态调用 | `MessageBox.Show(...)` 直通（1～4 参），与 `信息框` 等价 |
| 窗口流教学 | 打开/隐藏/关闭、父传子（全局变量）、子回父（引用代码页后直接调用）、ShowDialog/DialogResult 组合、运行时样式、控件间 BindingSource 绑定 |

**两个案例**：`EplWindowFlowSuiteWorkbench`（7 窗体交互版，总览带回传记录区）与 `EplWindowFlowLessons`（10 课控制台自测版，18 条 `[通过]`）。

**不实现的部分已归档**：Messenger、弱引用、MVVM、NavigationService、Frame、ResourceDictionary、Style、Trigger、ControlTemplate、DataTemplate、Converter、Storyboard、VisualState、INotifyPropertyChanged、ObservableCollection、CollectionViewSource、校验接口、ICommand/RelayCommand、MultiBinding 是 WPF/MVVM 生态能力，不是 EPL 语言子集，走 C# 路径；理由与映射见计划书第 21 阶段与语言规范「消息框与窗口流能力」小节。

**边界**：弹窗函数只在窗口程序可用；`枚举.成员` 中文别名需转译器白名单；方法调用后不能直接链式取属性。课程版本 `1.5.6 → 1.5.7`，既有案例 `forms/*.json` 未改动。

## EPL 选择与输入控件实训（第 22 阶段）

盘点发现全部既有工作台只教过 Label / TextBox / Button —— 七种选择与输入控件（下拉框、勾选框、单选按钮、列表、滑条、进度条、日期控件）在语言层早已支持却从未有教学案例。本轮不改语言、只固化教学与规范。

| 控件 | 读写 | 事件 |
|---|---|---|
| ComboBox / ListBox | `组件.选择索引`（-1 空选）、`组件.选择项`、`控件文本()` | `SelectionChangedHandler` |
| CheckBox / RadioButton | `组件.选中`（逻辑读写） | `ClickHandler`（勾选与取消都触发；`ChangedHandler` 仅限 FileWatcher） |
| Slider / ProgressBar | `组件.值`（自动范围约束） | `CustomEventName=ValueChanged` 实时联动 |
| DatePicker | `组件.文本`（yyyy-MM-dd 最稳）+ `日期时间.解析` | `SelectionChangedHandler` → `SelectedDateChanged` |

**两个案例**：`EplControlsSuiteWorkbench`（7 窗体，含综合登记表单回传父窗）与 `EplControlsLessons`（8 课控制台自测，19 条 `[通过]`）。

- **第 28–30 阶段**：`UpdateAndVersioningLab`（语义化版本、检查更新、哈希校验、回滚）、`MachineVisionLab`（触发/取像/结果解析离线模拟）、`DesktopInteractionLab`（拖拽/剪贴板/自启/单实例/通知）。

- **第 31 阶段**：`ArchitectureLayersLab`（View/ViewModel/Core/Infrastructure 四层规范、接口隔离与 DI 范例）。

**边界**：SelectedItems 逐项遍历、ListBox 运行期增删项、ThreeState、DropDownOpened/Closed、BlackoutDates、Thumb/TickBar 归 C# 专属。课程版本 `1.5.7 → 1.5.8`。

## 程序更新与版本管理多窗口实训（第 33 阶段）

把控制台版 `EplUpdateLessons` 升级为 6 窗口工作台 `EplUpdateSuiteWorkbench`：总览 + 版本比较 / 检查更新 / 哈希校验 / 备份回滚 / 发布清单。

| 窗体 | 内容 |
|---|---|
| 版本比较 | 逐段比较主.次.修订，预发布低于正式版；非法输入拒绝 |
| 检查更新 | 当前版本 + 本地清单解析（`版本\|哈希\|包名\|入口`），按最高有效版本判定 |
| 哈希校验 | `SHA256文本` 实际值与期望值比对，大小写不敏感 |
| 备份回滚 | 只允许回滚到更低版本；损坏备份拒绝；可重置 |
| 发布清单 | 包名 / 版本 / 哈希 / 入口完整性校验与摘要 |

**规则层**：`main.e` 提供 `版本合法` / `版本比较` / `需要更新` / `哈希一致` / `回滚到` / `清单完整`；控制台版 `EplUpdateLessons` 保留为 `--all` 回归。

**边界**：全部离线，不联网、不写文件、不替换真实程序；回滚是模拟备份目录；清单格式为教学定义。

课程版本 `1.6.0 → 1.7.0`。

## 界面化补齐批量交付（第 34–43 阶段）

阶段 34–43 把剩余控制台-only / 文本窗主题升级为多窗口工作台；原控制台案例保留为速查 / `--all` 回归。

| 阶段 | 工作台 | 窗体 | 内容 |
|---|---|---|---|
| 34 | `EplVisionSuiteWorkbench` | 6 | 触发配置、帧预览、结果判定、阈值与重试、硬件边界；离线模拟 |
| 35 | `EplDesktopInteractionSuiteWorkbench` | 6 | 文件选择、拖拽模拟、剪贴板、开机自启、单实例与通知 |
| 36 | `EplSyntaxSuiteWorkbench` | 8 | 变量、运算符、条件、循环、方法递归、数组集合、综合练习 |
| 37 | `EplOopSuiteWorkbench` | 6 | 类与对象、结构体、枚举状态机、接口多态、属性与索引器 |
| 38 | `EplDiagnosticsSuiteWorkbench` | 6 | 异常分类、捕获 / 最后、线程、定时器、正则 |
| 39 | `EplReportSuiteWorkbench` | 5 | 分页文本、HTML 预览、CSV、打印预览 |
| 40 | `EplBoundarySuiteWorkbench` | 5 | 能力对照、常见坑速查、编译错误门诊、自测范式 |
| 41 | `EplCollectionAdvancedSuiteWorkbench` | 5 | 自定义排序、字典 / TryGetValue、去重统计、删除边界 |
| 42 | `EplBasicsSuiteWorkbench`（扩展） | 8 | 新增 `格式化进阶Lab`：十进制金额、格式串、四种舍入 |
| 43 | `EplUnsafeInteropWorkbench` | 4 | sizeof / typeof、API 调用、指针与固定边界 |

**边界**：全部离线；模拟数据明确标注；真实设备、网络与文件写入不进入这些工作台。

课程版本 `1.7.0 → 1.8.0`。

## 延伸教学案例

- `SqliteDataAccess`：独立 C# ADO.NET + SQLite 课程，演示结构版本、参数化 SQL、事务回滚和本机临时数据库；无需数据库服务。详见 `SqliteDataAccess/README.md`。
- `OrmComparison`：EF Core 与 Dapper 的离线对照课程，共用校验规则与 SQLite 表结构，比较建表、事务、查询映射；不连接数据库服务或真实设备。详见 `OrmComparison/README.md`。
- `IndustrialWebWorkbench`：本机场合的 Web + 数据库 + 工业仿真综合案例，REST API、SQLite 与后台仿真在同一进程中协作；不连接真实 PLC 或数据库服务。详见 `IndustrialWebWorkbench/README.md`。
- `UnitTestingBasics`：纯规则与 xUnit 练习，演示如何为边界、异常和折扣上限写可重复断言。详见 `UnitTestingBasics/README.md`。
- `ConcurrencyWorkshop`：限流并发、`Channel` 生产者/消费者与多任务异常聚合。详见 `ConcurrencyWorkshop/README.md`。
- `EfCoreMigrationsLab`：版本化迁移、备份恢复与乐观并发冲突的离线演练。详见 `EfCoreMigrationsLab/README.md`。
- `ModbusTcpLoopback`：纯 C# MBAP 帧解析与本机回环 Modbus TCP 教学子集。详见 `ModbusTcpLoopback/README.md`。
- `CSharpDesignerWorkbench`：使用 EplStudio 窗口设计器设计界面、C# code-behind 实现逻辑的 hybrid 案例。详见 `CSharpDesignerWorkbench/README.md`。
- `DesignerDataGridWorkbench`：DataGrid/ComboBox/CheckBox 与 ObservableCollection 筛选。详见 `DesignerDataGridWorkbench/README.md`。
- `DesignerMultiWindowWorkbench`：3 个设计器窗体、构造参数传值、Closing 拦截。详见 `DesignerMultiWindowWorkbench/README.md`。
- `DesignerMvvmWorkbench`：同一界面两种写法、Binding 与 ICommand。详见 `DesignerMvvmWorkbench/README.md`。
- `DesignerTrendWorkbench`：Border 占位容器 + code-behind 注入 Polyline。详见 `DesignerTrendWorkbench/README.md`。
- `DesignerLocalizationWorkbench`：文本字典、CultureInfo 与 UTC。详见 `DesignerLocalizationWorkbench/README.md`。
- `DelegatesAndEventsLab`：Func/Action 多播、自定义 event、路由事件 Handled。详见 `DelegatesAndEventsLab/README.md`。
- `ModernCSharpSyntaxLab`：record、模式匹配、yield、Span、可空类型。详见 `ModernCSharpSyntaxLab/README.md`。
- `AsyncPitfallsLab`：ConfigureAwait、IAsyncEnumerable、ValueTask、超时。详见 `AsyncPitfallsLab/README.md`。
- `MemoryAndDisposalLab`：IDisposable、值/引用复制、stackalloc、装箱。详见 `MemoryAndDisposalLab/README.md`。
- `ReflectionAndAttributesLab`：自定义特性校验、Assembly.GetTypes 扫描。详见 `ReflectionAndAttributesLab/README.md`。
- `DesignPatternsLab`：策略/工厂/仓储/装饰器与 SOLID。详见 `DesignPatternsLab/README.md`。
- `TestingAdvancedLab`：Fake/Stub/Mock、依赖注入、失败路径。详见 `TestingAdvancedLab/README.md`。
- `DiagnosticsAndPerformanceLab`：结构化日志、脱敏、Stopwatch 与分配测量。详见 `DiagnosticsAndPerformanceLab/README.md`。
- `SecurityByDesignLab`：参数化 SQL、路径遍历、PBKDF2、凭据脱敏。详见 `SecurityByDesignLab/README.md`。
- `PackagingAndCiLab`：清单校验器、发布选项与门禁顺序。详见 `PackagingAndCiLab/README.md`。
- `EplToCSharpTranslationLab`：16 项逐条翻译与能力边界。详见 `EplToCSharpTranslationLab/README.md`。
- `SignalRRealtimeWorkbench`：Channel 广播扇出，对应 SignalR 概念。详见 `SignalRRealtimeWorkbench/README.md`。
- `CsvXmlSerializationLab`：CSV 转义、XDocument 与 UTF-8 BOM。详见 `CsvXmlSerializationLab/README.md`。
- `GlobalizationLab`：数字/日期/排序的区域差异与固定偏移。详见 `GlobalizationLab/README.md`。
- `LocalizationCourse`：多语言六节实训，资源回退、语言切换服务、在线翻译、打包校验、故障排查与优化。详见 `LocalizationCourse/README.md`。
- `IndustrialDesktop`：Windows-only C# WPF 离线点检模拟台，演示数据绑定、异步 UI 和取消，不连接真实设备。详见 `IndustrialDesktop/README.md`。
- `NetworkDebugWorkbench`：EplStudio C# 窗口版 NuGet 网络调试台，演示 TCP 分帧、UDP、HEX 与本机回环。详见 `NetworkDebugWorkbench/README.md`。
- `samples/示例工程`：EPL 控制台最小入门。
- `samples/ToolboxInputControlsLab`：WPF 控件、输入与校验。
- `samples/CrystalRescue2D`：WPF 键鼠、循环状态、Canvas 与游戏逻辑。
- `samples/IndustrialMultiWindowSolution`：WPF 多窗体与工业 MES 离线综合方案。
- `samples/EplNuGetPackageDemo`：EPL 调用 .NET/NuGet API 和泛型方法调用示例。

## EPL 与 C# 的能力边界

EPL 是编译为 C# 的中文风格子集，不等同完整 C#。可用 EPL 学习变量、运算、分支、循环、一维数组、基础 List、方法、类/接口子集和异常处理。完整 C# 基础代码集中在 `CSharpBasics/Program.cs`；LINQ、泛型定义、`async/await` 文件操作见 `AdvancedTopics/Program.cs`，ASP.NET 见 `AspNetStarter/Program.cs`。这些是 EplStudio 原生 C# 工程中的普通 C# 源码，不依赖 Visual Studio 项目文件。

## C# 可空引用类型约定

本课程 C# 源码大量使用 `string?`、`object?` 等可空引用类型注解。EplStudio 原生 `project.json` 工程没有 `.csproj`，早期版本的实时语义诊断会回退到「注解上下文禁用」，于是每处注解都报 `CS8632`（例如 `AsyncPitfallsLab/Program.cs` 的 `string? line = Console.ReadLine();`）。现在有两层保障：

- 编译宿主在 `CSharpNullable` 未显式声明时默认只启用**注解上下文**（`NullableContextOptions.Annotations`）：`string?` 合法，但不会额外开启可空性分析告警，避免给已有代码引入一串 `CS86xx`。补全/实时诊断、EPL 转译编译和 C# 正式构建三处编译选项保持一致；若工程显式声明 `enable` / `warnings` / `annotations` / `disable`（例如通过 MSBuild 求值），仍以显式值为准。
- 所有含可空注解的 `.cs` 文件顶部显式写了 `#nullable enable annotations`，因此即使使用尚未重建编译宿主的旧版本 IDE 打开课程，编辑时也不会再出现 `CS8632`。该指令只声明注解合法，不改变可空性警告设置；把源码移入标准 `.csproj`（如 `<Nullable>enable</Nullable>`）时注解同样有效，由项目决定是否开启可空性告警。

按 F5 编译运行不受影响，案例的 `--all` 自测结论也保持不变。
