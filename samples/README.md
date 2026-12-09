# EplStudio 教学案例路线图

本索引按学习目标重新归类全部案例；分类只影响学习导航，不移动工程目录。各案例仍可从 IDE“文件 → 教学案例”打开，也可直接打开对应目录中的 `project.json`。案例包含 EPL 与少量 C# 项目，语言类型请以案例的 `project.json` 或 `.csproj` 为准。

## 建议学习顺序

1. **先学语法与交互**：示例工程（控制台入门）→ 编程基础与应用课程 → `EplSyntaxSuiteWorkbench`（推荐，8 窗交互）/ `EplSyntaxLessons`（控制台速查）→ 输入校验、控件与布局练习。
2. **再学数据和文件**：CSV / SQLite → 本地文件 → 数据库连接与查询；先离线再接外部服务。
3. **再学网络和设备**：先本机网络与可靠性模拟，再选协议案例；仅连接自己管理或明确获准的设备。
4. **最后做综合应用**：工业看板、工单、追溯、多窗体和视觉工位案例。
5. **EPL 能力补齐**：按下方 `I. EPL 语言与能力实训` 逐项学习语言规范里已实现、原先没有专门案例的能力（属性代码控制、类型、异常、线程、正则、报表、指针、窗体运行时、自测、边界与排错）。
6. **多窗口综合实训（推荐入口）**：从下方 `J. EPL 多窗口综合实训` 进入，把同类单窗体案例按主题串成一条完整实训链；原案例保留为单知识点速查版，窗口尺寸等本地修改不会被覆盖。
7. **字符串能力补齐**：按下方 `K. EPL 字符串能力实训` 逐项对照 C# 常用字符串操作清单（插值、格式化、编码、空合并、Parse/TryParse 等），重点看 `EplStringSuiteWorkbench` 与 `EplStringLessons`。
8. **时间与日期能力补齐**：按下方 `L. EPL 时间与日期能力实训` 逐项对照 C# 常用 DateTime / TimeSpan / DateTimeOffset 清单（当前时间三态、属性、Add/Subtract、ToString 格式、Parse/TryParse/TryParseExact、间隔与时区），重点看 `EplDateTimeSuiteWorkbench` 与 `EplDateTimeLessons`。
9. **数值、数学与集合能力补齐**：按下方 `M. EPL 数值、数学与集合能力实训` 逐项对照整套基础清单（Math、Convert、Array、List/Dictionary/HashSet/Queue/Stack、Parse/TryParse、ToString 格式），重点看 `EplBasicsSuiteWorkbench` 与 `EplBasicsLessons`。
10. **界面化与语言能力工作台（推荐）**：从下方 `P. EPL 界面化补齐工作台` 与 `Q. EPL 语言能力工作台` 进入——程序更新与版本、相机视觉、桌面交互、语法、类型与对象、诊断、报表、边界门诊、集合进阶、指针互操作、格式化进阶共 10 个主题的交互工作台；对应控制台课程保留为回归 / 速查。
11. **C# 单独路径**：从 [`ProgrammingFundamentalsCourse/CSharpBasics/README.md`](ProgrammingFundamentalsCourse/CSharpBasics/README.md) 开始，按阶段循序学习；路线及待补案例见 [C# 教学案例分阶段计划](ProgrammingFundamentalsCourse/CSharp学习路线.md)。

## 案例分类

### A. 编程入门、交互与界面

- `示例工程` — EPL 控制台入门。
- `ProgrammingFundamentalsCourse` — EPL 基础课程窗体；配套 C# 项目单列在 C# 路径。
- `InputValidationDemo`、`ArithmeticBlitz` — 输入校验、运算与基础逻辑。
- `ToolboxInputControlsLab`、`ToolboxCommandBarsDemo`、`ConfigDebugPanel` — 输入控件、菜单工具栏和配置调试。
- `ContainerLayoutLab`、`FrameViewboxLab`、`BorderlessWindowDemo` — 窗体布局与外观。
- `窗口互相跳转示例`、`KeyboardNavigationDemo`、`WizardDemo`、`CloseConfirmationDemo` — 导航、键盘焦点、分步流程和关闭确认。
- `AdminPortalWorkbench` — 管理后台风格的表单与交互综合练习。

### B. 数据、数据库与文件

- `CsvDataGridDemo`、`DatabaseTableViewerDemo` — CSV 与只读数据表格。
- `SqliteAssetLedger`、`DatabaseSelectionWorkbench` — SQLite CRUD、事务与数据库选型。
- `RemoteDatabaseConnectivityLab` — 远程数据库只读连接练习。
- `FileDeskTutorial`、`FileWatcherLogDemo` — 本地文件操作与文件变化监视。

### C. 网络基础与应用协议

