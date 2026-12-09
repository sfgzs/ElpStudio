# EPL 完善计划书（界面优先版）

> **来源**：附件《ELP完善计划书.txt》——1684 行「C# 整套基础知识点清单」；后续补充 312 行 WPF 窗口清单、3504 行完整课程大纲。原件归档在 `verification-temp/plan/`。
> **名词**：附件标题写作 ELP，本软件中文编程语言的正式名称为 **EPL**；文件名沿用 `ELP完善计划书.md`，正文统一用 EPL。
> **建立日期**：2026-12-06　|　**当前版本**：v4.6（工业界面看板化 + 控件属性代码驱动，2026-12-07）
> **v4.6 目标**：扩展 EPL 控件属性白名单（布局/外观/范围/只读/可见性/边框/数据源），并把工业案例（`EplIndustrialBusinessSuiteWorkbench` 6 窗 + 14 个工业单窗案例）重设计为数据看板，界面状态由 EPL 代码驱动。
> **本版改动**（v4 相对 v3）：
> 1. **范围收敛为 EPL 单语言**：C# 只作能力边界参照，不排期、不交付、不新增。
> 2. **交付形态改为界面优先**：新增教学能力一律先交付多窗口工作台；控制台只保留为 `--all` 回归与测试基建。
> 3. **新增「二、资产盘点」**：逐项列出 98 个 EPL 工程的形态、覆盖与缺口，不再用“大概已覆盖”描述。
> 4. **路线图重排为三波 12 个阶段（33–44）**：全部以工作台为交付物；控制台-only 的更新 / 视觉 / 桌面交互三门课排在最前。
> 5. **v3 原文归档**：`docs/archive/ELP完善计划书-v3.md`（阶段 0–32 的全部历史记录、验证数据与踩坑原文）。
> **v4.1 补充**：视觉 / 布局 / 命名规范；P1、P2 的窗级规格与验收 marker；每阶段交付物与断言矩阵；菜单 / 文档登记规范；版本断言同步清单；README 模板；验收命令速查；开放问题；阶段 33 就绪包；历史阶段编号索引（附 E，兼容旧引用与测试）。
> **v4.2 更新**：阶段 33 已交付——`EplUpdateSuiteWorkbench`（6 窗）、`EplUpdateSuiteTests`、课程版本 `1.7.0`；本文件勾选与验证记录同步。
> **v4.3 更新**：阶段 34–43 批量交付——9 个新工作台 + `EplBasicsSuiteWorkbench` 格式化进阶扩展；课程版本统一 `1.8.0`；菜单 A/B 两组、README P/Q、`EplWorkbenchStageTests` 与各 `verify_epl_*.py` 同步；阶段 44 因沙箱限制登记为环境阻塞。
> **v4.3 收尾补充**：8 个控制台 Lab README 补「界面版见」指针；菜单控制台项统一标注（分课课程「N 课 · 控制台回归」、Lab「控制台 · 速查」）；5 个同版本用户副本定点修补 README（备份于 `verification-temp/backup_user_readme_pointers/`）；`EplBasicsSuiteWorkbench` 内置升 1.1.0，用户旧副本下次打开自动获得新副本。
> **v4.4 更新**（2026-12-07）：阶段 44 部分完成——修复 `GetProcessSnapshot` 混入空闲伪进程（PID 0）的真实缺陷（`ProcessDiagnosticsTests` 5/5）；15 项 HttpListener 网络用例经三路探针证实为沙箱阻断 dotnet 子进程 http.sys 所致（复现工程 `verification-temp/probe-listener/`），最终验收需非沙箱会话。
> **v4.4 收尾**：菜单控制台入口全部统一标注（补齐「元案例 / 工具 / 入门」三类）；`samples/README` 学习顺序新增 P/Q 推荐入口并把语法学习入口指向 `EplSyntaxSuiteWorkbench`；§3.2/§3.3 文档登记口径对齐批量小节实际。
> **v4.4 终版**：阶段 44 代码项全部落地——确认 6 个网络测试类已全部使用临时端口；统一加 `[Collection("network-loopback")]`（默认并行下也串行）；串行 / 并行全量在本会话结果一致（1011/1026），唯一待办为非沙箱终验。
> **v4.5 热修**（2026-12-07）：修复「教学案例大量打不开」——根因是从受限环境（沙箱）启动 EplStudio 时文档目录不可写，安装目录创建被拒。`LearningSampleStore` 增加可写位置回退链（文档 → 本地应用数据 → 应用目录 `UserSamples`）、残留 `.installing-*` 清理、损坏目录移开、移动重试，且清理失败不再掩盖原始异常；`MainWindow` 记录回退位置。教学案例菜单重排为 19 个分组（143 个 Tag 全部保留、去重 2 项），控制台速查独立成组。新增 3 项 `LearningSampleStoreTests`。
> **v4.6 工业看板化**（2026-12-07）：EPL 控件属性白名单扩展 19 项（宽高/透明度/字号/字重/最小最大/只读/可见性/背景前景/边框颜色粗细/数据源/填充描边线宽线型），`NormalizeControlProperty` 增加中文别名，`ValidateVisualControlMember` 按控件类型放行；`ControlPropertyWhitelistTests` 4/4。工业案例按 `verification-temp/dashboard_style_guide.md` 统一改造为看板（KPI 卡 / 状态灯 / 进度条 / 趋势图 / 记录表），属性由 EPL 代码驱动；16 个案例逐项真实构建验收。
> **用法**：每轮开工前先读「三、界面化总路线图」与「四、工作台设计规格」；完成一步在「七、执行清单」勾选，并到「八、验证记录」登记；全部收尾后重写「八、验证记录」与「九、风险与边界」。

---

## 一、定位与总原则

### 1.1 只做 EPL

- 本计划书服务对象是 **EPL 中文编程语言**及其教学案例、工作台。C# 案例只用于对照「EPL 不实现、应切到 C# 的能力」，**不排期、不新增、不修改**。
- 判断一项工作是否属于本计划：**能否用 EPL 语言 + EPL 窗体控件表达**。能 → 做工作台；不能 → 写进能力边界，指向既有 C# 路径，不做。
- 附件中 LINQ、泛型定义、`async-await`、EF Core、ASP.NET Core、DI、JWT、Swagger、xUnit、Docker、Git、MVVM 等属于 C# 专属，保持既有边界（见「附 A」与 `docs/语言规范.md` 第 7 节），**不再列为待办**。

### 1.2 界面优先（本计划的核心约束）

交付形态按优先级排列：

| 优先级 | 形态 | 适用 | 验收口径 |
|---|---|---|---|
| 1 | **多窗口工作台** | 所有新增教学能力 | 总览 + ≥4 子窗；每子窗五段式；真实控件联动 |
| 2 | **IDE 内置界面** | 发布、诊断包、语言切换等主程序能力 | 菜单 / 对话框 / 状态栏，真实可用 |
| 3 | **控制台回归** | 与工作台配套的 `--all` 自测 | 可脚本化、无 `[失败]` |
| 4 | **测试基建** | 端口 / 串行 / CI 稳定性 | 脚本、runsettings、测试代码 |

**硬口径**（“算界面交付”的最低要求）：

1. 工程为 `OutputType=window`，`FormNames` 列出 ≥5 个窗体：1 个总览 + ≥4 个子窗；子窗用 `窗体名.窗口打开;` 跳转，`MainForm.窗口打开;` 返回总览。
2. 每个子窗符合「输入 → 校验 → 处理 → 输出 → 边界说明」五段式：
   - 输入：≥1 个可输入控件（TextBox / ComboBox / CheckBox / RadioButton / ListBox / Slider / DatePicker 等）；
   - 校验：非法输入有明确提示与状态色，不静默通过；
   - 处理：按钮或选择变化触发真实计算 / 规则判定；
   - 输出：MultilineTextBox / 状态 TextBlock / 计数 / ProgressBar / DataGrid 等可观察结果；
   - 边界说明：子窗内有「边界说明」按钮或说明区，明确离线、模拟与不支持项。
3. 用户点击、选择、输入后必须看到结果变化；纯静态说明文本、固定结果输出**不算**。
4. 代码页引用的每个控件名（`控件文本("X")` / `设置控件文本("X")`）必须存在于同名 `forms/X.json` 的 `Controls` 中（阶段 27.3 教训）。
5. 每个子窗的“合规”由专项测试锁定（窗体数、控件名、事件契约、README、菜单、版本）。

### 1.3 控制台保留的例外（只有这四类）

| 例外 | 判据 | 当前例子 |
|---|---|---|
| ① 工作台配套回归 | 同一主题已有工作台，控制台只保留 `--all` 断言 | `EplBasicsLessons`、`EplControlsLessons`、`EplDateTimeLessons`、`EplStringLessons`、`EplWindowFlowLessons`、`EplLocalizationLessons` |
| ② 测试基建 | 端口、串行、CI 门禁，本身不是教学内容 | `serial.runsettings`、网络回环测试 |
| ③ IDE 内置能力 | 主程序菜单 / 对话框，适合 IDE 而非教学案例 | 一键发布、诊断包、语言切换 |
| ④ 元案例与纯工具 | 教“怎么写自测”、EPL 调 NuGet 的示例 | `EplCaseSelfTestLab`、`EplNuGetPackageDemo` |

除以上四类，**新增纯控制台教学案例不再接受**；已有控制台案例按下表逐项补齐工作台，或明确降级为回归（见「二、2.3」「五、控制台保留边界」）。

### 1.4 不破坏既有成果

- 不改既有 `forms/*.json`（保护学员在设计器里调过的窗口尺寸）；新增能力用新工程或追加子窗。
- 修改内置案例必须递增版本，并检查用户文档副本 `Documents/EplStudio/Samples/<案例>`（阶段 27.4 教训：同版本复用旧副本，修复不会送达）。
- 不删除、不物理合并既有案例目录；「整合实训版 + 单知识点速查版」并存。
- 每个阶段完成后同步：源码、测试、菜单、`samples/README.md`、课程 README / 学习路线、计划书、部署目录 `bin/Debug/net8.0-windows/`。

### 1.5 能力四件套

每补一项能力 = **规则层（EPL 子程序）→ 工作台案例（README + 自测入口）→ 文档与菜单 → 专项测试**。缺一不算完成。

### 1.6 计划即活文档

每完成一步勾选「七、执行清单」；验证数据、踩坑、版本变更同步写回「八、验证记录」与「九、风险与边界」。

---

## 二、资产盘点（2026-12-06）

### 2.1 总量

| 类别 | 数量 | 说明 |
|---|---|---|
| EPL 工程（`samples/*/project.json`，`Language=epl`） | **108** | 87 个界面工程 + 21 个控制台工程 |
| 多窗口工作台（`*SuiteWorkbench`） | **23** | 共 **139** 个子窗体 |
| 单窗体 / 少窗界面案例 | **64** | 主题演示、工业仿真、工具面板等 |
| 控制台分课课程 | **10** | 10 门均有工作台；控制台保留为回归 / 速查 |
| 控制台 Lab / 工具 | **11** | 9 个已升级为工作台；2 个保留（元案例 / 工具） |
| 全量回归基线 | **1033 项** | 阶段 33–43 后总数；本机沙箱 1018 通过、15 项网络回环环境性失败（见 8.2） |

> 统计口径：只统计 `samples/<目录>/project.json` 且 `Language=epl` 的工程；`ProgrammingFundamentalsCourse` 内的 C# 子工程不计入。

### 2.2 已界面化：23 个多窗口工作台（139 子窗）

