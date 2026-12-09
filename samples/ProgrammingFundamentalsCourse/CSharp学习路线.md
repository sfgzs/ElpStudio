# C# 教学案例：分阶段完善计划

本计划把 C# 原生语法与 EPL 的中文风格子集分开教学。先巩固现有可运行样例，再按阶段添加独立案例；每一阶段都以本机可运行、明确预期结果和自动化验证为完成标准。不依赖真实 PLC、串口、互联网账号或生产凭据。

## 当前 C# 案例基线

| 案例 | 现状 | 入口 |
|---|---|---|
| C# 基础 | .NET 8 控制台含 13 个可选主题，支持菜单、单课和全部运行；已加入离线工单和本地 JSON 配置练习 | [`CSharpBasics`](CSharpBasics/README.md) |
| C# 进阶 | 展示泛型、LINQ、多态及异步临时文件读写 | [`AdvancedTopics/Program.cs`](AdvancedTopics/Program.cs) |
| C# NuGet / JSON | 对照 `System.Text.Json` 与 Newtonsoft.Json、逐字段往返验证、动态配置错误恢复 | [`../../NuGetPackageDemo/README.md`](../../NuGetPackageDemo/README.md) |
| C# NuGet 网络调试 | `System.IO.Pipelines` TCP 长度分帧、UDP 数据报、文本/HEX 与本机回环 | [`NetworkDebugWorkbench/README.md`](NetworkDebugWorkbench/README.md) |
| ASP.NET Core | 本机 REST API：路由、JSON 校验、状态码与 loopback 客户端 | [`AspNetStarter/README.md`](AspNetStarter/README.md) |
| C# 数据访问 | ADO.NET + SQLite：参数化 SQL、迁移、事务和记录映射 | [`SqliteDataAccess/README.md`](SqliteDataAccess/README.md) |
| C# ORM 对照 | EF Core 与 Dapper：同表结构、参数绑定、事务、查询映射和结果对照 | [`OrmComparison/README.md`](OrmComparison/README.md) |
| C# 工业 Web | 本机 REST API + SQLite + 确定性仿真设备与报警状态迁移 | [`IndustrialWebWorkbench/README.md`](IndustrialWebWorkbench/README.md) |
| C# 测试入门 | 纯规则拆分、AAA、`[Theory]` 边界表与异常断言 | [`UnitTestingBasics/README.md`](UnitTestingBasics/README.md) |
| C# 并发 | `Task.WhenAll` 限流、`Channel` 聚合、异常收集与取消 | [`ConcurrencyWorkshop/README.md`](ConcurrencyWorkshop/README.md) |
| C# 迁移与恢复 | 版本化迁移、备份恢复、乐观并发冲突 | [`EfCoreMigrationsLab/README.md`](EfCoreMigrationsLab/README.md) |
| C# 工业协议 | MBAP 帧解析、功能码 03、异常响应与超时 | [`ModbusTcpLoopback/README.md`](ModbusTcpLoopback/README.md) |
| C# 设计器驱动 | EplStudio 窗口设计器 JSON + 生成 partial + C# code-behind | [`CSharpDesignerWorkbench/README.md`](CSharpDesignerWorkbench/README.md) |
| P0 设计器 | DataGrid/ComboBox/CheckBox 与 ObservableCollection 筛选 | [`DesignerDataGridWorkbench/README.md`](DesignerDataGridWorkbench/README.md) |
| P0 设计器 | 3 个设计器窗体、构造参数传值、Closing 拦截 | [`DesignerMultiWindowWorkbench/README.md`](DesignerMultiWindowWorkbench/README.md) |
| P0 设计器 | 同一界面两种写法、Binding 与 ICommand | [`DesignerMvvmWorkbench/README.md`](DesignerMvvmWorkbench/README.md) |
| P0 设计器 | Border 占位容器 + code-behind 注入 Polyline | [`DesignerTrendWorkbench/README.md`](DesignerTrendWorkbench/README.md) |
| P0 设计器 | 文本字典、CultureInfo 与 UTC | [`DesignerLocalizationWorkbench/README.md`](DesignerLocalizationWorkbench/README.md) |
| P1 语言 | Func/Action 多播、自定义 event、路由事件 Handled | [`DelegatesAndEventsLab/README.md`](DelegatesAndEventsLab/README.md) |
| P1 语言 | record、模式匹配、yield、Span、可空类型 | [`ModernCSharpSyntaxLab/README.md`](ModernCSharpSyntaxLab/README.md) |
| P1 语言 | ConfigureAwait、IAsyncEnumerable、ValueTask、超时 | [`AsyncPitfallsLab/README.md`](AsyncPitfallsLab/README.md) |
| P1 语言 | IDisposable、值/引用复制、stackalloc、装箱 | [`MemoryAndDisposalLab/README.md`](MemoryAndDisposalLab/README.md) |
| P1 语言 | 自定义特性校验、Assembly.GetTypes 扫描 | [`ReflectionAndAttributesLab/README.md`](ReflectionAndAttributesLab/README.md) |
| P1 语言 | 策略/工厂/仓储/装饰器与 SOLID | [`DesignPatternsLab/README.md`](DesignPatternsLab/README.md) |
| P2 工程 | Fake/Stub/Mock、依赖注入、失败路径 | [`TestingAdvancedLab/README.md`](TestingAdvancedLab/README.md) |
| P2 工程 | 结构化日志、脱敏、Stopwatch 与分配测量 | [`DiagnosticsAndPerformanceLab/README.md`](DiagnosticsAndPerformanceLab/README.md) |
| P2 工程 | 参数化 SQL、路径遍历、PBKDF2、凭据脱敏 | [`SecurityByDesignLab/README.md`](SecurityByDesignLab/README.md) |
| P2 工程 | 清单校验器、发布选项与门禁顺序 | [`PackagingAndCiLab/README.md`](PackagingAndCiLab/README.md) |
| P3 扩展 | 16 项逐条翻译与能力边界 | [`EplToCSharpTranslationLab/README.md`](EplToCSharpTranslationLab/README.md) |
| P3 扩展 | Channel 广播扇出，对应 SignalR 概念 | [`SignalRRealtimeWorkbench/README.md`](SignalRRealtimeWorkbench/README.md) |
| P3 扩展 | CSV 转义、XDocument 与 UTF-8 BOM | [`CsvXmlSerializationLab/README.md`](CsvXmlSerializationLab/README.md) |
| P3 扩展 | 数字/日期/排序的区域差异与固定偏移 | [`GlobalizationLab/README.md`](GlobalizationLab/README.md) |
| P3 多语言 | 资源文件、语言切换服务、在线翻译、发布打包、故障排查、优化 | [`LocalizationCourse/README.md`](LocalizationCourse/README.md) |
| C# WPF | 事件、数据绑定、异步点检、取消与 UI 错误状态 | [`IndustrialDesktop/README.md`](IndustrialDesktop/README.md) |
| C# 综合实训 | 配置分层、结构化日志、模块组合、SQLite 和发布 | [`CapstoneWorkshop/README.md`](CapstoneWorkshop/README.md) |
| EPL 调包对照 | 演示 EPL 如何调用 .NET / NuGet API；不是 C# 工程 | [`../../EplNuGetPackageDemo/README.md`](../../EplNuGetPackageDemo/README.md) |