- `NetworkBasicsDemo`、`NetworkReliabilityLab` — TCP/UDP、HEX、分帧、超时、重连、TLS 和本机故障模拟。
- `HttpProxyDemo`、`HttpResumeDownloadDemo` — HTTP(S) 代理请求与续传下载。
- `FtpClientDemo`、`MailClientDemo` — FTP/FTPS 与 SMTP/POP3。
- `WebSocketClientDemo`、`WebSocketPersistentClientDemo`、`WebSocketServerDemo` — WebSocket 请求响应、长连接客户端与服务端。

### D. 工业设备与现场通信

- `SerialPortDemo` — 串口配置、端口选择与收发。
- `ModbusTestBench`、`ModbusCrcWorkbench` — Modbus 通信与离线 CRC 校验。
- `MqttTestBench` — MQTT 发布、订阅与消息处理。
- `SiemensOpcUa`、`OmronFinsDemo`、`EtherNetIPLoopback`、`CanBusDemo` — OPC UA、FINS、EtherNet/IP 与 CAN。
- `DeviceParameterAssistant` — 离线设备参数组织与比对。

### E. 工业业务与数据可视化

- `IndustrialOperatorConsole`、`IndustrialMimicPanel` — 操作台、设备状态与仿真画面。
- `IndustrialAlarmEventDemo`、`IndustrialMaintenanceWorkOrderDemo` — 报警事件、点检与维修工单。
- `IndustrialOeeAndonDemo`、`IndustrialEnergyMonitoringDemo`、`TemperaturePressureTrend` — OEE/Andon、能耗和趋势。
- `IndustrialHistorianDemo`、`IndustrialSpcQualityDemo` — 历史数据与 SPC。
- `IndustrialRecipeBatchTraceDemo`、`IndustrialWorkOrderQualityLab`、`InspectionPlannerDemo` — 配方批次追溯、工单质量和巡检排程。
- `IndustrialMultiWindowSolution` — 多窗体制造执行综合实训。

### F. 图像、多媒体与游戏化练习

- `ImageViewerLab`、`MediaAnnotationDemo`、`OpenCvImageProcessing` — 图像浏览、多媒体标注与视觉质检。
- `CrystalRescue2D`、`MarsMazeQuest`、`MarsGreenhouseLab`、`StarWordQuest` — 游戏循环、输入、状态和仿真交互。

### G. 安全、扩展与系统集成

- `CryptoWorkbench` — 安全编码与加密概念练习。
- `ToolboxPluginDemo` — 工具箱插件清单和扩展边界。
- `TrayLifecycleDemo`、`WindowsStartupDemo` — 系统托盘和经用户授权的开机启动。

### H. C# 与 .NET（独立学习路径）

C# 案例不与 EPL 案例混成一条语法路线。现有可运行入口如下：