| 工作台 | 子窗 | 覆盖主题 | 形态判定 |
|---|---|---|---|
| `EplBasicsSuiteWorkbench` | 8 | 数值 / 数学、转换 / 格式化、数组、列表、字典 / 集合、队列 / 边界、格式化进阶 | 交互为主（阶段 42 扩展） |
| `EplControlsSuiteWorkbench` | 7 | 下拉框、勾选 / 单选、列表、滑条 / 进度、日期、综合表单 | 交互为主 |
| `EplDateTimeSuiteWorkbench` | 7 | 当前时间、加减、间隔、格式、解析、时区 | 交互为主 |
| `EplStringSuiteWorkbench` | 7 | 取值 / 查找、拆分、整理、插值 / 格式化、拼接 / 比较、编码 / 空值 | 交互为主 |
| `EplWindowFlowSuiteWorkbench` | 7 | 打开 / 关闭、父传子、子回传、消息框、自定义弹窗、绑定 | 交互为主 |
| `EplLocalizationSuiteWorkbench` | 4 | 资源 / 回退、格式 / 占位符、发布校验、优化 | 交互为主 |
| `EplCapabilitySuiteWorkbench` | 7 | 语法、类型、诊断、报表、属性、边界 | **文本窗（待升级）** |
| `EplNetworkSuiteWorkbench` | 6 | TCP / UDP 帧、重试、WebSocket、HTTP 代理 / 续传、FTP / 邮件 | 交互为主 |
| `EplProtocolSuiteWorkbench` | 6 | 串口 / Modbus / CRC、MQTT、OPC UA / FINS、EtherNet/IP / CAN、参数比对 | 交互为主 |
| `EplDataSuiteWorkbench` | 6 | CSV、SQLite 只读、CRUD / 事务 / 分页、选型、远程检查 | 交互为主 |
| `EplIndustrialBusinessSuiteWorkbench` | 6 | OEE / Andon、SPC / 工单、能耗、趋势、追溯 / 报警 / 巡检 | 交互为主 |
| `EplWindowUiSuiteWorkbench` | 6 | 布局、输入校验、导航、生命周期、命令 / 配置 | 交互为主 |
| `EplMediaGameSuiteWorkbench` | 5 | 图像 / ROI、2D 游戏、答题计分、温室仿真 | 交互为主 |
| `EplUpdateSuiteWorkbench` | 6 | 版本比较、检查更新、哈希校验、备份回滚、发布清单 | 交互为主（阶段 33 新增） |
| `EplVisionSuiteWorkbench` | 6 | 触发生成、模拟帧预览、结果判定、阈值与重试、硬件边界 | 交互为主（阶段 34 新增） |
| `EplDesktopInteractionSuiteWorkbench` | 6 | 文件选择、拖拽模拟、剪贴板、开机自启、单实例与通知 | 交互为主（阶段 35 新增） |
| `EplSyntaxSuiteWorkbench` | 8 | 变量、运算符、条件、循环、方法递归、数组集合、综合练习 | 交互为主（阶段 36 新增） |
| `EplOopSuiteWorkbench` | 6 | 类与对象、结构体、枚举状态机、接口多态、属性与索引器 | 交互为主（阶段 37 新增） |
| `EplDiagnosticsSuiteWorkbench` | 6 | 异常分类、捕获与最后、线程、Timer、正则 | 交互为主（阶段 38 新增） |
| `EplReportSuiteWorkbench` | 5 | 分页文本、HTML 预览、CSV 导出、打印预览 | 交互为主（阶段 39 新增） |
| `EplBoundarySuiteWorkbench` | 5 | 能力对照、常见坑速查、编译错误门诊、自测范式 | 交互为主（阶段 40 新增） |
| `EplCollectionAdvancedSuiteWorkbench` | 5 | 自定义排序、字典 / TryGetValue、去重统计、删除边界 | 交互为主（阶段 41 新增） |
| `EplUnsafeInteropWorkbench` | 4 | sizeof / typeof、API 调用、指针与固定边界 | 交互为主（阶段 43 新增） |

### 2.3 控制台课程 → 工作台映射（10 门）

| 控制台课程 | 课数 | 对应工作台 | 状态 | 处置 |
|---|---|---|---|---|
| `EplBasicsLessons` | 10 | `EplBasicsSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplControlsLessons` | 8 | `EplControlsSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplDateTimeLessons` | 10 | `EplDateTimeSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplStringLessons` | 10 | `EplStringSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplWindowFlowLessons` | 10 | `EplWindowFlowSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplLocalizationLessons` | 8 | `EplLocalizationSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplSyntaxLessons` | 8 | `EplSyntaxSuiteWorkbench` | 有 | 控制台保留为速查 / 回归；`SyntaxLab` 也保留 |
| `EplUpdateLessons` | 6 | `EplUpdateSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplVisionLessons` | 6 | `EplVisionSuiteWorkbench` | 有 | 保留为 `--all` 回归 |
| `EplDesktopInteractionLessons` | 6 | `EplDesktopInteractionSuiteWorkbench` | 有 | 保留为 `--all` 回归 |

> **重要事实**：`EplUpdateLessons`、`EplVisionLessons`、`EplDesktopInteractionLessons` 三个控制台案例共用同一套 6 课断言（版本比较 / 需要更新 / 哈希一致 / 回滚 / 清单完整），其中视觉与桌面交互两门课只替换了标题与输出文本。阶段 33–35 的界面版已按各自主题重建，不照搬控制台文本。

### 2.4 控制台语言 Lab → 工作台覆盖（11 个）

| 控制台 Lab | 对应工作台 | 处置 |
|---|---|---|
| `EplOopTypesLab` | `EplOopSuiteWorkbench` | 已升级为交互工作台（阶段 37） |
| `EplExceptionHandlingLab` | `EplDiagnosticsSuiteWorkbench` | 已升级（阶段 38） |
| `EplThreadingLab` | `EplDiagnosticsSuiteWorkbench` | 已升级（阶段 38，Timer 真实控件） |
| `EplRegexLab` | `EplDiagnosticsSuiteWorkbench` | 已升级（阶段 38） |
| `EplReportPrintLab` | `EplReportSuiteWorkbench` | 已升级（阶段 39） |
| `EplUnsafeInteropLab` | `EplUnsafeInteropWorkbench` | 已升级（阶段 43） |
| `EplCapabilityBoundaryLab` | `EplBoundarySuiteWorkbench` | 已升级（阶段 40） |
| `EplCompileErrorClinic` | `EplBoundarySuiteWorkbench` | 已升级（阶段 40） |
| `EplCaseSelfTestLab` | `EplBoundarySuiteWorkbench/自测范式Lab`（说明） | 保留控制台（元案例，例外④） |
| `EplNuGetPackageDemo` | 无 | 保留控制台（工具示例，例外④） |
| `ModbusCrcWorkbench` | `SerialModbusLab` | 已覆盖，保留 |

### 2.5 缺口结论

1. **完全没有界面形态**：无；阶段 33–43 已把 10 门课程与 9 个语言 Lab 全部升级为工作台。
2. **文本窗升级**：`EplCapabilitySuiteWorkbench` 的文本窗保留为速查；交互版由新工作台承担。
3. **形态可用**：23 个工作台 + 64 个单窗案例可直接作为新的写法范本。
4. **剩余**：阶段 44 属测试基建；本机沙箱的 `HttpListener` 限制使其无法验证，登记为环境阻塞（见 9）。

---

## 三、界面化总路线图（三波 12 阶段）

> 排序原则：先补“完全没有界面”（P0），再补“有文本窗但不是真交互”（P1），最后做扩展与工具（P2）。每个阶段一个可独立验收、独立回滚的交付物。
> 版本策略：阶段 33 起课程版本从 `1.6.0` 升到 `1.7.0`，其后每个阶段 `+0.0.1`；波次边界不重置。新增工作台自身版本统一从 `1.0.0` 起。

| 阶段 | 波次 | 交付物 | 子窗 | 规模 | 课程版本 | 状态 | 依赖 |
|---|---|---|---|---|---|---|---|
| 33 | P0 | `EplUpdateSuiteWorkbench` | 6 | M | 1.7.0 | ✅ 完成（8.2） | 无 |
| 34 | P0 | `EplVisionSuiteWorkbench` | 6 | M | 1.8.0 | ✅ 完成（8.2） | 无 |
| 35 | P0 | `EplDesktopInteractionSuiteWorkbench` | 6 | M | 1.8.0 | ✅ 完成（8.2） | 能力探针（剪贴板 / 拖拽 / 通知可用性） |
| 36 | P1 | `EplSyntaxSuiteWorkbench` | 8 | L | 1.8.0 | ✅ 完成（8.2） | 无 |
| 37 | P1 | `EplOopSuiteWorkbench` | 6 | M | 1.8.0 | ✅ 完成（8.2） | 无 |
| 38 | P1 | `EplDiagnosticsSuiteWorkbench` | 6 | M | 1.8.0 | ✅ 完成（8.2） | 线程 / Timer 规则层 |
| 39 | P1 | `EplReportSuiteWorkbench` | 5 | S | 1.8.0 | ✅ 完成（8.2） | 报表 API（`分页报表文本` 等） |
| 40 | P1 | `EplBoundarySuiteWorkbench` | 5 | S | 1.8.0 | ✅ 完成（8.2） | 附 A / 附 B / 附 C 素材 |
| 41 | P2 | `EplCollectionAdvancedSuiteWorkbench` | 5 | S | 1.8.0 | ✅ 完成（8.2） | 无 |
| 42 | P2 | `EplBasicsSuiteWorkbench` 追加「格式化进阶」子窗 | 8 | 扩展 | 1.8.0 | ✅ 完成（8.2） | 既有工作台版本递增 |
| 43 | P2 | `EplUnsafeInteropWorkbench` | 4 | S | 1.8.0 | ✅ 完成（8.2） | 指针 / 原生 API 规则层 |
| 44 | P2 | 网络回环测试稳定性（非界面） | — | — | — | 🔶 代码项完成（8.2） | 测试基建 |

> 规模：S = 4–5 窗，M = 6 窗，L = 8 窗，扩展 = 在既有工程追加子窗。开工后把状态改为「进行中」，验收后改为「✅ 完成」并在「8.2」登记数据。
> 菜单分组 A / B 的定义见「3.3」。
> 当前进度：**11/12**（P0 3/3，P1 5/5，P2 3/4；阶段 44 代码项全部落地，仅剩非沙箱终验——沙箱阻断 dotnet 子进程 http.sys，见 8.2）。
> 阶段 34–43 为批量交付，课程版本统一 `1.8.0`；表中逐阶段版本号仅作规划记录。

> **阶段 44 说明**：唯一不交付界面的阶段，属例外②；本机沙箱下 `HttpListener` 启动被拒，网络回环用例成片失败，无法在这里验证“稳定性修复”，登记为环境阻塞，需在非沙箱会话复验。
> **v3 编号变更说明**：v3 的 33–39 已按本表重排（集合进阶、格式化扩展、错误门诊分别后移到 41、42、40）；v3 原文见归档。

### 3.1 每阶段统一动作（7 步）

1. **能力探针**：先在 `verification-temp/` 写最小 EPL 探针，确认真实编译宿主能构建、关键 API 可用；不可用的能力写进“边界说明”，不硬做。
2. **规则层**：在 `main.e` 写共享子程序（校验 / 计算 / 判定）；控制台可复用的规则先在 `--all` 中跑通。
3. **工作台**：新建 `Epl<主题>SuiteWorkbench`（总览 + 子窗），逐窗实现五段式；生成脚本 `verification-temp/gen_epl_<theme>_cases.py` 可重生成。
4. **真实构建**：工作台与控制台回归各 0 错误 0 警告；控制台 `--all` 无 `[失败]`。
5. **测试**：新增 `Epl<主题>SuiteTests`，锁定窗体数、窗体 JSON 可解析、控件名交叉校验、README / 菜单 / 版本。
6. **文档与注册**：`samples/README.md`、课程 README / 学习路线、`MainWindow.xaml` 菜单（控制台项标注「控制台 · 回归自测」）、递增课程版本并同步 5 处断言（见 3.4）。
7. **部署与复验**：`EplStudio.App` 构建、同步样例与编译宿主 DLL 到 `bin/Debug/net8.0-windows/`、用部署宿主复验；检查用户文档副本。

### 3.2 每阶段交付物与断言矩阵

| 阶段 | 工程 | 生成脚本 | 验证脚本 | 专项测试 | 菜单分组 | 文档登记 |
|---|---|---|---|---|---|---|
| 33 | `EplUpdateSuiteWorkbench` | `gen_epl_update_cases.py` | `verify_epl_update.py` | `EplUpdateSuiteTests` | A | `samples/README` P；课程 README 第 33 阶段 |
| 34 | `EplVisionSuiteWorkbench` | `gen_epl_vision_cases.py` | `verify_epl_vision.py` | `EplVisionSuiteTests` | A | P；第 34 阶段 |
| 35 | `EplDesktopInteractionSuiteWorkbench` | `gen_epl_desktop_cases.py` | `verify_epl_desktop.py` | `EplDesktopInteractionSuiteTests` | A | P；第 35 阶段 |
| 36 | `EplSyntaxSuiteWorkbench` | `gen_epl_syntax_cases.py` | `verify_epl_syntax.py` | `EplSyntaxSuiteTests` | B | `samples/README` Q；第 36 阶段 |
| 37 | `EplOopSuiteWorkbench` | `gen_epl_oop_cases.py` | `verify_epl_oop.py` | `EplOopSuiteTests` | B | Q；第 37 阶段 |
| 38 | `EplDiagnosticsSuiteWorkbench` | `gen_epl_diagnostics_cases.py` | `verify_epl_diagnostics.py` | `EplDiagnosticsSuiteTests` | B | Q；第 38 阶段 |
| 39 | `EplReportSuiteWorkbench` | `gen_epl_report_cases.py` | `verify_epl_report.py` | `EplReportSuiteTests` | B | Q；第 39 阶段 |
| 40 | `EplBoundarySuiteWorkbench` | `gen_epl_boundary_cases.py` | `verify_epl_boundary.py` | `EplBoundarySuiteTests` | B | Q；第 40 阶段 |
| 41 | `EplCollectionAdvancedSuiteWorkbench` | `gen_epl_collection_advanced_cases.py` | `verify_epl_collection_advanced.py` | `EplCollectionAdvancedSuiteTests` | B | Q；第 41 阶段 |
| 42 | `EplBasicsSuiteWorkbench`（扩展） | `gen_epl_basics_format_cases.py` | `verify_epl_basics_format.py` | `EplBasicsFormatTests` | 既有组，无新入口 | 更新 M 条目；第 42 阶段 |
| 43 | `EplUnsafeInteropWorkbench` | `gen_epl_unsafe_cases.py` | `verify_epl_unsafe.py` | `EplUnsafeInteropSuiteTests` | B | Q；第 43 阶段 |
| 44 | —（测试基建） | — | 更新既有网络测试 | 更新既有网络用例 | — | — |