## 逐步实施路线

### 第 0 阶段：统一入口和运行环境（已开始）

- 将 C# 项目从综合课程说明中独立列出；明确 .NET SDK、运行命令和案例语言。
- 补充基础课程分段阅读、自测题与 EPL/C# 边界说明。
- 验收：C# 项目能独立启动；不依赖公网或外部开发工具；案例目录和链接准确。

### 第 1 阶段：C# 语法分课与练习（第一轮已完成）

- 第一轮已将 `CSharpBasics` 整理为 11 个基础主题：输入输出、类型、运算、分支、循环、集合、字符串、方法、面向对象、输入校验和 LINQ；第 2 阶段新增的领域工单课程见下节。
- 已提供交互菜单、`--lesson <编号>` 单课入口与 `--all` 总览入口；不改变现有工程路径。
- 已加入空白输入、无效数字、整数溢出、分数范围、除数为零、空集合和空 LINQ 结果的边界练习，并用 `[通过]` 自测断言核对结果。
- 已将分数解析、等级边界和除法边界抽为可测规则；回归测试覆盖有效/无效输入及边界值。
- 验收通过：C# 项目使用警告视为错误的方式独立构建；首轮总览的边界自测均通过；无效成绩、姓名修剪及错误菜单输入均已实跑验证。

### 第 2 阶段：面向对象、集合与测试（已完成首轮）