| 阶段 | 工程 | 重点 |
|---|---|---|
| 基础 | `ProgrammingFundamentalsCourse/CSharpBasics` | C# 语法、控制流、集合、方法、面向对象、异常与 LINQ |
| 进阶 | `ProgrammingFundamentalsCourse/AdvancedTopics` | 泛型、LINQ、多态、异步与文件 I/O |
| NuGet | `ProgrammingFundamentalsCourse/NetworkDebugWorkbench` | NuGet `System.IO.Pipelines`、TCP 长度分帧、UDP、HEX 与本机回环 |
| Web | `ProgrammingFundamentalsCourse/AspNetStarter` | loopback 本机 REST API、JSON 校验、状态码与自测客户端 |
| 数据访问 | `ProgrammingFundamentalsCourse/SqliteDataAccess` | C# ADO.NET、SQLite 参数绑定、事务、结构版本和连接生命周期 |
| ORM 对照 | `ProgrammingFundamentalsCourse/OrmComparison` | EF Core 与 Dapper 的建表、参数绑定、事务、查询映射和结果对照 |
| 工业 Web | `ProgrammingFundamentalsCourse/IndustrialWebWorkbench` | ASP.NET Core loopback API、SQLite 持久化、确定性仿真设备与报警状态迁移 |
| 测试入门 | `ProgrammingFundamentalsCourse/UnitTestingBasics` | 纯规则拆分、AAA、Theory 边界表与异常断言 |
| 并发 | `ProgrammingFundamentalsCourse/ConcurrencyWorkshop` | `Task.WhenAll` 限流、`Channel` 聚合、异常收集与取消 |
| 迁移与恢复 | `ProgrammingFundamentalsCourse/EfCoreMigrationsLab` | 版本化迁移、备份恢复、乐观并发冲突 |
| 工业协议 | `ProgrammingFundamentalsCourse/ModbusTcpLoopback` | MBAP 帧解析、功能码 03、异常响应与超时 |
| 设计器驱动 | `ProgrammingFundamentalsCourse/CSharpDesignerWorkbench` | EplStudio 窗口设计器 JSON + 构建期生成 partial + C# code-behind |
| 桌面 | `ProgrammingFundamentalsCourse/IndustrialDesktop` | Windows-only C# WPF、数据绑定、异步模拟和可取消状态 |
| 综合实训 | `ProgrammingFundamentalsCourse/CapstoneWorkshop` | 配置分层、日志、SQLite 事务、调试和干净目录发布 |
| NuGet | `NuGetPackageDemo` | C# 中的第三方包、JSON 与依赖恢复 |
| P0 设计器 | `ProgrammingFundamentalsCourse/DesignerDataGridWorkbench` | DataGrid/ComboBox/CheckBox 与 ObservableCollection 筛选 |
| P0 设计器 | `ProgrammingFundamentalsCourse/DesignerMultiWindowWorkbench` | 3 个设计器窗体、构造参数传值、Closing 拦截 |
| P0 设计器 | `ProgrammingFundamentalsCourse/DesignerMvvmWorkbench` | 同一界面两种写法、Binding 与 ICommand |
| P0 设计器 | `ProgrammingFundamentalsCourse/DesignerTrendWorkbench` | Border 占位容器 + code-behind 注入 Polyline |
| P0 设计器 | `ProgrammingFundamentalsCourse/DesignerLocalizationWorkbench` | 文本字典、CultureInfo 与 UTC |
| P1 语言 | `ProgrammingFundamentalsCourse/DelegatesAndEventsLab` | Func/Action 多播、自定义 event、路由事件 Handled |
| P1 语言 | `ProgrammingFundamentalsCourse/ModernCSharpSyntaxLab` | record、模式匹配、yield、Span、可空类型 |
| P1 语言 | `ProgrammingFundamentalsCourse/AsyncPitfallsLab` | ConfigureAwait、IAsyncEnumerable、ValueTask、超时 |
| P1 语言 | `ProgrammingFundamentalsCourse/MemoryAndDisposalLab` | IDisposable、值/引用复制、stackalloc、装箱 |
| P1 语言 | `ProgrammingFundamentalsCourse/ReflectionAndAttributesLab` | 自定义特性校验、Assembly.GetTypes 扫描 |
| P1 语言 | `ProgrammingFundamentalsCourse/DesignPatternsLab` | 策略/工厂/仓储/装饰器与 SOLID |
| P2 工程 | `ProgrammingFundamentalsCourse/TestingAdvancedLab` | Fake/Stub/Mock、依赖注入、失败路径 |
| P2 工程 | `ProgrammingFundamentalsCourse/DiagnosticsAndPerformanceLab` | 结构化日志、脱敏、Stopwatch 与分配测量 |
| P2 工程 | `ProgrammingFundamentalsCourse/SecurityByDesignLab` | 参数化 SQL、路径遍历、PBKDF2、凭据脱敏 |
| P2 工程 | `ProgrammingFundamentalsCourse/PackagingAndCiLab` | 清单校验器、发布选项与门禁顺序 |
| P3 扩展 | `ProgrammingFundamentalsCourse/EplToCSharpTranslationLab` | 16 项逐条翻译与能力边界 |
| P3 扩展 | `ProgrammingFundamentalsCourse/SignalRRealtimeWorkbench` | Channel 广播扇出，对应 SignalR 概念 |
| P3 扩展 | `ProgrammingFundamentalsCourse/CsvXmlSerializationLab` | CSV 转义、XDocument 与 UTF-8 BOM |
| P3 扩展 | `ProgrammingFundamentalsCourse/GlobalizationLab` | 数字/日期/排序的区域差异与固定偏移 |
| P3 扩展 | `ProgrammingFundamentalsCourse/LocalizationCourse` | 多语言六节：资源文件/语言服务/在线翻译/打包/排查/优化 |

`EplNuGetPackageDemo` 是 EPL 调用 NuGet API 的案例，不属于 C# 工程。其余 EPL 案例仍可用于学习 .NET 组件调用，但不应标成 C# 原生语法教程。

### I. EPL 语言与能力实训（新增）

这一组补齐 `docs/语言规范.md` 里**已实现但原先没有专门教学案例**的 EPL 能力，并紧贴当前版本新增的「属性全部可用代码控制」。全部案例从 IDE「文件 → 教学案例 → EPL 语言与能力实训」打开；控制台案例支持 `--all` / 课号自测，两个窗体案例演示设计器与运行时属性。