> 脚本统一放 `verification-temp/`；测试文件放 `src/EplStudio.Tests/`；命名以实际可生成为准，开工时若调整需同步本表。
> 阶段 34–43 的专项断言实际统一由 `EplWorkbenchStageTests` 覆盖（9 个工作台 × 清单/控件/事件/转译 + 菜单/README/版本）；表中逐阶段测试名仅作规划记录。
> 课程 README 实际为一个批量小节「界面化补齐批量交付（第 34–43 阶段）」，未逐阶段拆分；表中文档登记列以实际交付为准。

### 3.3 菜单与文档登记规范

**菜单**（`src/EplStudio.App/MainWindow.xaml`）：

- 分组结构（2026-12-07 重排，19 个分组、143 个案例 Tag 全部保留且唯一）：
  1. `EPL 推荐学习路径`（入门示例 / 编程基础与应用课程 / 语法工作台 / 语法分课）
  2. `EPL 界面化补齐实训（推荐）`（33 / 34 / 35）
  3. `EPL 语言能力工作台（推荐）`（36–41、43 + 设计器属性 / 窗体运行时）
  4. `EPL 多窗口综合实训（推荐入口）`（7 套综合工作台）
  5. `EPL 选择与输入控件实训（推荐）`（6）… `EPL 字符串能力实训（推荐）`（9）：各课程「工作台 + 控制台分课」成对
  6. `EPL 多语言与本地化实训（推荐）`（工作台 + 分课）
  7. `EPL 控制台速查与回归（可选）`（10 门分课 + 8 个 Lab + 元案例，共 12 项）
  8. `C# 与 .NET（独立学习路径）`（38 项，含 LocalizationCourse）
  9. `工业通讯与设备` / `网络与通讯` / `数据与工业业务` / `界面与交互实训` / `图像与媒体` / `游戏与仿真` / `系统与扩展示例`
- 入口格式：`Header="<主题>多窗口实训台（N 窗体）" Tag="Epl<主题>SuiteWorkbench" Click="OpenLearningSample_Click"`。
- 既有控制台入口 **Tag 不变**，显示文本统一标注：分课课程标「N 课 · 控制台回归」，控制台 Lab 标「控制台 · 速查」；改完运行全部菜单测试（`EplNewCurriculumSampleTests`、`EplBasicsCapabilityTests`、`EplDateTimeCapabilityTests`、`EplStringCapabilityTests`、`EplMultiWindowSuiteTests`、`EplWindowFlowCapabilityTests`、`EplControlsCapabilityTests`、`EplWorkbenchStageTests`、`EplLocalizationSampleTests`）。
- 42 不改菜单（复用 `EplBasicsSuiteWorkbench` 既有 Tag）。
- 去重：移除重复的 `LocalizationCourse`（保留 C# 组内一项）与重复的 `IndustrialHistorianDemo`（保留数据组内一项）。

**文档**：

- `samples/README.md`：分类字母已全部唯一（A–J 三级标题、K–T 二级标题；历史重复的 M/N/O 已改为 R/S/T）；新章节用 `P. EPL 界面化补齐工作台（新增）`（33–35）与 `Q. EPL 语言能力工作台（新增）`（36–41、43）；42 只更新 M 中 `EplBasicsSuiteWorkbench` 的描述。
- 课程 README：登记对应阶段小节（33 为独立小节；34–43 为批量小节「界面化补齐批量交付」），列子窗表与学习顺序；`15 项 EPL 课程路线` 或学习路线追加一行指引。
- 计划书：本文件「七」勾选、「八.2」登记；状态列同步。
- 语言规范：**本波不新增语言能力**，不改 `CSharpTranspiler.cs`；工作台只组合既有能力。若探针发现缺口，先登记到附 A 与 `docs/语言规范.md` 第 7 节，再决定是否另开语言阶段。

### 3.4 版本断言同步清单

课程版本在 `samples/ProgrammingFundamentalsCourse/project.json`；阶段 34–43 批量交付后统一升到 `1.8.0`，5 处测试断言同步为 `1.8.0`：

| 文件 | 方法 | 现值 |
|---|---|---|
| `src/EplStudio.Tests/EplBasicsCapabilityTests.cs` | `菜单与索引文档注册案例并同步版本` | 1.8.0 |
| `src/EplStudio.Tests/EplDateTimeCapabilityTests.cs` | `菜单与索引文档注册时间案例并同步版本` | 1.8.0 |
| `src/EplStudio.Tests/EplMultiWindowSuiteTests.cs` | `索引与课程文档列出全部工作台并同步版本` | 1.8.0 |
| `src/EplStudio.Tests/EplNewCurriculumSampleTests.cs` | 课程版本断言 | 1.8.0 |
| `src/EplStudio.Tests/EplStringCapabilityTests.cs` | `菜单与索引文档注册字符串案例并同步版本` | 1.8.0 |

> 注意：`LearningSampleStoreTests.cs` 里的 `1.6.0` 是测试用**样例版本**，不是课程版本，**不要**跟着改。

### 3.5 阶段 33 就绪包（已按此交付；阶段 34 可参照同一模板）

| 项 | 内容 |
|---|---|
| 目录 | `samples/EplUpdateSuiteWorkbench/`（`project.json`：window / epl / `FormNames` 6 项 / `MainFormName=MainForm`） |
| 代码 | `main.e`（版本比较 / 需要更新 / 哈希一致 / 清单完整 / 回滚 5 个规则子程序）+ `forms/` 6 组 `.e/.json` |
| 窗体 | `MainForm`、`版本比较Lab`、`检查更新Lab`、`哈希校验Lab`、`备份回滚Lab`、`发布清单Lab` |
| 生成/验证 | `verification-temp/gen_epl_update_cases.py`、`verify_epl_update.py`（真实 `BuildRequest` + 控制台回归 + 控件名交叉校验） |
| 测试 | `src/EplStudio.Tests/EplUpdateSuiteTests.cs`（窗体数、JSON 可解析、控件名、README、菜单、版本） |
| 首探针 | `版本比较("1.2.0-rc.1","1.2.0") < 0`、`SHA256文本("abc")` 长度 64、清单完整性判定 |
| 完成判据 | 构建 0 错误 0 警告；`EplUpdateLessons --all` 无 `[失败]`；专项测试通过；菜单 / 文档 / 版本 1.7.0 同步；部署宿主复验通过 |

---

## 四、工作台设计规格

### 4.0 视觉、布局与命名规范（沿用现有工作台）

现有 13 个工作台已形成稳定风格（`EplBasicsSuiteWorkbench` 为范本），新增工作台直接沿用，不另起一套：

| 元素 | 规格（实测自现有工作台 JSON） |
|---|---|
| 窗口 | 1000×720，固定画布（不缩放），背景 `#FFF7F9FC` |
| 标题 | Label，X=28 / Y=16，940×42，FontSize 26、Bold、`#FF172B45` |
| 说明 | TextBlock，X=32 / Y=64，930×40，13px、`#FF596579`、Wrap |
| 输入行 | Label 150×30 + TextBox 330×34，行距 46 |
| 输出 | MultilineTextBox，X=32 / Y=248，928×190，`IsReadOnly=true` |
| 操作按钮 | 168×40，Y=452；主色 `#FF145DA0` + 白字 `#FFFFFFFF` |
| 状态栏 | TextBlock，X=32 / Y=660，930×30，13px、`#FF145DA0`、Wrap |
| 总览 | 导航按钮 210×46，每行 4 个；清单 928×210 只读；状态栏同子窗 |
| 调色板 | 主色 `#FF145DA0`、标题 `#FF172B45`、次文本 `#FF596579`、正文 `#FF475467`、背景 `#FFF7F9FC` |
| 状态色（新增约定） | 成功 `#FF1B7F3A`、警告 `#FFB54708`、错误 `#FFB42318`，通过 `Foreground` 设置（Label / TextBlock 已在运行时白名单） |

**命名前缀**（同一工作台内全局唯一；不同工作台互不影响）：

| 阶段 | 工作台 | 前缀 | `main.e` 共享子程序示例 |
|---|---|---|---|
| 33 | 更新与版本 | 更 | `版本比较` / `需要更新` / `哈希一致` / `清单完整` / `回滚` |
| 34 | 离线视觉 | 视 | `校验触发` / `生成帧` / `判定结果` / `重试统计` |
| 35 | 桌面交互 | 桌 | `文件白名单` / `通知分级` / `自启状态` |
| 36 | 语法 | 语 | `类型范围` / `求值` / `等级判定` / `求和` / `阶乘` / `数组统计` |
| 37 | 类型与对象 | 型 | `创建设备` / `迁移判定` / `接口调用` |
| 38 | 诊断 | 诊 | `异常映射` / `捕获演示` / `线程计划` / `正则执行` |
| 39 | 报表 | 报 | `分页` / `生成HTML` / `生成CSV` / `分页布局` |
| 40 | 边界与门诊 | 界 | `对照查询` / `病例查询` / `自测校验` |
| 41 | 集合进阶 | 集 | `自定义排序` / `查键` / `去重统计` |
| 43 | 互操作 | 互 | `类型大小` / `API白名单` |

> 控件名用「前缀 + 角色」：`更入0` / `更出` / `更状态` / `更键0`；子程序名不要跨窗体重复（多窗体合并为同一程序）。

**交互约定**

- 初始化：子窗在 `LoadedHandler` 中填默认值、清空状态；不使用空输入直接计算。
- 主操作唯一：每个子窗只有一个主按钮（计算 / 校验 / 生成），其余为清空、边界说明、返回总览。
- 校验时机：点主按钮时统一校验；错误写状态栏 + 输出区首行，不弹模态框打断。
- 数值输入：TextBox + `TryParse`，范围与单位写在标签里；非法输入保留原文便于修正。
- 结果区：只读、可复制；状态栏给一句话结论（成功 / 失败 / 警告）。
- 导航：每个子窗都有「返回总览」按钮；总览状态栏显示当前子窗名。

### 4.1 通用生产模板

**工程结构**

```
samples/Epl<主题>SuiteWorkbench/
  project.json            # Name / Version 1.0.0 / window / epl / EntryFile main.e / FormNames / MainFormName
  main.e                  # 共享静态变量 + 共享子程序（校验、规则、格式化）
  forms/
    MainForm.e  MainForm.json
    <子窗>.e    <子窗>.json  # 每窗「输入 → 校验 → 处理 → 输出 → 边界说明」
  README.md               # 学习目标 / 子窗表 / 五段式 / 边界 / 验证方式
```

**README 模板**

```markdown
# Epl<主题> 多窗口实训台

## 学习目标
一句话说明覆盖的能力、对应阶段与「全部离线」。

## 子窗口
| 窗体 | 标题 | 功能 | 输入 | 输出 |
|---|---|---|---|---|

## 五段式
每个子窗：输入 → 校验 → 处理 → 输出 → 边界说明。

## 边界
离线 / 模拟 / 不支持项。

## 验证
真实构建、控制台 `--all` 回归、控件名交叉校验、专项测试。
```

**命名与事件契约**

- 多窗体合并为同一 EPL 程序：**子程序名、控件名必须全局唯一**，用中文主题前缀区分（如 `更入0`、`视入0`）。
- 事件：按钮用 `ClickHandler`；`ComboBox` / `ListBox` / `DatePicker` 用 `SelectionChangedHandler`；`Slider` / `ProgressBar` 用 `ValueChanged`；`TextBox` 用 `TextChangedHandler`；`CheckBox` 用 `ClickHandler`（阶段 22.2 教训：`ChangedHandler` 属文件监视控件）。
- 加载初始化用 `<窗体名>_InitializeWindow`（中文窗体名同样有效，阶段 8.7 修复）。

**五段式骨架（每个子窗）**

1. 标题 + 一句说明（Label / TextBlock）；
2. 输入区（TextBox / ComboBox / Slider…）；
3. 校验：`TryParse` + 范围判断 + 枚举白名单，失败写状态色并返回；
4. 处理按钮：调用 `main.e` 共享规则子程序，输出到 MultilineTextBox / 计数 / ProgressBar；
5. 边界说明按钮：显示「离线 / 模拟 / 不支持」的真实边界。

**生成与校验**

- 生成脚本：`verification-temp/gen_epl_<theme>_cases.py`（可重跑，含本轮全部踩坑修正）。
- 构建校验：`BuildRequest` 真实构建，`Ok=true`、0 错误 0 警告；控制台回归 `--all` 无 `[失败]`。
- 交叉校验：正则扫描每个 `.e` 的 `控件文本("X")` / `设置控件文本("X")`，要求 X 在同名 `.json` 的 `Controls` 中（阶段 27.3 教训）。
- marker 检查：生成代码中必须命中关键调用（如 `Epl_ShowForm`、`MessageBoxResult`、`SHA256Hex`、`Epl_SetControlProperty`）。

### 4.2 阶段 33｜`EplUpdateSuiteWorkbench`（更新与版本，6 窗）