- 已新增第 12 课“设备工单”：`Device` 与工单组合；维修/点检工单继承抽象基类并以多态方式展示；泛型 `IWorkOrderRepository<T>` 和内存实现管理集合、按状态筛选并排序。
- 已加入空白设备字段和工单描述校验、重复未完成工单保护、完成状态变更；全程只使用本地内存数据，不访问数据库、网络或硬件。
- 已增加 Arrange-Act-Assert 风格单元测试，覆盖模型输入、重复规则、工单完成、泛型仓储过滤和多态实例类型。
- 验收：基础项目无警告构建；工单单课与 `--all` 可运行；规则测试通过。可继续进入第 3 阶段文件、JSON 与 NuGet。

### 第 3 阶段：文件、JSON、配置与 NuGet（首轮已完成）

- 已在基础课加入本机临时 UTF-8 JSON 文件读写、`System.Text.Json` 类型化反序列化、必需字段/范围校验和损坏 JSON 拒绝；临时文件在 finally 中清理。
- 已扩充 `NuGetPackageDemo`：并列演示系统自带 `System.Text.Json` 与 NuGet 的 Newtonsoft.Json；针对姓名、年级、分数逐字段验证两种序列化往返，并对格式损坏的动态配置给出可读恢复结果。
- 已说明 NuGet 固定版本、全局包缓存、首次恢复网络要求、兼容性/安全审查与 UTF-8 输出；不加入真实凭据。
- 验收：基础项目无警告构建；JSON/config 单元测试覆盖正常、缺失、非法/越界字段；NuGet 示例逐字段检查系统 JSON 与 Newtonsoft 往返，并验证损坏配置的恢复提示；首次还原和缓存边界已在案例说明中明确。

### 第 4 阶段：异步、HTTP 与本地 Web API（首轮已完成）

- 已加强 `AdvancedTopics` 的 `async/await`、取消令牌、取消异常处理、I/O 错误提示和临时文件资源清理。
- 已将 `AspNetStarter` 扩展为本机 REST API：课程查询、工单列表/创建/单项查询；JSON 语法和字段校验、415/400/201/404 状态码；请求大小限制；常驻服务仅监听 `127.0.0.1`。
- 已加入 `--self-test` loopback 客户端流程和 ASP.NET Core HTTP 集成测试，有限请求超时；不访问公网，不跳过 TLS 证书验证。
- 验收：本机 HTTP 集成测试覆盖有效请求、无效内容类型、损坏 JSON、字段错误、创建后查询及未知资源；地址校验拒绝非 loopback 和 HTTPS 配置；样例构建和文档命令均通过。

### 第 5 阶段：数据库访问与数据建模（首轮已完成）

- 已新增 `SqliteDataAccess` C# 控制台课程，基于 `Microsoft.Data.Sqlite` 展示 ADO.NET connection/command/reader 生命周期、类型化数据映射和可重置的临时数据库。
- 已加入事务内 `user_version` 结构迁移、参数绑定、批量事务和失败回滚；较新 schema 明确拒绝，示例不拼接用户输入、不连接真实服务或凭据。
- 已添加 SQLite 集成测试，覆盖迁移重复运行、版本号、数据映射、注入形状输入按字面值保存、失败批次无部分写入和较新版本拒绝；与既有 SQLite 案例及 EF Core InMemory 教学说明互相区分。
- 验收：EF Core / Dapper 对照已在第 8 阶段单列案例；本轮 ADO.NET 样例通过独立构建和本机临时文件测试，所有数据库测试数据隔离且自动清理。

### 第 6 阶段：桌面应用与工业边界（首轮已完成）

- 已新增 Windows-only WPF C# 离线点检模拟台，展示事件驱动、`INotifyPropertyChanged`、数据绑定与 `ICommand`；与 EPL WPF 教学窗体形成并列对照。
- 已加入异步进度、取消令牌、运行/完成/取消/错误状态和显式异常提示；耗时模拟使用 `Task.Delay` 异步执行，UI 不等待阻塞调用。
- 当前只模拟本地演示设备，无真实 PLC/串口/网络连接和写操作；接口可注入确定性模拟器，成功/取消/错误路径由单元测试覆盖。
- 验收：Windows WPF 工程构建成功；ViewModel 测试不启动窗口，覆盖绑定属性变化、命令可用性、完成、取消与失败；文档标明 Windows 运行要求和工业安全边界。

### 第 7 阶段：调试、打包和综合实训（首轮已完成）