| 分组 | 案例 | 重点 |
|---|---|---|
| P0 当前能力 | `EplDesignerPropertyWorkbench` | `设置窗体属性 / 取窗体属性` 与属性面板一一对应；设计期预览 + 代码读写、恢复 |
| P0 语法 | `EplSyntaxLessons` | 8 课分课：`假如` / `执行…循环` / `C循环` / `遍历` / 位运算 / 复合赋值 / `is as ?.` / 可空值类型 |
| P1 类型 | `EplOopTypesLab` | 结构体值复制、枚举、接口多态、自动属性、索引器边界、能力边界 |
| P1 异常 | `EplExceptionHandlingLab` | typed catch 白名单、捕获顺序、`最后`、除零保护、日志定位 |
| P1 并发 | `EplThreadingLab` | `创建线程 / 启动 / 等待 / 休眠 / 让出`、Timer 组件与 UI 阻塞边界 |
| P1 文本 | `EplRegexLab` | `正则.匹配 / 查找 / 替换 / 分割`、脱敏与回溯边界 |
| P2 报表 | `EplReportPrintLab` | `分页报表文本 / 导出报表打印预览 / 导出报表CSV`、拒绝覆盖与 CSV 转义 |
| P2 互操作 | `EplUnsafeInteropLab` | `sizeof / typeof / API调用 / 整数* / 固定`，ABI 与 unsafe 安全边界 |
| P2 窗体 | `EplWindowRuntimeLab` | 托盘先行顺序、无边框+拖动、快捷键、记住状态、统一属性接口 |
| P3 质量 | `EplCaseSelfTestLab` | 给案例补 `[通过]` 断言与 `--self-test`，对应生产化路线图阶段 0 |
| P3 对照 | `EplCapabilityBoundaryLab` | EPL 侧 16 条能力对照，明确哪些必须切 C# |
| P3 排错 | `EplCompileErrorClinic` | 6 个真实修复过的错误：`CS1061` / 按钮无反应 / double 坐标 / `CS0501` / `CS0246` / `CS8632` |

**不重复的方向**：工业看板、网络协议、文件管理、数据库题材已有 40+ 案例，本组不再堆同类题材；也不试图用 EPL 硬写 LINQ / Lambda / 泛型定义 / `async-await` / 多维数组 / 自定义构造函数 / 运算符重载（规范明确不支持，应走 C# 路径）。

### J. EPL 多窗口综合实训（推荐入口）

原先同类案例分散在 A–G 与 I 各组，很多是**单窗体、题材重复、各自只覆盖一半能力**。本组新建 7 个多窗口综合工作台，把 **68 个案例**按主题整合到同一工程的不同子窗口，用一个总览窗体导航，并把原先标注「未实现 / 后续阶段」的缺口补齐。全部从 IDE「文件 → 教学案例 → EPL 多窗口综合实训」打开。

| 工作台 | 窗体数 | 整合的重复题材 | 补齐的缺口 |
|---|---|---|---|
| `EplNetworkSuiteWorkbench` | 6 | TCP/UDP 分帧、可靠性退避、WebSocket 三条、HTTP 代理与续传、FTP/邮件（9 个） | 粘包分帧、长连接订阅/重连/心跳、服务端广播、续传三分支判定 |
| `EplProtocolSuiteWorkbench` | 6 | 串口、Modbus、MQTT、OPC UA、FINS、EtherNet/IP、CAN、设备参数（9 个） | FINS 字符串 LEN+DATA、批量历史表、性能统计；Modbus 帧字段与校验流程 |
| `EplDataSuiteWorkbench` | 6 | CSV、只读表、SQLite 台账、选型、远程连接、管理后台（6 个） | 参数化 CRUD/事务/分页计划、选型对照、远程连接检查清单 |
| `EplIndustrialBusinessSuiteWorkbench` | 6 | OEE/Andon、SPC、能耗、趋势、追溯、报警、工单、巡检、MES 多窗体（13 个） | OEE 三率、SPC 控制限、能耗占比、滑动窗口回放、批次追溯事件链 |
| `EplWindowUiSuiteWorkbench` | 6 | 布局容器、输入校验、向导/键盘/跳转、关闭确认、命令菜单、配置面板、托盘（11 个） | 布局数值计算、向导状态机、统一属性 API 读写恢复、配置持久化 |
| `EplMediaGameSuiteWorkbench` | 5 | 图像浏览、多媒体标注、OpenCV 质检、4 个游戏化案例（8 个） | 缩放比例、ROI 归一化、网格碰撞、确定性计分与生态仿真 |
| `EplCapabilitySuiteWorkbench` | 7 | 第 16 阶段 12 个 EPL 能力实训案例 | 八课语法选择器、类型对照、诊断、真实报表 API、属性读写、边界排错 |

**归并方式**：原案例目录**一律保留**，作为单知识点速查版，并在各自 README 顶部标注「已并入综合工作台」；工作台是整合实训版，不覆盖你在设计器里调过的 `forms/*.json`。原控制台能力案例（如 `EplSyntaxLessons`）继续保留 `--all` 脚本化自测，工作台提供可交互的窗口版本，两者互补。

**多窗口工程约定**：`project.json` 列出 `FormNames` 与 `MainFormName`；所有 `forms/*.e` 合并成同一个 EPL 程序，因此**控件名与子程序名必须全局唯一**（工作台用纯中文前缀区分）；`引用 main;` 引入静态变量，`<窗体名>.窗口打开;` 打开子窗口，`MainForm.窗口打开;` 返回总览。字符串变量请显式声明为 `文本` / `字符串`；本轮已修复 `Length` 被误判为窗体控件属性的问题（见 `K` 章节），未声明类型的 `变量` 仍会走控件属性校验。