复用：`EplUpdateLessons` 的版本比较 / 需要更新 / 清单完整性规则；新增哈希、回滚的真实界面交互。

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 5 个导航按钮 + 版本状态 | 子窗清单 / 当前版本 | 说明本工作台替代控制台版 |
| `版本比较Lab` | 左版本、右版本 TextBox | 逐段比较 + 预发布规则 | 比较结果 + 逐段明细 | 只比较主.次.修订与预发布；不支持构建元数据 |
| `检查更新Lab` | 当前版本 TextBox；远端清单 MultilineTextBox | 解析清单 + 判定是否更新 | 结果标签 + 清单解析表 + 下载进度条（模拟） | 不联网，清单为本地模拟 |
| `哈希校验Lab` | 内容 MultilineTextBox；期望哈希 TextBox | `SHA256文本(内容)` + 大小写不敏感比较 | 实际哈希（只读）+ 一致 / 不一致状态色 | SHA-256 只证完整性，不提供签名或来源认证 |
| `备份回滚Lab` | 备份列表 ListBox（完整 / 损坏 / 当前） | 回滚规则：目标不可为当前版本、损坏备份拒绝 | 当前版本 + 操作日志 + 进度条 | 模拟备份目录，不写用户文件 |
| `发布清单Lab` | 包名 / 版本 / 哈希 / 入口 4 个输入 | 完整性校验 + 缺失项判定 | 校验结果 + 缺失项列表 | 清单格式为教学定义，不是 NuGet / 安装包规范 |

**验收 marker**：`SHA256Hex`、`版本比较`、`Epl_ShowForm`、状态色设置、6 个窗体 JSON 可解析。

### 4.3 阶段 34｜`EplVisionSuiteWorkbench`（离线视觉，6 窗）

复用：`EplVisionLessons` 的触发模式 / 帧结构 / 判定阈值 / 重试超时规则；全部离线，不碰真实相机。

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 5 个导航按钮 | 子窗清单 / 离线标识 | 明确「模拟帧，非真实相机」 |
| `触发配置Lab` | 触发模式 ComboBox（软 / 硬 / 连续）、间隔 Slider、帧数 TextBox | 生成触发计划 + 预计耗时 | 计划文本 + 间隔 / 帧数回显 | 硬触发需要外部信号；本案例只生成计划 |
| `帧预览Lab` | 帧编号 / 宽 / 高；「生成模拟帧」按钮 | 生成帧元数据 + 内置示例图 | Image 预览（或占位框）+ 帧信息 | 图像为内置示例，不代表真实取像 |
| `结果判定Lab` | 分数 Slider、阈值 Slider | 分数与阈值比较，输出 OK / NG | 状态色 + 判定文本 + 记录列表 | 阈值是教学值，不是现场工艺标准 |
| `阈值与重试Lab` | 阈值 Slider、重试次数 / 超时输入、模拟分数序列 | 逐次判定 + 重试统计 | 通过率 / 重试次数 / 最终判定 | 有限重试 + 超时，不无限重试 |
| `硬件边界Lab` | 勾选确认 | 列出支持 / 不支持项 | 只读清单 + 确认状态 | 触发 / 取像 / 结果字段的硬件边界 |

### 4.4 阶段 35｜`EplDesktopInteractionSuiteWorkbench`（桌面交互，6 窗）

**前置能力探针**（必须先做）：

| 能力 | EPL 现状 | 界面处置 |
|---|---|---|
| 打开 / 保存文件对话框 | 支持（`打开文件对话框` / `保存文件对话框`） | 真实调用 |
| 文件大小 / 扩展名校验 | 支持（文件 API / FileManager） | 真实调用 |
| 开机自启 | 支持（`设置开机自启` / `开机自启_当前用户` / `取消自启`） | 真实调用，默认关闭 + 界面授权 |
| 单实例 | 支持（`确保单实例()`，启动时生效） | 说明 + 模拟状态 |
| 系统托盘 | 支持（`启用系统托盘` / 托盘菜单） | 真实调用（随窗演示；演示后恢复默认，避免影响关闭行为） |
| 剪贴板 | **未见 EPL API** | 内存缓冲区模拟 + 边界说明 |
| 拖拽 Drop / DragOver | **未见 EPL 事件契约** | 「路径输入 + 模拟拖入」+ 边界说明 |
| 系统 Toast 通知 | **未见 EPL API** | 窗内三级通知记录 + 边界说明 |

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 5 个导航按钮 | 子窗清单 / 风险提示 | 标注需授权项 |
| `文件选择Lab` | 「打开文件对话框」按钮；路径回显 | 扩展名白名单 + 1 MiB 上限校验 | 通过 / 拒绝 + 原因 | 只读校验，不改文件 |
| `拖拽模拟Lab` | 路径 TextBox + 「模拟拖入」 | 复用同一白名单规则 | 通过 / 拒绝 + 原因 | 真实拖拽走 C# 边界 |
| `剪贴板Lab` | 写入内容 TextBox | 内存缓冲区写入 / 读取往返 | 读回内容 + 一致状态 | 真实系统剪贴板走 C# 边界 |
| `开机自启Lab` | 「我已知晓并授权」CheckBox + 开关按钮 | `设置开机自启(真 / 假)` | 当前状态 + 结果日志 | 默认关闭；只写当前用户 Run 项 |
| `单实例与通知Lab` | 通知级别 ComboBox（提示 / 警告 / 错误）+ 消息 TextBox | 级别校验 + 记录 | 三级通知列表 + 状态色 | 窗内提示，不是系统 Toast；单实例为启动期行为 |

### 4.5 阶段 36｜`EplSyntaxSuiteWorkbench`（语法，8 窗）

由 `EplSyntaxLessons` 的 8 课转写为可输入、可校验、可计算的窗口；`SyntaxLab` 保留为速查。

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 7 个导航按钮 + 课号目录 | 子窗清单 / 状态 | 覆盖 8 课；说明与 `SyntaxLab` 的分工 |
| `变量与类型Lab` | 值 + 类型 ComboBox（整数 / 小数 / 长整数 / 文本 / 逻辑 / 可空整数） | 范围、默认值、转换 | 结果 + 范围提示 | 可空值只演示 `整数?`；EPL 不做泛型定义 |
| `运算符与转换Lab` | 两数 + 运算符 ComboBox + 进制 ComboBox | 求值 + 除零 / 溢出 / 移位范围校验 | 结果 + 二进制 / 十六进制 | 整数除法舍去小数；除零拒绝 |
| `条件与假如Lab` | 分数或等级输入 | `如果/否则`、`假如/为/为其他`、三元、`is/as/?.` | 命中分支 + 结果 | `为` 标签必须是常量；`as` 失败返回空 |
| `循环Lab` | 上限 n | `循环` / `C循环` / `执行…循环` / `遍历` / `跳出` / `继续` | 求和 / 阶乘 + 迭代次数 | 循环上界先用变量，避免 `<` 被解析成泛型尖括号 |
| `方法与递归Lab` | n | 子程序 + 递归（阶乘 / 斐波那契） | 结果 + 调用深度 | 负数 / 过大拒绝；参数不写类型声明 |
| `数组与集合Lab` | 逗号分隔数字 | 数组排序 / 查找 / 统计 + 列表添加 / 移除 | 排序结果 / 统计 | 越界先判长度；无 Lambda |
| `综合练习Lab` | 题库题号 + 答案 | 判题 + 计分 | 得分 / 错题 | 固定题库，离线 |

> **8 课映射**：`假如/为/为其他` → 条件窗；`执行…循环` / `C循环` / `遍历` → 循环窗；位运算与复合赋值 → 运算符窗；三元、`is`、`as`、`?.` → 条件窗；可空值类型 → 变量与类型窗；方法与递归 → 方法与递归窗；数组 → 数组与集合窗。

**验收 marker**：`Epl_ShowForm` ×7、`假如` 生成 switch、`遍历` 生成 foreach、递归方法、`数组.排序`。

### 4.6 阶段 37｜`EplOopSuiteWorkbench`（类型与对象，6 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 5 个导航 | 子窗清单 | 说明 EPL 支持的类型子集 |
| `类与对象Lab` | 名称 / 编号 + 按钮 | 创建设备对象、改字段 / 自动属性、调方法 | 对象状态 + 方法输出 | 引用语义；构造函数 / 继承重写不支持 |
| `结构体与值语义Lab` | 坐标输入 + 复制 | 结构体赋值复制 | 原值 / 副本对比 | 结构体可实现接口但不能继承基类 |
| `枚举与状态机Lab` | 当前状态 + 目标状态 ComboBox | 合法迁移表判定 | 允许 / 拒绝 + 状态色 | 枚举固定，不做动态定义 |
| `接口与多态Lab` | 实现选择 ComboBox | 通过接口变量调用 | 实际类型 + 输出 | 单一基类；接口方法用动态参数 |
| `属性与索引器Lab` | 属性值输入 | 自动属性读写 + 索引器声明骨架 | 读回值 + 骨架文本 | 索引器只生成声明骨架，不能直接实例化 |

**验收 marker**：`类` / `结构体` / `枚举` / `接口` 声明、自动属性 `读取; 写入;`、`Epl_ShowForm` ×5。

### 4.7 阶段 38｜`EplDiagnosticsSuiteWorkbench`（诊断，6 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 5 个导航 | 子窗清单 | 说明离线演示 |
| `异常分类Lab` | 场景 ComboBox（格式 / 除零 / IO / 参数） | 映射应捕获的异常类型 | 类型 + 回退值 | typed catch 只映射 `异常` / `IO异常` / `参数异常` |
| `捕获与最后Lab` | 触发按钮 | `尝试 / 捕获 / 最后` 执行顺序 | 捕获分支 + `最后` 顺序 + 日志 | 格式错误不在白名单，用 `异常` 捕获 |
| `线程Lab` | 线程数 / 休眠毫秒 | 创建 / 启动 / 等待 / 休眠 / 让出 | 计数 + 线程编号 + 是否存活 | 用等待保证确定性，不依赖 sleep 时序 |
| `定时器Lab` | 间隔毫秒 | Timer 启停 + Tick | Tick 计数 + 状态色 | Tick 调度到 UI 线程；关窗自动释放 |
| `正则测试Lab` | 文本 + 模式 + 操作 ComboBox | `正则.匹配/查找/替换/分割` | 结果 + 匹配数 | 非法模式明确报错；不联网 |

**验收 marker**：`尝试` / `捕获` / `最后`、`创建线程` + `等待`、Timer `Start/Stop`、`正则.匹配`。

### 4.8 阶段 39｜`EplReportSuiteWorkbench`（报表，5 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 4 个导航 | 子窗清单 | 说明导出会写文件 |
| `分页文本Lab` | 行数 + 每页行数 | `分页报表文本` | 分页预览 + 页数 | 纯内存，不写文件 |
| `HTML 预览Lab` | 标题 + 数据行 | 生成 HTML 文本 | 预览 | 预览不写文件 |
| `CSV 导出Lab` | 分隔符 / 引号 + 数据行 | 生成 CSV 文本；保存对话框导出 | 预览 + 保存结果 | 目标已存在时明确拒绝覆盖 |
| `打印预览Lab` | 页面尺寸 / 每页行数 | 分页布局计算 | 预览 + 页数 | 不调用真实打印机 |

**验收 marker**：`分页报表文本`、`导出报表打印预览`、`导出报表CSV`、`保存文件对话框`。

### 4.9 阶段 40｜`EplBoundarySuiteWorkbench`（边界与门诊，5 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 4 个导航 | 子窗清单 | 数据来源：附 A / 附 B / 附 C |
| `能力对照Lab` | 分类 A / B / C / D + 关键词 | 过滤 | 对照表（EPL / 边界 / C# 路径） | 以附 A 为准，不自行扩写 |
| `常见坑速查Lab` | 搜索 / 选中 | 显示症状 / 原因 / 处置 | 详情 | 以附 B 24 条为准 |
| `编译错误门诊Lab` | 病例选择 | 三栏展示 | 错误代码 / 触发示例 / 修复写法 | 6 个真实病例，示例只作文本 |
| `自测范式Lab` | 勾选三项资产 | 校验并输出 | 通过 / 缺失项 | 教学范式，不扫描磁盘 |

**验收 marker**：`Epl_ShowForm` ×4、A/B/C/D 过滤、24 条常见坑、6 个病例。

### 4.10 阶段 41｜`EplCollectionAdvancedSuiteWorkbench`（集合进阶，5 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 4 个导航 | 子窗清单 | 说明无 Lambda 写法 |
| `自定义排序Lab` | 数字列表 + 排序键 ComboBox（升 / 降 / 长度） | 比较子程序排序 | 排序结果 | 不支持 Lambda / LINQ |
| `字典遍历与 TryGetValueLab` | 键输入 | `判断键存在` 封装 | 命中值 / 默认值 + 键值对 | EPL 无 `TryGetValue`，用封装替代 |
| `去重统计Lab` | 多行输入 | `集合<>` 去重 + 计数 | 去重数 + 次数表（ListBox） | 不写文件 |
| `遍历删除边界Lab` | 列表 + 删除项 | 正序删除 vs 倒序 / 先记下标 | 对比结果 | 正序删除会跳过元素（错误示范） |

**验收 marker**：`集合<>`、`判断键存在`、`按位置移除`、`Epl_ShowForm` ×4。

### 4.11 阶段 42｜`EplBasicsSuiteWorkbench` 扩展「格式化进阶」子窗