- 已新增 `CapstoneWorkshop` 离线综合工程，组合通用主机、依赖注入、配置、结构化控制台日志、应用服务与 SQLite ADO.NET 持久化。
- 已示范 `appsettings.json` → 环境变量 → 命令行的覆盖顺序，验证延迟配置范围；演示显式事务、可读工单日志和 Ctrl+C 取消，临时数据库在退出时清理。
- 已提供断点调试路径、依赖/运行时说明、框架依赖发布及安全临时目录清理命令；发布输出的 appsettings 和 SQLite native assets 均在干净输出目录实测可运行。
- 验收：独立严格构建零警告；配置优先级/非法值、持久化结果和取消不写入测试通过；发布到全新目录运行成功，测试样本/数据库均隔离清理。

### 第 8 阶段：ORM 对照与数据访问扩展（首轮已完成）

- 已新增 `OrmComparison` C# 控制台案例，用 `Microsoft.EntityFrameworkCore.Sqlite` 8.0.34 与 `Dapper` 2.1.66 对同一本机临时 SQLite 表执行相同工单写入和查询。
- 共用 `WorkOrderRules` 落实设备编号/描述校验与 UTC 时间戳格式；EF Core 用 `DbContext`/`EnsureCreated`/变更跟踪/事务，Dapper 用显式 SQL、命名参数、事务和手工结果映射。
- 学员可输入 1/2/3 分课运行或带 `--all` 一次对照；两种实现的字段按同一规则比对，结果一致时才输出通过。案例不连真实数据库、不加载凭据，首次 NuGet 还原是唯一网络步骤。
- 验收：课程菜单可打开新案例；行为测试覆盖两种实现的写入/查询、参数形状文本按字面值保存、无效批次不留下部分数据，以及对照规则识别字段差异；临时数据库自动清理。

### 第 9 阶段：Web、数据库与工业应用融合（首轮已完成）

- 已新增 `IndustrialWebWorkbench`，把 `AspNetStarter` 的本机 REST API、`OrmComparison` 的 EF Core + SQLite 和 `IndustrialDesktop` 的离线工业边界组合成一个进程内案例。
- Web 侧强制 `127.0.0.1` HTTP 地址校验、16 KiB 请求体上限、JSON 字段校验与 400/404/409/415/413 状态码；数据库侧用 `EnsureCreated` 初始化临时 SQLite，并由统一仓储串行化遥测、工单和报警访问。
- 工业侧用 `BackgroundService` 按确定性公式生成三台仿真设备的温度/压力，阈值触发教学报警并支持 `active → acknowledged` 迁移；不连接 PLC、串口或外部 broker，取消令牌驱动停止。
- 提供 `--self-test` 本机回环演练：等待遥测、创建工单、读取列表、确认活动报警并删除临时数据库。
- 验收：HTTP 集成测试覆盖地址拒绝、设备列表、遥测查询、工单校验与持久化、报警确认/重复确认、未知资源和内容类型；仿真取消路径不残留后台任务；案例构建与菜单打开验证通过。

### 第 10 阶段：测试、并发、迁移与工业协议补齐（首轮已完成）

- 补齐 `AdvancedTopics`：新增 README 与可测规则 `AdvancedTopicRules.cs`，行为测试直接覆盖 LINQ 边界、泛型、多态和异步文件取消/清理。
- 补齐 `NetworkDebugWorkbench`：基线表加入该案例；长度前缀、HEX 解码、字节显示与会话校验抽到 `NetworkProtocolRules.cs`，并新增不启动窗口的协议测试。
- 新增 `UnitTestingBasics`：把金额/客户/折扣规则写成纯函数，配套 xUnit 练习演示 AAA、`[Theory]` 边界表与异常断言。
- 新增 `ConcurrencyWorkshop`：`Task.WhenAll` + `SemaphoreSlim` 限流、有界 `Channel<T>` 聚合、`ConcurrentDictionary` 分桶与多任务异常收集，取消令牌贯穿三个规则。
- 新增 `EfCoreMigrationsLab`：用 `user_version` 做两次事务内迁移，演示 `VACUUM INTO` 备份、文件恢复和 `IsConcurrencyToken` 乐观并发；高于支持版本的结构明确拒绝。
- 新增 `ModbusTcpLoopback`：纯 C# 实现 MBAP 帧、功能码 03、异常响应 0x01/0x02/0x03 与本机回环超时/失败注入，不连接真实 PLC。
- 验收：六个专项测试文件共 58 项用例通过；所有新案例菜单/清单/文档同步，课程版本升至 `1.3.0`。协议与仿真仍属教学子集，不代表现场设备或生产迁移/备份验收。

### 第 11 阶段：C# 工程使用窗口设计器（首轮已完成）