全部工作台离线运行：不访问公网、不连接真实设备、不写用户目录。7 个工程均通过真实编译宿主构建（0 错误 0 警告），并由 `EplMultiWindowSuiteTests` 与 `verification-temp/verify_epl_suites.py` 纳入回归门禁。

## K. EPL 字符串能力实训

对照 C# 常用字符串操作清单，本轮把 EPL 的**字符串语言能力**补齐，并配两个教学案例。完整逐项对照表见 [`EplStringSuiteWorkbench/README.md`](EplStringSuiteWorkbench/README.md)。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplStringSuiteWorkbench` | 多窗口（7 窗体） | 总览 + 6 个子窗口：取值与查找、提取与拆分、整理与对齐、插值与格式化、拼接与比较、编码与空值。每窗口「输入 → 校验 → 处理 → 输出 → 边界说明」 |
| `EplStringLessons` | 控制台（10 课） | `--all` / 课号 + `[通过]` 断言，52 条自测，可脚本化回归 |

**本轮新增 / 修复**：

- 词法层：`$""` 插值、`@""` 逐字、`"""..."""` 原始、`$@""` 组合、`??` 空合并。
- 转译层：`LastIndexOf` / `Split` / `PadLeft` / `PadRight` / `Insert` / `Remove` / `CompareTo` / `Equals` / `Normalize` 等实例方法（含中文别名与参数个数校验）；`文本.判空` / `判空白` / `格式化` / `拼接` / `连接` / `比较` / `相等` / `空文本`；`编码.UTF8.取字节` / `取文本` / `取字节数`；`ToString("F2")` 与 `ToString("yyyy-MM-dd HH:mm:ss")`。
- 真实 bug 修复：规范声明 `字符串` 是 `string` 别名，但转译器只收集 `文本`/`string`，导致 `字符串` 变量的 `Trim()` / `Length` 报 `EPL3001`；数组/集合/字符串变量的 `Length` / `LongLength` / `Count` 也不再被误判为窗体控件属性。

**三个重点**：`$""` 用于插入变量；`ToString()` 控制时间和数字格式；`TryParse()` 比 `Parse()` 更安全。

**边界**：`Trim` 系只去空白字符；插值转译为等价拼接；原始字符串按逐字语义生成、不实现缩进裁剪；强类型 `文本` 变量保证非 null，`??` 需配合 `文本?` / `变量`。仍不支持 LINQ / Lambda / 泛型定义 / `async-await`，应切 C# 路径。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程实跑 `--all` 全部 `[通过]`；由 `EplStringCapabilityTests` 与 `verification-temp/verify_epl_strings.py` 纳入回归。

## L. EPL 时间与日期能力实训

对照 C# 常用 DateTime / TimeSpan / DateTimeOffset 清单，本轮把 EPL 的**时间语言能力**补齐，并配两个教学案例。完整逐项对照表见 [`EplDateTimeSuiteWorkbench/README.md`](EplDateTimeSuiteWorkbench/README.md)。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplDateTimeSuiteWorkbench` | 多窗口（7 窗体） | 总览 + 6 个子窗口：当前时间与属性、增加时间、时间差与间隔、格式化显示、解析转换、时区与偏移。每窗口「输入 → 校验 → 处理 → 输出 → 边界说明」 |
| `EplDateTimeLessons` | 控制台（10 课） | `--all` / 课号 + `[通过]` 断言，50 条自测，可脚本化回归 |

**本轮新增**：

- 类型别名：`时间间隔` / `TimeSpan`、`带时区时间` / `时区时间` / `DateTimeOffset`，并把 `时间` 作为 `日期时间` 别名。
- 静态属性：`日期时间.当前 / UTC / 今天 / 最小值 / 最大值`、`带时区时间.当前 / UTC`、`时间间隔.零 / 每天刻度`。
- 实例属性：年 / 月 / 日 / 时 / 分 / 秒 / 毫秒 / 星期 / 年内第几天 / 日期部分 / 当天时间 / 刻度 / 时间种类 / 总天数 / 总小时数 / 总分钟数 / 总秒数 / 总毫秒数 / 时区偏移 / UTC时间 / 本地时间 / 无时区时间。
- 实例方法：`加年 / 加月 / 加天 / 加小时 / 加分 / 加秒 / 加毫秒 / 时间差 / 加上 / 取反 / 绝对值 / 转本地时间 / 转UTC时间 / 转文本`，均带中文别名与参数个数校验。
- 静态方法：`日期时间.按格式解析`（TryParseExact）、`时间间隔.由天数/小时数/分钟数/秒数/毫秒数/刻度创建`、`解析 / 安全解析`，以及 `是否闰年 / 月天数 / 比较`。
- 修复：时间值类型变量的成员访问原本会走窗体控件属性分支报 `EPL3001`，现由类型集合放行并映射到 C# 成员名。