在既有 7 窗基础上追加 1 个子窗（窗体总数 8），不改原有 `forms/*.json`：

| 子窗 | 输入 | 处理 | 输出 |
|---|---|---|---|
| `格式化进阶Lab` | 数值 / 金额 / 税率 / 格式串 ComboBox / 舍入模式 ComboBox（区域随系统） | 格式串、`decimal` 精度、四种舍入（远离零 / 银行家 / 向上 / 向下） | 并排对比；`CultureInfo` 切换归 C# 边界 |

**验收 marker**：格式串输出、`decimal` 计算、四种舍入对比、既有 7 窗不受影响。

### 4.12 阶段 43｜`EplUnsafeInteropWorkbench`（指针与原生 API，4 窗）

| 窗体 | 输入 | 处理 | 输出 | 边界说明 |
|---|---|---|---|---|
| `MainForm` 总览 | — | 3 个导航 + 安全声明 | 子窗清单 | 只读演示 |
| `sizeof 与 typeofLab` | 类型 ComboBox | `sizeof` / `typeof` | 字节数 / 类型名 | 只对内置类型 |
| `API调用Lab` | 函数 ComboBox（白名单） | `API调用` | 返回值 | 只调 kernel32 只读函数，不加载第三方 DLL |
| `指针与固定边界Lab` | 说明 + 只读示例 | 固定 / 指针声明演示 | 结果 / 说明 | 不做任意地址读写 |

**验收 marker**：`sizeof`、`typeof`、`API调用`、`固定`。

### 4.13 阶段 44｜网络回环测试稳定性（非界面）

- 目标：给固定端口用例加动态端口或串行 collection；不改任何教学案例；
- 验收：串行 `serial.runsettings` 全量 0 失败，并行偶发超时消失或明确归因。
- **2026-12-07 进展（代码项全部落地，仅剩非沙箱终验）**：
  1. **真实缺陷已修复**：`ProcessDiagnostics.GetProcessSnapshot` 此前会把空闲伪进程（PID 0，指标全 -1）排进快照，导致 `ProcessDiagnosticsTests.GetProcessSnapshot` 在进程较少的环境下间歇失败——这正是「按进程名取前 N」的环境相关不稳定。已在其枚举链加 `Where(process => process.Id > 0)`（与 `KillProcessTree` 的 PID≥1 契约一致），`docs/语言规范.md` 同步注明排除；`ProcessDiagnosticsTests` 5/5 通过。
  2. **动态端口确认已就位**：盘点 6 个网络测试类（NetworkFunctions / LocalRestServer / WebSocketFunctions / HttpProxy / WebSocketServerComponent / WebSocketClientComponent），监听全部经 `TcpListener(Loopback, 0)` 取临时端口，无固定端口用例。
  3. **串行 collection 已落地**：上述 6 个类统一加 `[Collection("network-loopback")]`，默认并行模式下这批回环用例也串行执行，消除历史并行偶发超时；串行与并行全量在本会话结果一致（1011/1026，同批 15 项环境性失败），确认无副作用。
  4. **HttpListener 用例环境阻塞（证据确凿）**：15 个网络回环用例全部失败于 `HttpListenerException: 句柄无效`。三路探针复现（保留于 `verification-temp/probe-listener/`）：本会话工具进程内启动监听 **OK**；`powershell.exe` 子进程启动监听 **OK**；**`dotnet` 子进程启动监听即复现「句柄无效」**——沙箱专门阻断了 dotnet 子进程的 http.sys 访问。结论：这 15 项不是代码缺陷；两阶段（串行 / 并行）全量在同一沙箱会话均为此环境性失败。
- **状态**：🔶 代码项全部完成（缺陷修复 + 动态端口 + 串行 collection）；「串行 0 失败」与「并行偶发超时消失」的最终验收需在非沙箱会话执行 `verification-temp/probe-listener/README.md` 中的两步复验。

---

## 五、控制台保留边界

| 控制台工程 | 保留理由 | 界面版入口 |
|---|---|---|
| `EplBasicsLessons` | 例外①：工作台配套回归 | `EplBasicsSuiteWorkbench` |
| `EplControlsLessons` | 例外① | `EplControlsSuiteWorkbench` |
| `EplDateTimeLessons` | 例外① | `EplDateTimeSuiteWorkbench` |
| `EplStringLessons` | 例外① | `EplStringSuiteWorkbench` |
| `EplWindowFlowLessons` | 例外① | `EplWindowFlowSuiteWorkbench` |
| `EplLocalizationLessons` | 例外① | `EplLocalizationSuiteWorkbench` |
| `EplSyntaxLessons` | 例外①：工作台配套速查 / 回归 | `EplSyntaxSuiteWorkbench` |
| `EplUpdateLessons` | 例外①：工作台配套回归 | `EplUpdateSuiteWorkbench` |
| `EplVisionLessons` | 例外①：工作台配套回归 | `EplVisionSuiteWorkbench` |
| `EplDesktopInteractionLessons` | 例外①：工作台配套回归 | `EplDesktopInteractionSuiteWorkbench` |
| `EplOopTypesLab` / `EplExceptionHandlingLab` / `EplThreadingLab` / `EplRegexLab` / `EplReportPrintLab` / `EplUnsafeInteropLab` / `EplCapabilityBoundaryLab` / `EplCompileErrorClinic` | 例外①：已由阶段 37–43 工作台覆盖，原案例作速查 | 对应新工作台 |
| `EplCaseSelfTestLab` | 例外④：元案例（教怎么写自测） | 无（`EplBoundarySuiteWorkbench/自测范式Lab` 提供界面版说明） |
| `EplNuGetPackageDemo` | 例外④：工具示例 | 无 |
| `ModbusCrcWorkbench` | 已并入 `EplProtocolSuiteWorkbench` | `SerialModbusLab` |

---

## 六、统一验收标准

### 6.1 界面验收（每个工作台）

1. 窗体数：总览 + ≥4 子窗，`project.json` 的 `FormNames` 与 `MainFormName` 完整。
2. 每子窗五段式齐全；至少 1 个输入控件、1 个处理按钮、1 个可观察输出。
3. 非法输入有明确提示与状态色；按钮 / 选择 / 输入后输出确实变化。
4. 控件名 ↔ 窗体 JSON 交叉校验通过（脚本 + 测试双重）。
5. README 列出子窗表、五段式说明、边界与验证方式。

### 6.2 构建与运行

1. 真实编译宿主 `BuildRequest` 构建工作台：`Ok=true`、0 错误 0 警告。
2. 控制台回归 `--all`：无 `[失败]`、无未处理异常。
3. 部署宿主复验：App 重新构建后，用部署目录 DLL 再构建一次，结果一致。

### 6.3 测试

1. 新增 `Epl<主题>SuiteTests`：窗体数、JSON 可解析、控件名交叉校验、README / 菜单 / 文档版本。
2. 全量 `EplStudio.Tests` 阶段 33 后共 **1007** 项；本机沙箱当时 991 通过、16 项失败——后经阶段 44 定性：15 项为环境性网络用例，1 项为快照 PID 0 缺陷（已修复）；专项测试与版本断言全部通过。

### 6.4 文档、菜单、版本

1. `samples/README.md` 新增 / 更新条目；课程 README 与学习路线登记。
2. `MainWindow.xaml` 菜单：工作台标「（推荐）」，控制台标「（控制台 · 回归自测）」；同一主题优先推荐工作台。
3. 课程版本按「三、版本策略」递增，并同步 5 处测试断言（见 3.4）。
4. 计划书「七、执行清单」勾选、「八、验证记录」登记。

### 6.5 部署与用户副本

1. 样例、README、编译宿主 DLL 同步到 `bin/Debug/net8.0-windows/` 与 `compilerhost/`。
2. 修改内置样例后检查 `Documents/EplStudio/Samples/<案例>`：同版本会复用旧副本，需递增版本并对已打开副本做定点修补（先备份）。
3. **安装回退链（v4.5）**：`LearningSampleStore` 依次尝试「文档目录 → `%LOCALAPPDATA%\EplStudio\Samples` → 应用目录 `UserSamples`」，前一个根目录被拒绝访问时自动回退并记录日志；残留安装目录自动清理、损坏目标目录整体移开保留。因此从受限环境（沙箱 / 安全软件拦截文档写入）启动时，教学案例仍可打开。

### 6.6 安全边界

1. 全部离线：不连接真实设备、不发外部请求、不写用户敏感目录（报表导出走用户选择的保存对话框）。
2. 开机自启等系统集成默认关闭，界面明示「需授权」。
3. 模拟数据明确标注「模拟，不代表现场」。

### 6.7 验收命令速查

| 目的 | 命令 |
|---|---|
| 能力探针 | `python verification-temp/probe_epl_<theme>.py` |
| 构建 + 控制台回归 + 交叉校验 | `python verification-temp/verify_epl_<theme>.py` |
| 专项测试 | `dotnet test src/EplStudio.Tests/EplStudio.Tests.csproj --filter "FullyQualifiedName~Epl<Theme>"` |
| 全量串行回归 | `dotnet test src/EplStudio.Tests/EplStudio.Tests.csproj --settings verification-temp/serial.runsettings` |
| 菜单 / 文档 / 版本断言 | 跑 3.4 列出的 5 个测试类（见下表后的示例过滤命令） |

菜单 / 文档 / 版本断言的示例过滤命令（竖线在代码块中可直接写）：

```text
dotnet test src/EplStudio.Tests/EplStudio.Tests.csproj --filter "FullyQualifiedName~CapabilityTests|FullyQualifiedName~EplMultiWindowSuiteTests|FullyQualifiedName~EplNewCurriculumSampleTests"
```

> 脚本名对新阶段是约定（仓库已有 `verify_epl_basics.py` / `probe_epl_basics.py` 等同类脚本可参照）；已有脚本可直接复用的阶段不必新建。
> **本机沙箱提示**：DSH 的 Windows 沙箱下，测试宿主写 `%TEMP%` 会被拒绝；跑全量测试前先把 `TEMP` / `TMP` 指向工作区内目录（如 `verification-temp\tmp`），否则 SQLite 用例会报 `UnauthorizedAccessException`。这是环境限制，不是代码缺陷。

---

## 七、执行清单（逐项勾选）

### 波次 P0 · 无界面课程补齐

- [x] **阶段 33｜`EplUpdateSuiteWorkbench`**
  - [x] 能力探针：版本比较 / SHA256 / 清单规则可构建
  - [x] 规则层 + 6 窗体（总览 + 5 子窗）
  - [x] 真实构建 0 错误 0 警告；控制台 `EplUpdateLessons` 回归通过
  - [x] `EplUpdateSuiteTests`（窗体 / 控件交叉校验 / 文档 / 菜单 / 版本）
  - [x] 文档 + 菜单 + 课程版本 1.7.0 + 断言同步
  - [x] App 构建 + DLL 同步 + 部署宿主复验 + 用户副本检查
- [x] **阶段 34｜`EplVisionSuiteWorkbench`**
  - [x] 能力探针：Image / Slider / 模拟帧
  - [x] 6 窗体（总览 + 5 子窗），全程离线
  - [x] 真实构建 0 错误 0 警告；控制台 `EplVisionLessons` 回归
  - [x] `EplWorkbenchStageTests` + 文档 + 菜单 + 课程版本 1.8.0
  - [x] 部署同步与复验
- [x] **阶段 35｜`EplDesktopInteractionSuiteWorkbench`**
  - [x] 能力探针：文件对话框 / 开机自启 / 托盘 / 剪贴板 / 拖拽 / 通知
  - [x] 6 窗体；不可用能力按「模拟 + 边界说明」处理，不虚报
  - [x] 真实构建 0 错误 0 警告；控制台 `EplDesktopInteractionLessons` 回归
  - [x] `EplWorkbenchStageTests` + 文档 + 菜单 + 课程版本 1.8.0
  - [x] 部署同步与复验

### 波次 P1 · 语言能力工作台化

- [x] **阶段 36｜`EplSyntaxSuiteWorkbench`**（8 窗）
- [x] **阶段 37｜`EplOopSuiteWorkbench`**（6 窗）
- [x] **阶段 38｜`EplDiagnosticsSuiteWorkbench`**（6 窗）
- [x] **阶段 39｜`EplReportSuiteWorkbench`**（5 窗）
- [x] **阶段 40｜`EplBoundarySuiteWorkbench`**（5 窗）

> 每阶段同样按 3.1 的 7 步执行，验收同「六」；完成后控制台 Lab 降为速查版，README 顶部注明界面版入口。

### 波次 P2 · 扩展与工具

- [x] **阶段 41｜`EplCollectionAdvancedSuiteWorkbench`**（5 窗）
- [x] **阶段 42｜`EplBasicsSuiteWorkbench` 追加「格式化进阶」**（8 窗）
- [x] **阶段 43｜`EplUnsafeInteropWorkbench`**（4 窗）
- [ ] **阶段 44｜网络回环测试稳定性**（非界面）——🔶 代码项全部落地，仅剩非沙箱终验
  - [x] 修复 `GetProcessSnapshot` 混入空闲伪进程（PID 0）的真实缺陷；语言规范同步；`ProcessDiagnosticsTests` 5/5
  - [x] 盘点确认 6 个网络测试类已全部使用临时端口（无固定端口用例）
  - [x] 6 个网络测试类统一加 `[Collection("network-loopback")]`：默认并行下也串行执行；串行 / 并行全量结果一致（无副作用）
  - [x] 三路探针定性：15 项 HttpListener 用例失败为沙箱阻断 dotnet 子进程 http.sys（复现工程 `verification-temp/probe-listener/`）
  - [ ] 非沙箱会话终验：probe-listener 输出 `DOTNET CHILD OK` + 串行全量 0 失败 + 并行全量 0 失败后关闭本阶段