- 调研 GitHub 上 WinForms/WPF/Avalonia、SharpDevelop WpfDesigner、BuilderHMI.Lite 和 WinForms 进程外设计器方案，结论记录于 `docs/CSharp设计器方案调研.md`：采用“设计器 JSON 中立文档 + 构建期 partial 生成 + C# code-behind”。
- 新增 `DesignerFormCodeGenerator`：从 `FormDefinition` 生成 `partial class : Window`、控件字段、`InitializeComponent()`、Canvas 坐标布局和事件绑定；先支持 TextBlock/Label/TextBox/Button/StatusBar/Border/GroupBox。
- 构建管线：`MainWindow.xaml.cs` 仅当工程目录存在真实 `forms/*.json` 时才把窗体传给编译器；`CompileCSharp` 注入生成的 `Designer.g.cs`。纯代码 C# 窗口工程不受影响。
- 新增 `CSharpDesignerWorkbench` 案例：设计器保存的 `forms/MainForm.json` 与 `MainForm.cs` 事件代码配合，演示界面/逻辑分离。
- 二次回归修复（F5 实际运行时暴露）：`Program.cs` 顶层语句不带 `[STAThread]` 会抛「调用线程必须为 STA」，现改为显式 `[STAThread] Main`；新建 C# 窗口工程模板同步补齐；编译宿主新增 `CSharpWindowEntryPointGuard`，把纯顶层语句入口自动包装成 STA 入口（保留 using 与 `#line` 行号）。另修复 `Canvas.LeftProperty/TopProperty` 只接受 `double`，生成器改输出 `24.0`，消除 `ArgumentException: “24”不是属性“Left”的有效值`。
- 三次回归修复（用户双击设计器按钮后 F5 暴露）：① `OpenOrCreateControlHandler` 给 C# 工程生成 `EplStudio______Click`（中文控件名被正则全替换成下划线）+ 静态类空方法，生成器却把它当 `MainForm` 实例方法绑定 → `CS1061`；现改为「生成器只绑定 code-behind 中确实声明的方法（未实现则输出注释与 `EPLDESIGN1` 警告）+ 双击生成可读的 `EplStudio_<控件名>_Click` 并插入可编辑的 partial 类实例方法存根」。② Button 事件一直绑在 `MouseLeftButtonUp`，被 `ButtonBase` 类处理器标记 `Handled` 后实例处理器收不到，程序能启动但点击无反应；现 Button 改绑 `Click`、Label 保留 `MouseLeftButtonUp`。
- 验收：生成器单测覆盖字段、布局、字符串转义、不支持控件的明确报错、窗口级 EPL 钩子不产生悬空调用、坐标 double 字面量、未实现处理器不生成悬空调用、Button 用 `Click`、中文标识符保留；STA 守卫 7 项用例；案例清单测试核对 project.json、窗体 JSON、code-behind、`[STAThread]` 入口、模板、菜单与 App/宿主源码。除两个独立 WPF 工程实际运行验证（顶层语句包装路径、案例显式入口路径）外，新增 `click-runtime-check` 端到端工程：坏窗体编译 0 错误并报告未连接处理器，干净窗体实际运行触发 `Button.ClickEvent`，结果文本由「尚未登记」变为「已登记第 1 张工单」。课程版本升至 `1.4.3`（不升版本用户副本不会被覆盖，修复无法送达）。


### 第 12 阶段：设计器案例族（首轮已完成）

- 扩展 `DesignerFormCodeGenerator` 支持 `ListBox` / `ComboBox` / `CheckBox` / `DataGrid`：`Items` 用换行、竖线或逗号分隔；`DataGridColumns` 生成 `DataGridTextColumn`（表头同时作绑定路径，中文属性名合法）；`SelectionChangedHandler` 绑 `SelectionChanged`，`ChangedHandler` 绑 `Click`（勾选与取消勾选都触发）。修复 `Border` 无 `FontSize` 导致的 CS0117。
- 新增 5 个设计器案例：数据绑定表格、多窗体导航与传参、code-behind/MVVM 对照、Border 占位容器实时趋势、多语言与区域格式。设计器画界面，C# 写逻辑；多窗体案例一次生成 3 个 partial 窗体类。
- 每个案例都把纯业务规则抽成独立 `*Rules.cs` 供测试链接；`Designer.g.cs` 每次构建重新生成，不覆盖学员源码。
- 验收：19 个新案例独立编译 0 错误，5 个 WPF 案例实际启动 2.5 秒无未处理异常；新增端到端工程实际触发 `Button.Click`、`DataGrid.SelectionChanged`、`ComboBox.SelectionChanged`、`CheckBox.Click`，状态栏依次从「已添加 P-101」变为筛选结果。生成代码仍保持 Button=`Click`、Label=`MouseLeftButtonUp`、窗口级事件不绑定。