**记忆重点**：`Add` 增加时间、`Subtract` 计算时间差、`ToString` 控制显示格式、`TryParse` 比 `Parse` 更安全、`TimeSpan` 表示间隔。

**边界**：方法调用后不能直接链式取属性；`MMMM`/`dddd` 输出随区域设置变化；`DateTime.Now` 每次读取都可能变化；全部离线运行，只取本机时钟。仍不支持 LINQ / Lambda / 泛型定义 / `async-await`，应切 C# 路径。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程实跑 `--all` 50 条 `[通过]`；由 `EplDateTimeCapabilityTests` 与 `verification-temp/verify_epl_datetime.py` 纳入回归。

## M. EPL 数值、数学与集合能力实训

对照《ELP完善计划书》整套基础清单中**属于 EPL 语言子集**的部分，本轮把数值、数学、数组与集合能力补齐，并配两个教学案例。完整逐项对照表见 [`EplBasicsSuiteWorkbench/README.md`](EplBasicsSuiteWorkbench/README.md)，33 个主题块的处置决策见 [`../docs/ELP完善计划书.md`](../docs/ELP完善计划书.md)。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplBasicsSuiteWorkbench` | 多窗口（7 窗体） | 总览 + 6 个子窗口：数值与数学、转换与格式化、数组工具、列表操作、字典与集合、队列与边界。每窗口「输入 → 校验 → 处理 → 输出 → 边界说明」 |
| `EplBasicsLessons` | 控制台（10 课） | `--all` / 课号 + `[通过]` 断言，57 条自测，可脚本化回归 |

**本轮新增**：

- 数学：`数学.四舍五入/向下取整/向上取整/绝对值/取较大值/取较小值/平方根/幂运算/截尾/取符号`，常量 `数学.圆周率` / `数学.自然常数`，含 C# 原名与参数个数校验。
- 转换：`转换.转整数/转小数/转文本/转布尔/转长整数/…` 中文别名，复用 `Convert` 路径并保留 2 参数进制重载。
- 数组：`数组.排序/反转/查找位置/存在/清空`，对应 `Array.Sort/Reverse/IndexOf/Clear`。
- 集合类型：新增 `队列<>` / `堆栈<>` / `排序集合<>` / `排序列表<>`；`字典<>` / `集合<>` 一并纳入集合变量识别。
- 集合方法：`添加/批量添加/移除/按位置移除/清空/包含/查找位置/排序/反转/数量` 等中文别名，C# 原名仍原样透传。
- 修复：`IndexArgument` 让文本字面量与文本变量作字典键时不再被强制 `Convert.ToInt32`。

**记忆重点**：`数学.*` 控制数值计算，`转换.*` 负责类型转换，`TryParse()` 比 `Parse()` 更安全；集合是"使用现成泛型"而不是"定义泛型"。

**边界**：`数组.排序/反转/清空` 是 void 静态方法，必须写成独立语句；EPL 不支持 Lambda/Predicate，`Array.Find/Exists(谓词)` 与 LINQ 走 C# 路径（这里提供按值版本 `查找位置/存在`）；`数量` 是属性不是方法；`转换.转文本(值, 16)` 得到小写 `ff`；EF Core、ASP.NET Core、DI、JWT、Docker、Git 等不是 EPL 语言能力。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程实跑 `--all` 57 条 `[通过]`；由 `EplBasicsCapabilityTests` 与 `verification-temp/verify_epl_basics.py` 纳入回归。

## N. EPL 窗口流与传值实训

对照《ELP完善计划书》第 21 阶段的 WPF 窗口清单五节（窗口生命周期 / 窗口传值 / 弹窗消息框 / 资源与样式 / 数据绑定进阶），本轮补齐消息框中文封装与枚举直通，并配两个教学案例。能力对照见 [`EplWindowFlowSuiteWorkbench/README.md`](EplWindowFlowSuiteWorkbench/README.md)。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplWindowFlowSuiteWorkbench` | 多窗口（7 窗体） | 总览 + 6 个子窗口：打开关闭、父传子、子回传、消息框、自定义弹窗、绑定样式；总览窗带“回传记录区” |
| `EplWindowFlowLessons` | 控制台（10 课） | 生命周期 / Show 与 ShowDialog / 传值方向 / DialogResult / 消息框对照 / 弹窗规范 / 窗口复用 / 绑定样式，`--all` 自测 18 条 `[通过]` |

**本轮新增（语言能力）**：

- 消息框封装：`弹出询问` / `弹出确认`（返回逻辑，是/否、确定/取消）与 `弹出警告` / `弹出错误` / `弹出提示`；均支持可选自定义标题，仅窗口程序可用。
- 枚举直通：`MessageBoxButton` / `MessageBoxImage` / `MessageBoxResult` 可直接书写（含中文别名 `消息框按钮` / `消息框图标` / `消息框结果`，成员同样支持中文别名），不再被误判为窗体组件（此前报 `EPL3001`）。
- `MessageBox.Show(...)` 静态调用直通（1～4 参），与 `信息框` 等价。