---

## 八、验证记录

### 8.1 历史验证汇总（v3 归档，阶段 0–32）

| 阶段 | 交付 | 关键验证数据 |
|---|---|---|
| 0 盘点 | 89 案例 / 9 工作台 / 课程 1.5.5 | — |
| 1–2 P0 语言补齐 | 数学 / 转换 / 数组 / 集合 | 探针 51 条 `[通过]`；控制台 57 条 `[通过]` |
| 3–5 复核 / 边界 / 重规划 | T01–T33 映射、边界归档 | 15/15 步骤；938/938 |
| 21 窗口流 | `EplWindowFlowSuiteWorkbench` + Lessons | 7 窗 + 18 `[通过]`；探针 4/4 |
| 22 选择与输入控件 | `EplControlsSuiteWorkbench` + Lessons | 7 窗 + 19 `[通过]` |
| 23 工业 7 案例 | 运行时增强 | 7/7 构建；967/967 |
| 24 工业 UI 重排 | 6 案例卡片布局 | 6/6 构建；967/967 |
| 25–27 多语言 | C# 课程 + EPL 双版本 | 8 `[通过]`；4 窗；专项 5/5 |
| 28–32 工程实践 | 更新 / 视觉 / 桌面 / 发布 / 分层 | 7 案例；28–32 汇总 994/994；后续记录 1003/1003（基线以最新为准） |
| 33+ 本版新增 | 阶段 33 `EplUpdateSuiteWorkbench` 已交付 | 6 窗构建 0 错误 0 警告；`EplUpdateSuiteTests` 4/4；课程 1.7.0；控制台回归通过 |

> 详细记录（步骤勾选、逐项数据、踩坑原文）见归档：`docs/archive/ELP完善计划书-v3.md`。
> 说明：其他文档中出现的「《ELP完善计划书》第 21 阶段 / 第 22 阶段」等，指 v3 的阶段编号；v4 已把历史阶段压缩为本章汇总，完整章节在归档中对应位置。

### 8.2 本版（v4.2）验证记录

| 阶段 | 结果 | 关键数据 |
|---|---|---|
| 33 | ✅ 完成 | 6 窗构建 0 错误 0 警告；`EplUpdateSuiteTests` 4/4；版本断言 5/5；课程 1.7.0 |
| 34–35 | ✅ 完成 | 2/2 构建 0/0；各 6 窗（89 / 83 控件）；`EplWorkbenchStageTests` 覆盖；菜单 A 组 |
| 36–40 | ✅ 完成 | 5/5 构建 0/0；8 / 6 / 6 / 5 / 5 窗；菜单 B 组；README Q |
| 41–43 | ✅ 完成 | 3/3 构建 0/0；5 / 8（Basics 扩展）/ 4 窗；菜单 B 组 |
| 44 | 🔶 代码项完成 | 快照 PID 0 缺陷已修（5/5）；动态端口确认就位；6 类统一 `[Collection("network-loopback")]`（串行/并行全量一致无副作用）；15 项 HttpListener 用例环境阻塞（dotnet 子进程无法打开 http.sys），待非沙箱终验 |
| v4.5 热修 | ✅ 完成 | 安装回退链 + 菜单重排（19 组 / 143 Tag 唯一）；`LearningSampleStoreTests` 13/13（含 3 新项）；菜单/文档敏感测试 172/172 |
| v4.6 工业看板 | ✅ 完成 | 属性白名单 +19 项（`ControlPropertyWhitelistTests` 4/4）；15 个工业工程看板化构建 15/15 通过；全量 1018/1033 |
| 全量回归 | 1018/1033 | 15 项网络回环环境性失败；余全部通过 |

---

## 九、风险与已知边界

1. **网络回环测试偶发超时**：并行执行时 UDP / TCP / HTTP / MQTT / WebSocket / Modbus 用例随机超时；串行 `verification-temp/serial.runsettings` 稳定。阶段 44 专项治理。
2. **用户副本同版本复用**：`LearningSampleStore` 对同版本直接复用旧副本；内置案例修复必须递增版本，并对已打开副本定点修补（阶段 27.4）。
3. **`forms/*.json` 尺寸保护**：不改既有窗体 JSON；新能力用新工程或追加子窗；修改需版本递增并说明。
4. **EPL 无剪贴板 / 拖拽 / Toast API**：阶段 35 以「模拟 + 边界说明」交付，真实系统集成指向 C# 路径，不虚报。
5. **多窗体全局唯一命名**：子程序名、控件名全局唯一，用中文主题前缀降低冲突。
6. **生成代码必须实际运行验证**：设计器事件绑定、滚动条、STA 等问题只在运行时暴露；工作台每个子窗至少做一次真实构建 + 部署宿主复验。
7. **界面数量体量**：阶段 33–43 共新增 10 个工作台 + Basics 扩展，合计 **58 个新子窗**（6+6+6+8+6+6+5+5+5+1+4），必须用 `epl_workbench_lib.py` + 生成脚本批量生成并交叉校验，避免手写遗漏。
8. **测试基线会增长**：每阶段新增专项测试后，全量基线随之上升；以“不低于阶段起点”为准，不在计划书里写死未来数字。
9. **测试宿主沙箱限制（已定性）**：本机 DSH 沙箱下 `%TEMP%` 写入被拒（指向 `verification-temp\tmp` 规避）；15 项 HttpListener 网络用例失败——三路探针证实：本进程与 `powershell.exe` 子进程可启动 HttpListener，仅 `dotnet` 子进程报「句柄无效」（沙箱阻断 dotnet 子进程访问 http.sys）。复现工程：`verification-temp/probe-listener/`。网络用例需在非沙箱会话复验，不可据此误判代码回归。
10. **受限环境启动时文档目录不可写（v4.5 已缓解）**：从沙箱 / 安全软件拦截的环境启动 EplStudio 时，`Documents\EplStudio\Samples` 的目录创建会被拒，表现为打开教学案例报 `Access to the path '...installing-<guid>' is denied`。v4.5 已加三层可写位置回退（文档 → 本地应用数据 → 应用目录 `UserSamples`）并清理残留安装目录；若三层都不可写，错误信息会列出已尝试路径并提示从桌面直接启动。

### 9.1 开放问题（阶段内确认，不阻塞开工）

| # | 问题 | 影响 | 建议默认 |
|---|---|---|---|
| 1 | 视觉帧预览用什么资源 | 是否内置 PNG / 占位框 | 先用 Border + TextBlock 占位，PNG 后续补 |
| 2 | 托盘演示是否影响关闭行为 | 可能导致窗口消失 | 演示后立即恢复默认，不启用「关闭时隐藏到托盘」 |
| 3 | 报表导出路径 | 文件副作用 | 用户保存对话框；取消不写文件 |
| 4 | 边界工作台数据来源 | 维护成本 | 手写固化到 `main.e`，不在运行期读文档 |
| 5 | 原生 API 白名单 | 安全 | 只读 kernel32 少数函数，不加载第三方 DLL |
| 6 | 新菜单组形态 | 可能影响菜单测试 | 新建 A / B 两组，不改既有 Header |
| 7 | 工作台窗口尺寸 | 布局一致性 | 沿用 1000×720 固定画布 |
| 8 | 是否保留 CapabilitySuite 文本窗 | 教学入口重复 | 保留为速查，不删除 |

### 9.2 本计划完成判据

1. 阶段 33–43 全部验收；阶段 44 代码项全部落地（缺陷修复 + 动态端口 + 串行 collection），终验因沙箱限制待非沙箱会话（非代码未完成）；
2. 每个新增能力都有工作台 + README + 专项测试 + 菜单 + 文档 + 版本同步；
3. 控制台-only 教学只剩「四类例外」，其余均标注「界面版见 XxxSuiteWorkbench」；
4. 全量 `EplStudio.Tests` 在串行 runsettings 下除 15 项环境性网络用例失败外全部通过；部署宿主复验通过；
5. 计划书「七」33–43 全部勾选、「八.2」记录完整。

---

## 十、工业界面看板化（2026-12-07）

### 10.1 范围

| 类别 | 案例 | 形态 |
|---|---|---|
| 工业业务工作台 | `EplIndustrialBusinessSuiteWorkbench`（MainForm + OeeLab / QualityLab / EnergyLab / TrendLab / TraceLab） | 6 窗统一看板 |
| 工业单窗 A | `IndustrialOeeAndonDemo`、`IndustrialEnergyMonitoringDemo`、`IndustrialHistorianDemo`、`IndustrialSpcQualityDemo`、`IndustrialRecipeBatchTraceDemo`、`IndustrialWorkOrderQualityLab`、`IndustrialAlarmEventDemo` | 单窗看板 |
| 工业单窗 B | `IndustrialMaintenanceWorkOrderDemo`、`IndustrialOperatorConsole`、`IndustrialMimicPanel`、`IndustrialMultiWindowSolution`（5 窗）、`InspectionPlannerDemo`、`TemperaturePressureTrend`、`DeviceParameterAssistant` | 单窗看板 |

### 10.2 属性白名单扩展（语言层）

`CSharpTranspiler` 的 `Epl_GetControlProperty` / `Epl_SetControlProperty` 新增：

| 属性 | 读取 | 写入校验 |
|---|---|---|
| `Width` / `Height`（宽度 / 高度） | 是 | 0–100000 |
| `Opacity`（透明度） | 是 | 0–1 |
| `FontSize` / `FontWeight`（字号 / 字重） | 是 | 6–200；Normal/Bold/SemiBold/Light/Thin |
| `Minimum` / `Maximum` | 是 | 自动保证 最小 ≤ 最大 |
| `IsReadOnly` | 是 | TextBox 系 / DataGrid |
| `Visibility`（可见性） | 是 | Visible/Hidden/Collapsed |
| `Background` / `Foreground`（背景 / 前景） | 是 | 颜色字符串；Border 仅背景 |
| `BorderBrush` / `BorderThickness`（边框颜色 / 粗细） | 边框颜色可读 | 颜色字符串；粗细 1/2/4 个数值 |
| `ItemsSource`（数据源） | 是 | 可枚举集合或 空值；ComboBox/ListBox/ListView/DataGrid |

辅助函数：`Epl_GetFontWeight` / `Epl_ParseFontWeight` / `Epl_ValidateLength` / `Epl_ValidateOpacity` / `Epl_ValidateFontSize` / `Epl_ParseVisibility` / `Epl_ParseThickness`。
中文别名在 `NormalizeControlProperty` 中逐项映射；`ValidateVisualControlMember` 按控件类型放行，非法属性编译期报错。
规范文档：`docs/语言规范.md`「看板布局与外观属性」、`docs/窗体设计器控件属性.md` 顶部说明；回归测试：`ControlPropertyWhitelistTests`（4/4）。

### 10.3 看板布局规范

见 `verification-temp/dashboard_style_guide.md`：1180×860 统一画布；标题 + 状态灯 + 说明；KPI 卡片行（Border 卡片 + 30px 大数字）；输入区 / 趋势图 / 进度条分区；记录表 / 日志输出；状态栏。卡片 Border 必须排在 `Controls` 数组最前（z 序底层）；配色：卡片 `#FFFFFFFF`、边框 `#FFE4E7EC`、正常 `#FF1B7F3A`、警告 `#FFB54708`、异常 `#FFB42318`。

### 10.4 约束与验收

- 保留全部既有控件名、事件处理器名与业务规则（测试会断言工业案例的表格/筛选/按钮处理器）；
- 版本递增（单窗 +0.0.1，多窗 +0.1.0），用户旧副本自动获得新副本；
- 每个案例真实编译宿主构建 `Ok=true`、0 错误 0 警告；
- 属性驱动点写入 README「布局（工业看板）」小节；
- 不改 `MainWindow.xaml`、`docs/`、`src/`、测试与其他 sample。

**验收结果（2026-12-07）**：15 个工业工程（1 个工作台 + 14 个单窗案例）**15/15 构建通过（0 错误 0 警告）**；工作台 6 窗统一 1180×860，单窗案例窗口扩到 1180 宽；状态灯/KPI/进度条/趋势图/记录表/日志区全部就位，属性驱动代码集中在看板刷新子程序，由既有处理器调用；业务规则与错误文案零改动（工业工作台 6 个 `.e` 与旧版逐字面量对比 0 移除）。全量 `EplStudio.Tests` **1018/1033**（新增 4 项属性白名单测试全过；其余 15 项为网络回环环境失败）。

### 10.5 通信设备案例属性联动补齐（2026-12-07）

「教学案例 → 工业通讯与设备」7 个案例的 README 均承诺"运行时属性联动"，但部分案例代码并未落地。本轮按既有范式（`CanBusDemo` / `SerialPortDemo`）补齐属性调用，并修复 3 类真实缺陷：