### 第 13 阶段：语言核心专题（首轮已完成）

- 新增 6 个纯离线控制台案例：委托/Lambda/事件与路由事件 `Handled` 陷阱；`record`/模式匹配/`yield`/`Span`/可空类型；`ConfigureAwait`/`IAsyncEnumerable`/`ValueTask`/超时；`IDisposable`/值引用复制/装箱/分配观测；特性+反射校验+插件发现；策略/工厂/仓储/装饰器与 SOLID。
- 统一交互入口：输入课程序号运行单课、`0` 全部、`q` 退出、`--all` 一次跑完；每课都有 `[通过]` 自测断言，且规则是纯函数或内存对象，不访问网络、文件或设备。
- 验收：6 个案例独立编译与 `--all` 实跑通过，规则均链接到 `EplStudio.Tests` 供行为断言。

### 第 14 阶段：工程实践（首轮已完成）

- 新增 `TestingAdvancedLab`（Fake/固定时钟/失败注入）、`DiagnosticsAndPerformanceLab`（结构化日志、脱敏、测量）、`SecurityByDesignLab`（参数化 SQL、路径遍历、PBKDF2、凭据脱敏）、`PackagingAndCiLab`（可运行的清单校验器，对应生产化路线图阶段 5）。
- 验收：4 个案例独立编译与 `--all` 实跑通过；`PackagingAndCiLab` 的 `Evaluate` 为纯函数，可喂任意文件集合而不碰真实文件系统。

### 第 15 阶段：扩展与本软件独有对照（首轮已完成）

- 新增 `EplToCSharpTranslationLab`：把 EPL 课程 15 项逐条翻译成 C#（共 16 条），明确 LINQ/泛型/`async`/反射等能力必须走 C# 路径；这是 EplStudio 独有、其它 C# 教程没有的对照。
- 新增 `SignalRRealtimeWorkbench`（用 `Channel<T>` 复刻 Hub 广播扇出，零 NuGet 依赖）、`CsvXmlSerializationLab`（CSV 引号转义、`XDocument`、UTF-8 BOM）、`GlobalizationLab`（`zh-CN`/`en-US`/`de-DE` 数字格式、区域排序、UTC 固定偏移）。
- 验收：4 个案例独立编译与 `--all` 实跑通过；`de-DE` 的 `1.234,50` 与 `en-US` 的 `1,234.50` 形成可断言的区域差异。

### 第 25 阶段：多语言与本地化（附件六节大纲）

- 新增 `LocalizationCourse`：按「资源文件 → 语言切换服务 → 在线翻译接入 → 发布与资源打包 → 常见故障排查 → 优化方案」六节编排，`--all` 一次跑完并输出 `[通过]` 自检。
- 覆盖回退链（当前语言 → 默认语言 → Key）、占位符校验、语言切换事件与防重复、失败回退原文、Key × 语言全遍历打包校验、术语库与高频文本缓存。
- 验收：规则层接入 `EplStudio.Tests`，交互入口与真实编译均通过。

| P3 工程实战 | 程序更新、相机视觉、桌面交互 | `UpdateAndVersioningLab` / `MachineVisionLab` / `DesktopInteractionLab` |

| P3 架构 | 四层规范与依赖方向 | `ArchitectureLayersLab/README.md` |

## 每阶段的实施顺序

1. 盘点现有案例、公开 API 和测试；不先搬目录或改动用户已有副本。
2. 选一个小主题，补学习目标、先修条件、操作步骤、预期输出与安全边界。
3. 实现最小可运行改动，并为核心行为增加本地回归测试。
4. 运行相应工程构建和定向测试，验证文档命令与真实入口一致。
5. 递增案例版本，保证旧样例副本升级时不覆盖学习者文件；完成一阶段后再开始下一阶段。

**优先级建议：第 1 阶段 → 第 2 阶段 → 第 3 阶段 → 第 4 阶段 → 第 5 阶段 → 第 6 阶段 → 第 7 阶段 → 第 8 阶段 → 第 9 阶段 → 第 10 阶段 → 第 11 阶段 → 第 12 阶段 → 第 13 阶段 → 第 14 阶段 → 第 15 阶段。** 基础语法、练习和测试先稳定，再扩展 Web、数据库和工业应用，避免一次引入过多概念。