**窗口流要点**：父传子 = 全局静态变量（先赋值后打开）；子回父 = `引用 父窗代码页;` 后直接调用父窗子程序；ShowDialog/DialogResult = 打开子窗 + 全局结果变量 + 返回；运行时样式 = `设置窗体属性` / `设置窗体背景色` / `设置窗体透明度` 与 `组件.属性 = 值`；控件间绑定 = forms JSON 的 `BindingSource`（OneWay / TwoWay）。

**边界**：Messenger、MVVM、NavigationService、Frame、ResourceDictionary、Style、Trigger、ControlTemplate、DataTemplate、Converter、Storyboard、VisualState、INotifyPropertyChanged、ObservableCollection、CollectionViewSource、校验接口、ICommand/RelayCommand、MultiBinding 归入 C# 专属生态。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程实跑 `--all` 18 条 `[通过]`；由 `EplWindowFlowCapabilityTests` 与 `verification-temp/verify_epl_windowflow.py` 纳入回归。

## O. EPL 选择与输入控件实训

对照《ELP完善计划书》第 22 阶段。盘点发现此前所有工作台只用到 Label / TextBlock / TextBox / MultilineTextBox / Button —— 下拉框、勾选框、单选按钮、列表、滑条、进度条、日期控件七种控件在语言层早已支持（`组件.选择索引` / `组件.选择项` / `组件.选中` / `组件.值` / `组件.文本`、`SelectionChangedHandler` / `ClickHandler` / `CustomEventName=ValueChanged`），却从未有教学案例。本轮补齐。能力对照见 [`EplControlsSuiteWorkbench/README.md`](EplControlsSuiteWorkbench/README.md)。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplControlsSuiteWorkbench` | 多窗口（7 窗体） | 总览 + 6 个子窗口：下拉框、勾选单选、列表、滑条进度、日期选择、综合登记表单；总览窗带“回传记录区” |
| `EplControlsLessons` | 控制台（8 课） | 下拉框模型 / 勾选与单选 / 值联动 / 日期区间 / 列表选择 / 必填校验 / 表单回传 / 总自测，`--all` 自测 19 条 `[通过]` |

**控件读写要点**（全为既有语言能力，本轮固化为教学与规范）：

- ComboBox / ListBox：`组件.选择索引`（-1 空选）、`组件.选择项`、`控件文本()` 对下拉框返回选中项；`设置控件属性(名称, "ItemsSource", 集合)` 动态填充。
- CheckBox / RadioButton：`组件.选中` 布尔读写；EPL 里勾选变化用 `ClickHandler`（勾选与取消都触发 Click），`ChangedHandler` 仅供 FileWatcher 文件监视（CheckBox 上会报“不支持文件变化事件”）。
- Slider / ProgressBar / ScrollBar：`组件.值` 读写（自动按 Minimum/Maximum 约束）；`CustomEventName=ValueChanged` 做实时联动。
- DatePicker：设计器 `Text` 写初始日期（`yyyy-MM-dd` 最稳）；`组件.文本` 读取，配合 `日期时间.解析` 与 `时间间隔.总天数` 计算区间；`SelectionChangedHandler` 自动映射 `SelectedDateChanged`。

**边界**：SelectedItems 逐项遍历、ListBox 运行期增删项、ThreeState、DropDownOpened/Closed、BlackoutDates、Thumb/TickBar 归 C# 专属。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程实跑 `--all` 19 条 `[通过]`；由 `EplControlsCapabilityTests` 纳入回归。

## R. EPL 多语言与本地化能力实训

按《多语言》六节大纲（资源文件 / 语言切换服务 / 在线翻译 / 发布打包 / 故障排查 / 优化方案）落地的 EPL 语言版案例，完全离线；C# 版见 `ProgrammingFundamentalsCourse/LocalizationCourse`。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplLocalizationSuiteWorkbench` | 多窗口（4 窗体） | 总览 + 资源与回退 / 格式与占位符 / 发布校验与优化 3 个子窗；共享 `取译文` 与 `总当前子窗` |
| `EplLocalizationLessons` | 控制台（8 课） | 资源回退、占位符、语言切换、区域格式边界、术语库、发布校验、故障排查、优化方案；`--all` 一条命令自检 |

**EPL 边界**：可模拟资源字典、回退链、`文本.格式化`、术语库与发布校验；**没有设置 `CurrentCulture` 的内置命令**，运行时切区域请用 C# 版。`文本` 类型不放行实例 `Replace`，且方法调用后不能链式再调方法（先存中间变量）。

两个案例均经真实编译宿主构建（0 错误 0 警告），控制台课程 `--all` 全部 `[通过]`；由 `EplLocalizationSampleTests` 纳入回归。

## S. 工程实战三案例（阶段 28–30）