| 案例 | 版本 | 补齐内容 |
|---|---|---|
| `SiemensOpcUa` | 1.0.1 → 1.0.2 | 连接 / 断开 / 模拟服务按钮 `IsEnabled` 启停、`端点输入` 可编辑性、`连接状态.Foreground` 状态色；修复 `更新统计()` 多余的 `{{ }}` 花括号 |
| `MqttTestBench` | 1.0.0 → 1.0.1 | 新增 `启用客户端操作()` / `禁用客户端操作()`：连接前后统一控制发布 / 读取 / RPC / 文件 / 订阅按钮与输入框；`Broker状态` / `客户端状态` 状态色随连接与错误切换 |
| `EtherNetIPLoopback` | 2.2.0 → 2.2.1 | **修复 `已连接` 标记未随连接/断开更新**（原缺陷使 `轮询读取` 永远不读）；连接 / 断开 / 写入授权按钮与 `自动轮询` 启停、状态色 |
| `ModbusTestBench` | 1.2.0 → 1.2.1 | 新增 `启用通讯操作()` / `禁用通讯操作()`：连接前后统一控制读 / 写 / 批量 / 轮询 / 关闭按钮；`WriteAuthorization` 随连接态启停；状态色 |
| `OmronFinsDemo` | 1.0.8 → 1.0.9 | 连接 / 断开后按钮与 `写入授权` 启停、`操作状态` / `写入结果` 状态色；保留原有 UDP/TCP 参数运行时赋值 |
| `SerialPortDemo` / `CanBusDemo` | 不变 | 原本已完整（参数应用、按钮启停、状态色），本轮仅交叉核对 |

**验证**：7/7 真实编译宿主构建 `Ok=true`、0 警告；受影响 6 个测试类 18/18（唯一失败为既有 ACL 权限用例，非本轮改动）；全量 **1032/1033**；App 构建 0 错误 0 警告；部署目录 5 个案例版本已同步。

**经验**：README 声明的"属性联动"不能当作已实现——必须有代码引用才生效；跨案例排查用脚本交叉核对"窗体参数控件 × 代码引用"，比逐个人工读更可靠。

## 十一、内存安全、补全中文化与控件名中文化（2026-12-07）

**背景**：用户在实际使用中触发 `System.OutOfMemoryException`（`PresentationCore` / `DUCE.Channel.SyncFlush` / `HwndTarget.UpdateWindowPos`），另要求工业通讯案例的属性代码、悬停解释与代码补全全面中文化。

### 11.1 渲染层 OOM 修复

- 根因：`ImageFilePreviewImage` 以 `Width = 像素宽 × 缩放`（上限 8×）渲染，4000×3000 的图片放大后可达 32000×24000 渲染表面；`BitmapCacheOption.OnLoad` 还把全部动画帧解码进内存。窗口尺寸变化时 `UpdateWindowPos` 触发 `SyncFlush` 申请大表面而 OOM。
- 新增 `src/EplStudio.App/Preview/ImagePreviewBudget.cs`（纯函数规则层）：解码像素预算 2400 万 / 单边 6000，渲染像素预算 400 万 / 单边 4096，帧上限 64；`PlanDecode` / `ClampZoom` / `ClampRenderSize` / `FrameLimit`。
- 图片预览改为延迟探测尺寸 → 超限走 `DecodePixelWidth` 受限解码且只保留一帧；缩放与渲染宽高双重收敛；状态栏显示缩减说明。
- 输出面板：`OutputBox` / `ConsoleOutputBox` 关闭 `IsUndoEnabled`，追加超过 30 万字符时按整行裁剪到 70%；清空时重置计数。
- 设计器画布移除 `DropShadowEffect`（模糊阴影每次重排都申请中间渲染表面），改用描边保留层次。
- `App.xaml.cs` 注册 `DispatcherUnhandledException` / `UnhandledException`：捕获 OOM 后调用 `MainWindow.ReleaseMemory()` 释放图片帧与超长输出、强制压缩 GC、给出保存提示并标记已处理，避免直接崩溃。

### 11.2 代码补全与悬停完善

- 修复 `GetComponentMemberCompletionEntries` 中 **Modbus 双分支**：第一个分支 `yield break` 使 17 个读写寄存器/线圈方法补全永远不可见；已合并为单分支。
- 新增 `BilingualPropertyEntries` 双语补全生成器：中文匹配词 + 英文属性名两条，中文条目插入的仍是英文属性名，保证补全后可直接编译。
- 属性白名单补全覆盖：CIP 6/6、SerialPort 16/16、CAN 9/9、MQTT 18/18、OPC UA 7/7、Omron FINS 8/8；补齐了原先缺失的 CIP `RemoteAddress/Port/TimeoutMs/BoolAsInt/AllowWrites/IsConnected`、串口 12 项、CAN `ReadTimeoutMs/IsOpen`、MQTT `Username/Password`、OPC UA 5 项。
- 悬停解释：组件成员匹配从只看英文 `InsertionText` 改为同时比较 `InsertionText`、`MatchText`、`DisplayText`，中文属性/方法名悬停可得到中文说明；签名提示同样支持三种匹配。
- 新增 `verification-temp/verify_completion_coverage.py`：自动核对属性白名单补全覆盖率、Modbus 分支唯一性、7 案例控件名引用一致性，结果 **OK**。

### 11.3 控件名中文化

- `ModbusTestBench`：`HostInput`→`目标地址输入`、`PortInput`→`端口输入`、`WriteAuthorization`→`写入授权`、`TransportInput`→`传输方式输入` 等 15 项。
- `MqttTestBench`：`BrokerHostInput`→`代理地址输入`、`ClientIdInput`→`客户端标识输入`、`PublishTopicInput`→`发布主题输入` 等 7 项。
- 同步 `.e` 代码与 `ModbusSampleTests` / `MqttSampleTests` / `IndustrialEndpointParameterTests` 断言；通信组件实例名（ModbusClient、MqttBroker 等）保留英文以兼容转译器。

### 11.4 验证与踩坑

- App 构建：**0 错误 0 警告**（低内存模式 `-m:1 -p:UseSharedCompilation=false`）。
- 针对性测试 **20/20**；全量 **1050/1051**（唯一失败 `FallsBackToNextRootWhenPrimaryRootIsNotWritable` 为既有 ACL 权限用例，与改动无关）；7 个工业案例真实编译 **7/7**；部署目录样例已同步。
- 踩坑：`string.Split('(', ' ', StringSplitOptions.TrimEntries)` 会编译失败（多字符分隔必须显式传 `char[]`）；`PlanDecode` 用 `Math.Round` 会因四舍五入略微超出像素预算，改为 `Math.Floor`；本机页面文件耗尽时 Roslyn 自身抛 OOM（`csc.exe` exit 5），需低内存构建参数；`testhost.exe` 每次带 build 的测试都会被重新复制，需改名让 vstest 回退 `dotnet exec`。

## 十二、中文属性别名、代码优先与定时器代码设置（2026-12-07）

**需求**：工业通讯案例的属性 IP、端口等以代码为主；定时器间隔可直接写代码；属性改成“地址 / 端口”等中文写法，并更新悬停说明。

### 12.1 转译器：按组件类型的中文属性别名

- 新增 `NormalizeComponentProperty(type, property)`：在 `NormalizeControlProperty` 之后、白名单校验之前按组件类型二次映射。
  - CIP / Modbus：`地址`→`RemoteAddress`，`端口`→`Port`，`超时`→`TimeoutMs`。
  - Omron FINS：`地址`→`RemoteAddress`，`端口`→`RemotePort`，`超时`→`TimeoutMs`。
  - MQTT：`地址`→`Host`（不是 RemoteAddress），`端口`→`Port`。
  - OPC UA：`地址`→`EndpointUrl`；TCP 客户端：`地址`→`RemoteAddress`。
  - 定时器：`时间` / `间隔毫秒` / `触发间隔`→`Interval`。
  - 串口：`波特率` 从全局 CAN 的 `BitrateKbps` 纠正回 `BaudRate`。
- 同名词在不同组件含义不同，必须结合类型判断；中文别名与英文原名都可用。
- **代码优先**：代码赋值转译发生在组件创建之后，始终覆盖设计器属性面板中的初始值；新增测试 `CodeAssignmentTakesPrecedenceOverDesignerProperties` 校验生成顺序。

### 12.2 案例代码与 IDE 提示

- 5 个案例的 IP / 端口 / 超时赋值改为中文写法：`PLC.地址`、`ModbusClient.端口`、`MqttClient.地址`、`FinsUdp.端口`、`SiemensUa.地址` 等，共 32 处。
- 定时器补全增加中文匹配词：`启动` / `停止` / `间隔` / `时间` / `是否运行`；说明中明确“代码设置优先于属性面板”。
- 工业组件补全增加通用简写条目 `地址` / `端口`；悬停解释同步覆盖中文写法。
- 7 个案例 README 增加“中文属性写法与代码优先”或“定时器间隔可用代码设置”小节。

### 12.3 验证

- `ComponentChinesePropertyTests` **7/7**：CIP / Modbus / MQTT / Omron / OPC UA 中文别名映射、定时器间隔赋值（含复合赋值）、代码优先顺序。
- 7 个工业案例真实编译 **7/7**，0 警告；全量 **1057/1058**（唯一失败为既有 ACL 权限用例）。
- 案例源码中英文属性断言已同步为中文写法。

### 12.4 部署提醒

- 本次部署目录的 `EplStudio.App.dll` / `EplStudio.Language.dll` 被正在运行的 IDE 与 Visual Studio 锁定，无法覆盖；编译器宿主目录的 `EplStudio.Language.dll` 已单独更新，所以 7 个案例的中文属性写法可正常编译。
- 要让 IDE 内的补全与悬停也显示新内容，请先关闭 EplStudio.App 与 Visual Studio，再执行一次 `dotnet build src/EplStudio.App/EplStudio.App.csproj`。

## 附 A：T01–T33 处置表（v3 已完成归档）

> 原清单 1684 行 → 33 个主题块；A 已覆盖 / B 补语言 / C 教学边界 / D C# 专属不实现。本轮不再重做，保留作检索。

| 编号 | 主题块 | 原清单行 | 处置 | EPL 现状 / 本轮交付 | 验收 |
|---|---|---|---|---|---|
| T01 | 基础数据类型与数值转换 | 1–35 | **A + B** | 类型别名 / 运算符 / Parse / TryParse / Convert 已支持；`数学.*` 与 `转换.*` 中文别名已补 | 探针断言 + 案例 |
| T02 | 条件判断 if / else / switch / 三元 | 37–72 | **A** | `EplSyntaxLessons` 第 1–3 课、`EplCapabilitySuiteWorkbench` | 既有回归 |
| T03 | 循环 for / while / do-while / foreach | 74–94 | **A** | `EplSyntaxLessons` 第 3–5 课 | 既有回归 |
| T04 | 数组 | 96–111 | **B** | 数组创建 / 索引 / Length 已支持；`数组.排序/反转/查找位置/查找/存在` 已补 | 探针断言 + 案例 |
| T05 | List 列表 | 113–127 | **B** | `列表<>` 类型与方法透传已支持；中文别名已补 | 探针断言 + 案例 |
| T06 | 其他集合 Dictionary / HashSet / Queue / Stack | 129–148 | **B** | `字典<>` / `集合<>` / `队列<>` / `堆栈<>` 与集合实例中文方法已支持 | 探针断言 + 案例 |
| T07 | 方法 / 参数 / 返回值 / 重载 / 递归 | 150–173 | **A + C** | 子程序 / 返回值 / 递归已支持；`out`/`ref`/`in`/可选参数/命名参数/重载不支持，写入边界 | 复核 + 边界说明 |
| T08 | 类与面向对象 | 175–204 | **C** | `EplOopTypesLab` 覆盖类 / 结构体 / 枚举 / 接口 / 自动属性 / 索引器；构造函数 / 继承重写 / 多态为边界 | 既有案例 |
| T09 | 异常处理 | 206–230 | **A** | `EplExceptionHandlingLab` 覆盖 typed catch 白名单、`最后`、日志定位 | 既有回归 |
| T10 | 文件与目录 IO | 232–265 | **A** | `文件/目录/路径` 静态映射与中文别名；多窗口工作台覆盖 | 既有回归 |
| T11 | 委托 delegate / Action / Func | 267–278 | **D** | EPL 不支持自定义委托类型，走 C# 路径 | 边界清单 |
| T12 | 事件 event | 280–287 | **C** | EPL 走窗体设计器事件契约（code-behind），非 C# `event` | 既有案例 |
| T13 | LINQ | 289–327 | **D** | 规范明确不支持；`EplCapabilityBoundaryLab` 已说明 | 边界清单 |
| T14 | 泛型 | 329–359 | **C** | 支持**使用** `列表<>`/`字典<>`/`集合<>`；不支持泛型定义 / 约束 → C# | 边界清单 |
| T15 | 多线程与并发 | 361–393 | **A + C** | `EplThreadingLab` 覆盖 Thread / Timer；Task / lock / 并发集合走 C# | 既有回归 |
| T16 | async / await | 395–429 | **D** | 规范明确不支持；边界案例已有 | 边界清单 |
| T17 | XAML / WPF / MVVM | 431–490 | **C** | EPL 用窗体设计器 JSON，不是 XAML；C# 设计器案例覆盖 MVVM | 既有案例 |
| T18 | 配置 / DI / 主机 / 日志 | 492–572 | **D** | C# 专属（ASP.NET Core Host / DI） | 边界清单 |
| T19 | EF Core | 574–672 | **D** | C# 专属；`OrmComparison`、`EfCoreMigrationsLab` 已有 | 边界清单 |
| T20 | HTTP 客户端与 Web API | 674–763 | **D** | C# 专属；Web / SignalR 案例已有 | 边界清单 |
| T21 | JWT 认证授权 | 765–827 | **D** | C# 专属；`SecurityByDesignLab` 已有 | 边界清单 |
| T22 | 日志 | 829–851 | **D** | C# 专属；`DiagnosticsAndPerformanceLab` 已有 | 边界清单 |
| T23 | 全局异常 | 853–877 | **D** | C# 专属中间件 | 边界清单 |
| T24 | Swagger | 879–909 | **D** | C# 专属 | 边界清单 |
| T25 | 单元测试 | 911–995 | **D / C** | xUnit 属 C#；EPL 侧有 `EplCaseSelfTestLab` 的 `[通过]` / `--all` 约定 | 既有案例 |
| T26 | 设计模式与 SOLID | 997–1039 | **D / C** | `DesignPatternsLab` 已有；EPL 侧在能力边界案例说明 | 既有案例 |
| T27 | 构建 / 发布 / 部署 / 容器 | 1041–1124 | **D** | `PackagingAndCiLab` 已有 | 边界清单 |
| T28 | 性能优化 | 1126–1214 | **D** | `DiagnosticsAndPerformanceLab` 已有 | 边界清单 |
| T29 | 安全 | 1216–1307 | **D** | `SecurityByDesignLab` 已有 | 边界清单 |
| T30 | 调试与排查 | 1309–1393 | **C** | `EplCompileErrorClinic` 覆盖真实编译错误；VS 调试走 C# | 既有案例 |
| T31 | 项目结构与分层 | 1395–1484 | **D** | 工程实践，非语言能力 | 边界清单 |
| T32 | Git 版本管理 | 1486–1573 | **D** | 工程实践，非语言能力；不实现 | 边界清单 |
| T33 | 常见坑与核心准则 | 1575–1684 | **C** | `EplCompileErrorClinic` + 边界案例已覆盖 | 对照表 |