C# 版：`UpdateAndVersioningLab` / `MachineVisionLab` / `DesktopInteractionLab`；EPL 版：`EplUpdateLessons` / `EplVisionLessons` / `EplDesktopInteractionLessons`，均为 6 课控制台、纯离线规则层。三个主题的 EPL 界面版已由阶段 33–35 交付（见 `P. EPL 界面化补齐工作台`）。

## T. 分层架构模板（阶段 32）

`ProgrammingFundamentalsCourse/ArchitectureLayersLab`：View / ViewModel / Core / Infrastructure 四层，依赖单向、Core 零依赖、`IDeviceService` 接口注入离线模拟。

## P. EPL 界面化补齐工作台（新增）

阶段 33 起，控制台-only 的教学主题按「界面优先」原则补齐多窗口工作台；本节登记已交付的工作台。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplUpdateSuiteWorkbench` | 多窗口（6 窗体） | 总览 + 版本比较 / 检查更新 / 哈希校验 / 备份回滚 / 发布清单；共享规则集中在 `main.e`，全部离线 |
| `EplVisionSuiteWorkbench` | 多窗口（6 窗体） | 总览 + 触发配置 / 帧预览 / 结果判定 / 阈值与重试 / 硬件边界；离线模拟帧，不碰真实相机 |
| `EplDesktopInteractionSuiteWorkbench` | 多窗口（6 窗体） | 总览 + 文件选择 / 拖拽模拟 / 剪贴板 / 开机自启 / 单实例与通知；不可用 API 用模拟 + 边界说明 |
| `EplUpdateLessons` | 控制台（6 课） | 保留为 `--all` 回归；界面版见 `EplUpdateSuiteWorkbench` |
| `EplVisionLessons` | 控制台（6 课） | 保留为 `--all` 回归；界面版见 `EplVisionSuiteWorkbench` |
| `EplDesktopInteractionLessons` | 控制台（6 课） | 保留为 `--all` 回归；界面版见 `EplDesktopInteractionSuiteWorkbench` |

**能力要点**：版本合法性与逐段比较（预发布低于正式版）、清单 `版本\|哈希\|包名\|入口` 解析、`SHA256文本` 哈希比对、回滚只允许更低版本、发布清单完整性。**边界**：不联网、不写文件、不替换真实程序；清单格式为教学定义。

**验证**：真实编译宿主 0 错误 0 警告；`EplUpdateSuiteTests` 锁定窗体 / 控件 / 事件 / 菜单 / 版本；控制台 `EplUpdateLessons --all` 保持回归。

## Q. EPL 语言能力工作台（新增）

阶段 36–43 把控制台 Lab / 文本窗升级为可输入、可计算的独立工作台；原控制台案例保留为速查 / 回归。

| 案例 | 形态 | 内容 |
|---|---|---|
| `EplSyntaxSuiteWorkbench` | 8 窗体 | 变量 / 运算符 / 条件 / 循环 / 方法递归 / 数组集合 / 综合练习 |
| `EplOopSuiteWorkbench` | 6 窗体 | 类、结构体、枚举、接口、属性与索引器 |
| `EplDiagnosticsSuiteWorkbench` | 6 窗体 | 异常分类、捕获 / 最后、线程、定时器、正则 |
| `EplReportSuiteWorkbench` | 5 窗体 | 分页文本、HTML 预览、CSV、打印预览 |
| `EplBoundarySuiteWorkbench` | 5 窗体 | 能力对照、常见坑、编译错误门诊、自测范式 |
| `EplCollectionAdvancedSuiteWorkbench` | 5 窗体 | 自定义排序、字典 / TryGetValue、去重统计、删除边界 |
| `EplUnsafeInteropWorkbench` | 4 窗体 | sizeof / typeof、API 调用、指针与固定边界 |
| `EplBasicsSuiteWorkbench`（扩展） | 8 窗体 | 新增 `格式化进阶Lab`：十进制金额、格式串、四种舍入 |
| 8 个控制台 Lab | 控制台 | `EplOopTypesLab` / `EplExceptionHandlingLab` / `EplThreadingLab` / `EplRegexLab` / `EplReportPrintLab` / `EplUnsafeInteropLab` / `EplCapabilityBoundaryLab` / `EplCompileErrorClinic` 保留为速查；界面版见上表对应工作台 |

**边界**：全部离线；模拟数据明确标注；真实设备 / 网络 / 文件写入不进入这些工作台。

**验证**：各工作台真实编译宿主 0 错误 0 警告；`EplWorkbenchStageTests` 与各 `verification-temp/verify_epl_*.py` 纳入回归。

## 统一完善标准

每个案例逐步补齐：明确学习目标和先修条件；提供可复现的操作步骤、输入样例与预期结果；说明实现入口和关键知识点；注明离线/联网、权限、凭据和生产环境边界；为核心行为添加不依赖公网或真实设备的自动化验证。重写或移动目录前先检查样例版本升级和用户本地副本兼容性。