**统计**：A/已覆盖 8 块；B/补语言能力 4 块（T01 部分、T04、T05、T06）；C/教学与边界说明 8 块；D/C# 专属不实现 16 块（含 D/C 混合）。

## 附 B：常见坑 → EPL 处置（T33 映射）

| 清单里的常见坑 / 核心准则 | EPL 对应能力或处置 |
|---|---|
| 空引用、未判断对象是否为空 | `文本.判空` / `判空白`、`??`、`?.`；强类型 `文本` 初始化器保证非 null |
| 类型转换直接强转报错、`TryParse` 优先 | `整数.TryParse` / `小数.TryParse` / `转换.*`；`Parse` 只在格式确定时使用 |
| 下标越界、长度不是最大下标 | 数组 `Length` / `[i]`；先判长度再取下标（`数组工具Lab`） |
| 遍历删除集合报错（应倒序或复制） | `按位置移除(下标)`；`遍历` 适合只读，删除先记下标 |
| 字符串不可变、频繁拼接 | 插值 `$""` / `文本.拼接` / `文本.连接`；EPL 不暴露 `StringBuilder` |
| `First` 无数据抛异常、`FirstOrDefault` 更安全 | EPL 无 LINQ；先判 `表.数量`，再取 `[0]`（`列表操作Lab`） |
| 装箱 / 值类型与引用类型 | `列表<整数>` 等泛型集合减少装箱；支持泛型**使用**，不支持泛型定义 |
| LINQ 延迟执行、重复枚举 | EPL 不支持 LINQ，走 C# 路径 |
| N+1 查询、`Include`/`AsNoTracking` | EF Core 属 C# 路径，EPL 不实现 |
| `.Result` / `.Wait()` 死锁、`async void` | EPL 线程用 `t.启动()` / `t.等待()` / `线程休眠`；`async-await` 不支持 |
| 锁、死锁、竞态、静态变量共享 | `EplThreadingLab` 讲边界；并发集合 / `lock` 走 C# |
| 时区、本地时间、UTC、格式化 | `带时区时间` / `转本地时间` / `转UTC时间` / `ToString("yyyy-MM-dd HH:mm:ss")` |
| 路径拼接、权限不足、文件占用、编码错误、大文件全读 | `路径.合并` / `编码.UTF8` / `文件.*`；大文件用流式，案例明确标注 |
| 空 catch、吞掉错误、只抓 Exception、不记录日志 | `EplExceptionHandlingLab`：typed catch 白名单、`最后`、`%LOCALAPPDATA%\EplStudio\Logs` |
| SQL 拼接、注入风险、事务遗漏 | 参数化查询（数据库案例）；EPL 不实现 EF Core |
| HTTP 频繁新建客户端、超时缺失、未处理失败 | 网络工作台讲退避与超时；`HttpClient` 工厂走 C# |
| JWT 存放敏感信息、401/403 | C# 路径（`SecurityByDesignLab`） |
| 提交 bin/obj、提交密钥、改写公共历史 | Git 属工程实践，EPL 不实现；写入语言规范第 7 节归档 |
| 打印密码、堆栈暴露给前端、过早优化、过度设计 | C# 路径（安全 / 性能 / 设计模式案例）与 `EplCapabilityBoundaryLab` |

## 附 C：历史阶段踩坑备忘（EPL 边界清单）

> 摘自 v3 阶段 9、22–32 的真实踩坑；新工作台开工前扫一遍，避免重复。

**语法与转译**

1. `返回` 是关键字，不能当变量名（`日期时间 返回 = …` 报 EPL1001）。
2. `且` 不是逻辑与；EPL 用 `&&` / `||`。
3. `x < 函数调用()` 会被当作泛型尖括号；先存中间变量再比较。
4. 成员方法调用后不能链式再调用（`取译文(...).Contains(...)` 报 EPL1001）；先赋中间变量。
5. `日期时间.当前.ToString(...)` 链式访问不支持；先取得实例再调用。
6. `文本` 类型不放行实例 `Replace`；改用 `文本.格式化` 拼接。
7. 子程序参数不能写类型声明（`子程序 记录(值)`，不是 `记录(文本 值)`）。
8. `返回 表达式` 不支持复杂比较与链式调用；先存 `逻辑 结果 = …` 再返回。

**窗体与控件**

9. 多窗体合并为一个程序：子程序名、控件名必须全局唯一。
10. 子窗使用 `main.e` 的静态变量必须 `引用 main;`；窗体级计数变量必须在 `main.e` 用 `静态变量` 声明。
11. `设置控件文本` 的字符串参数编译期不校验控件是否存在；必须做「代码页引用控件名 ↔ 窗体 JSON」交叉校验（阶段 27.3/27.4）。
12. `CheckBox` 用 `ClickHandler`；`ChangedHandler` 属文件监视控件，勾选框用它会报 EPL3001。
13. `TextBlock` 不是 `Control`；运行时改色 helper 需独立 `is TextBlock` 分支。
14. `GroupBox` 子控件坐标是**组内相对坐标**；子控件 `Y + Height` 不得超过组高 − 34；容器必须先于子控件声明。
15. `Button` 事件在生成器里绑 `Click`，不是 `MouseLeftButtonUp`（后者被类处理器标记 Handled）。

**控制台与案例**

16. 控制台模式静态变量不能直接调 `.Length` / `.Contains`；先拷贝到局部 `文本` 变量。
17. 自测输出出现 `[失败]` 字样（如 `失败=0`）会被门禁误判；汇总行改为「未通过 N 项」。
18. 中文数字不是连续码位；序号必须查表。
19. 预发布版本 `1.2.0-rc.1` 的第三段直接 `整数.Parse` 会抛 FormatException；先 `IndexOf("-")` 截取数字段再 `TryParse`。

**工程与版本**

20. 课程版本升级必须同步 5 处测试断言（Basics / DateTime / MultiWindow / NewCurriculum / String，见 3.4）。
21. 同版本用户副本会被复用而不覆盖；修复必须递增案例版本，并对已打开副本定点修补（先备份）。
22. `forms/*.json` 不改，保护学员自定义窗口尺寸；新能力用新工程或追加子窗。
23. 一键发布等主程序能力用 `async void` + `Task.Run` 调 dotnet CLI；产物自检测用规则层，不信任退出码。
24. SDK 自动包含 `.resx`；手写 `<EmbeddedResource>` 会触发 NETSDK1022。
25. WPF 项目隐式 using 不含 `System.IO`；`LanguageService` 需显式 `using System.IO;`。
26. 窗体 JSON 的 `Items` 用 `;` 分隔（`ParseItems` 按 `;` 拆分），不是 `|`；用 `|` 会让下拉/列表只剩一项且不报错（阶段 33–43 批量生成时统一踩中并修正）。
27. `Process.GetProcesses()` 在 Windows 会返回空闲伪进程（PID 0，指标全部 -1）；进程快照类 API 必须显式排除，否则「按名排序取前 N」在进程较少的环境会把它带进结果（阶段 44 修复）。
28. EPL 标识符（窗体名 / 方法名）不能含空格；计划书里的 `HTML 预览Lab` 等显示名落盘为 `HTML预览Lab`。

## 附 D：文件与版本索引

| 类别 | 位置 |
|---|---|
| 本计划书 | `docs/ELP完善计划书.md`（v4.1） |
| 历史归档 | `docs/archive/ELP完善计划书-v3.md`（v3 原文，阶段 0–32） |
| 语言规范 | `docs/语言规范.md` |
| 案例索引 | `samples/README.md` |
| 课程 | `samples/ProgrammingFundamentalsCourse/`（当前版本 `1.8.0`） |
| 菜单 | `src/EplStudio.App/MainWindow.xaml` |
| 转译器 | `src/EplStudio.Language/Transpiler/CSharpTranspiler.cs` |
| 测试 | `src/EplStudio.Tests/`（阶段 33–43 后 1033 项；本机沙箱 1018 通过） |
| 生成库 | `verification-temp/epl_workbench_lib.py`（新增工作台统一 helpers） |
| 验证脚本 | `verification-temp/`（生成 / 探针 / 构建 / 串行 runsettings） |
| 沙箱复现工程 | `verification-temp/probe-listener/`（阶段 44 HttpListener 环境证据） |
| 用户副本备份 | `verification-temp/backup_user_readme_pointers/`（v4.3 定点修补前） |
| 部署目录 | `bin/Debug/net8.0-windows/`（samples / compilerhost） |

## 附 E：历史阶段编号索引（v3 → v4）

> 其他文档、测试与菜单文案仍引用 v3 的「第 N 阶段」；本表给出编号、交付摘要与位置。完整记录见 `docs/archive/ELP完善计划书-v3.md`。
> C# 学习路线的「第 12/15 阶段」属 C# 独立路径（见 `samples/ProgrammingFundamentalsCourse/CSharp学习路线.md`），不在本计划范围。

| 阶段 | 交付摘要 | 位置 |
|---|---|---|
| 0–5 | 盘点 / P0 语言补齐 / 复核 / 边界 / 重规划 | v3 §三–§八 |
| 16 | 12 个 EPL 语言能力案例（语法 / 类型 / 异常 / 线程 / 正则 / 报表 / 指针 / 运行时 / 自测 / 边界 / 门诊 / 属性） | 课程 README 第 16 阶段；`EplCapabilitySuiteWorkbench` |
| 17 | 7 个多窗口综合工作台（68 案例归并） | 课程 README 第 17 阶段；`EplMultiWindowSuiteTests` |
| 18 | 字符串能力工作台 | 课程 README 第 18 阶段；`EplStringSuiteWorkbench` |
| 19 | 时间与日期工作台 | 课程 README 第 19 阶段；`EplDateTimeSuiteWorkbench` |
| 20 | 数值、数学与集合工作台 | 课程 README 第 20 阶段；`EplBasicsSuiteWorkbench` |
| 21 | 窗口流与传值：`弹出询问` / `弹出确认` / `弹出警告` / `弹出错误` / `弹出提示`、MessageBox 枚举直通、跨窗调用 | v3 §九（第 21 阶段）；`EplWindowFlowSuiteWorkbench` |
| 22 | 选择与输入控件七种控件 | v3 §第 22；`EplControlsSuiteWorkbench` |
| 23 | 工业 7 案例运行时增强 | v3 §第 23 |
| 24 | 工业 6 案例 UI 布局重排 | v3 §第 24 |
| 25–27 | 多语言 C# 课程 + EPL 双版本 | v3 §第 25–27 |
| 28 | 程序更新与版本管理（控制台 6 课） | v3 §第 28；待阶段 33 界面化 |
| 29 | 相机视觉通信（控制台 6 课） | v3 §第 29；待阶段 34 |
| 30 | 桌面交互能力（控制台 6 课） | v3 §第 30；待阶段 35 |
| 31 | 发布与运维一体化（IDE 菜单） | v3 §第 31 |
| 32 | 架构规范分层模板 | v3 §第 32 |
