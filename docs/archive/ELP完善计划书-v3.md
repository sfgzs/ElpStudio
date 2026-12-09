# EPL 完善计划书

> **来源**：附件《ELP完善计划书.txt》——一份 1684 行的「C# 整套基础知识点清单」，末尾标注「整套基础结束」。原件已归档到 `verification-temp/plan/ELP完善计划书.txt`。
> **名词**：附件标题写作 ELP，本软件中文编程语言的正式名称为 **EPL**，本计划书统一用 EPL。
> **建立日期**：2026-12-06　|　**当前版本**：v3（第 1–32 阶段已完成并归档；本轮新增「界面优先」原则、路线图 33–39 界面化改写、第十节「界面化补齐清单」）
> **用法**：本计划书按阶段推进；每完成一步就在「六、本轮执行步骤」勾选并到「七、验证记录」登记结果；全部收尾后重写「三、进度总览」与「八、重新规划」。**下一轮开工前先读「十、界面化补齐清单」**——EPL 侧新增能力一律以多窗口工作台为第一交付形态。

---

## 一、目标与原则

把一份**散乱的 C# 知识点清单**转成一份**可执行、可核对、可追溯**的 EPL 完善计划，并按进度真实推进：

1. **先归类，再动手**：33 个主题块逐块判定处置方式，避免把 C# 生态能力错误地塞进 EPL 语言。
2. **只补 EPL 语言子集该有的能力**：数值、数学、数组、集合这类基础语言能力才在转译器里实现；LINQ、泛型定义、`async-await`、EF Core、ASP.NET、JWT、Docker、Git 等保持既有边界，走 C# 独立学习路径。
3. **能力 = 转译器 + 案例 + 规范 + 测试**：每补一项能力，四件套一起落地，并用真实编译宿主构建验证，不写"纸面能力"。
4. **不破坏既有成果**：不删除、不物理合并原案例目录；不改 `forms/*.json`（保护学习者在设计器里调过的窗口尺寸）；新增/修复样例必须升课程版本才能覆盖旧副本。
5. **每完成一步就标记**：计划书是活文档，进度与验证结果同步写回。
6. **界面优先（本轮起的新增项）**：EPL 侧新增能力一律以**多窗口工作台**为第一交付形态，控制台分课退为可脚本化自测的补充形态。判定口径：
   - **默认交付** = 1 个工作台（总览窗 + 各子窗，统一「输入 → 校验 → 处理 → 输出 → 边界说明」五段式）+ 真实控件联动（点击/选择/拖拽/输入即时反馈）。
   - **控制台分课**只在两种情况保留：① 需要可脚本化 `--all` 回归断言的纯规则层；② 工作台窗体里无法用控件表达的边界分支。控制台案例 README 顶部须注明「界面版见 `XxxSuiteWorkbench`」。
   - **已完成的控制台-only 阶段（28/29/30）不重写历史**，改为在「十、界面化补齐」登记待补工作台，下一轮按界面形态补齐。

## 二、处置分类

| 标记 | 含义 | 判定依据 | 交付形态 |
|---|---|---|---|
| **A** | 已覆盖 | 转译器已支持且已有 EPL 教学案例 | 复核并标记，不重复开工 |
| **B** | 本轮补语言能力 | 属 EPL 基础语言子集、当前确实缺失 | 改 `CSharpTranspiler.cs` + 探针 + 案例 + 规范 + 测试 |
| **C** | 教学 / 边界说明 | EPL 用不同机制实现，或需明确"不支持" | 案例 README、能力边界对照、规范说明 |
| **D** | C# 专属，不实现 | 框架/生态/工程实践，非语言能力 | 指向既有 C# 案例，纳入边界清单，EPL 不实现 |

**关键决策**：清单后 2/3（T11 委托、T13 LINQ、T16 async、T17–T29、T31–T32）是 .NET 生态与工程实践，不是 EPL 这门教学子集语言该承载的能力。强行实现会破坏语言一致性，也与 `docs/语言规范.md` 第 7 节既有边界冲突。因此统一判为 **D/C**，保留 C# 独立路径（该路径已有 Web、数据库、工业、并发、测试、设计模式、安全、打包 CI 等 40+ 案例）。

## 三、进度总览

| 阶段 | 范围 | 状态 | 完成度 |
|---|---|---|---|
| 阶段 0　盘点 | 转译器 / 规范 / 案例 / 菜单 / 版本全量盘点 | ✅ 已完成 | 100% |
| 阶段 1　P0 语言补齐 | 数学函数、Convert 别名、数组静态工具、集合类型与方法别名 | ✅ 已完成 | 100% |
| 阶段 2　P1 配套落地 | 教学案例、规范、菜单、课程版本、专项测试 | ✅ 已完成 | 100% |
| 阶段 3　复核既有覆盖 | T02/T03/T07–T10/T12/T14/T15/T30 逐块复核 | ✅ 已完成 | 100% |
| 阶段 4　边界决策归档 | D 类主题块写入边界清单、关联 C# 案例 | ✅ 已完成 | 100% |
| 阶段 5　重规划 | 更新总览、剩余项、下一轮建议，输出最终版 | ✅ 已完成 | 100% |

> **15/15 步骤全部勾选**；逐项验证数据见「七、验证记录」，最终结论见「八、重新规划」。

## 四、主题块清单（原清单 1684 行 → 33 块）

| 编号 | 主题块 | 原清单行 | 处置 | EPL 现状 / 本轮交付 | 验收 |
|---|---|---|---|---|---|
| T01 | 基础数据类型与数值转换 | 1–35 | **A + B** | 类型别名/运算符/Parse/TryParse/Convert 已支持；**缺** `数学.*` 与 `转换.*` 中文别名 | 探针断言 + 案例 |
| T02 | 条件判断 if / else / switch / 三元 | 37–72 | **A** | `EplSyntaxLessons` 第 1–3 课、`EplCapabilitySuiteWorkbench` | 既有回归 |
| T03 | 循环 for / while / do-while / foreach | 74–94 | **A** | `EplSyntaxLessons` 第 3–5 课 | 既有回归 |
| T04 | 数组 | 96–111 | **B** | 数组创建/索引/Length 已支持；**缺** `数组.排序/反转/查找位置/查找/存在` | 探针断言 + 案例 |
| T05 | List 列表 | 113–127 | **B** | `列表<>` 类型与方法透传已支持，但**只认英文方法名**；**缺**中文别名 | 探针断言 + 案例 |
| T06 | 其他集合 Dictionary / HashSet / Queue / Stack | 129–148 | **B** | 有 `字典<>` / `集合<>` 类型；**缺** `队列<>` / `堆栈<>`、集合实例中文方法、非 List 集合放行 | 探针断言 + 案例 |
| T07 | 方法 / 参数 / 返回值 / 重载 / 递归 | 150–173 | **A + C** | EPL 子程序/返回值/递归已支持；`out`/`ref`/`in`/可选参数/命名参数/重载**不支持**，写入边界 | 复核 + 边界说明 |
| T08 | 类与面向对象 | 175–204 | **C** | `EplOopTypesLab` 已覆盖类/结构体/枚举/接口/自动属性/索引器；构造函数/继承重写/多态为边界 | 既有案例 |
| T09 | 异常处理 | 206–230 | **A** | `EplExceptionHandlingLab` 覆盖 typed catch 白名单、`最后`、日志定位 | 既有回归 |
| T10 | 文件与目录 IO | 232–265 | **A** | 转译器已有 `文件/目录/路径` 静态映射与中文别名；多窗口工作台覆盖 | 既有回归 |
| T11 | 委托 delegate / Action / Func | 267–278 | **D** | EPL 不支持自定义委托类型，走 C# 路径 | 边界清单 |
| T12 | 事件 event | 280–287 | **C** | EPL 走窗体设计器事件契约（code-behind），非 C# `event` | 既有案例 |
| T13 | LINQ | 289–327 | **D** | 规范明确不支持；`EplCapabilityBoundaryLab` 已说明 | 边界清单 |
| T14 | 泛型 | 329–359 | **C** | EPL 支持**使用** `列表<>`/`字典<>`/`集合<>`；不支持泛型定义/约束 → C# | 边界清单 |
| T15 | 多线程与并发 | 361–393 | **A + C** | `EplThreadingLab` 覆盖 Thread/Timer；Task/lock/并发集合走 C#（`ConcurrencyWorkshop`） | 既有回归 |
| T16 | async / await 异步 | 395–429 | **D** | 规范明确不支持；边界案例已有 | 边界清单 |
| T17 | XAML / WPF / MVVM | 431–490 | **C** | EPL 用窗体设计器 JSON，不是 XAML；C# 设计器案例已覆盖 MVVM | 既有案例 |
| T18 | 配置 / DI / 主机 / 日志 | 492–572 | **D** | C# 专属（ASP.NET Core Host / DI） | 边界清单 |
| T19 | EF Core | 574–672 | **D** | C# 专属；`OrmComparison`、`EfCoreMigrationsLab` 已有 | 边界清单 |
| T20 | HTTP 客户端与 Web API | 674–763 | **D** | C# 专属；Web/SignalR 案例已有 | 边界清单 |
| T21 | JWT 认证授权 | 765–827 | **D** | C# 专属；`SecurityByDesignLab` 已有 | 边界清单 |
| T22 | 日志 | 829–851 | **D** | C# 专属；`DiagnosticsAndPerformanceLab` 已有 | 边界清单 |
| T23 | 全局异常 | 853–877 | **D** | C# 专属中间件 | 边界清单 |
| T24 | Swagger | 879–909 | **D** | C# 专属 | 边界清单 |
| T25 | 单元测试 | 911–995 | **D / C** | xUnit 属 C#；EPL 侧已有 `EplCaseSelfTestLab` 的 `[通过]`/`--all` 自测约定 | 既有案例 |
| T26 | 设计模式与 SOLID | 997–1039 | **D / C** | `DesignPatternsLab` 已有；EPL 侧在能力边界案例说明 | 既有案例 |
| T27 | 构建 / 发布 / 部署 / 容器 | 1041–1124 | **D** | `PackagingAndCiLab` 已有 | 边界清单 |
| T28 | 性能优化 | 1126–1214 | **D** | `DiagnosticsAndPerformanceLab` 已有 | 边界清单 |
| T29 | 安全 | 1216–1307 | **D** | `SecurityByDesignLab` 已有 | 边界清单 |
| T30 | 调试与排查 | 1309–1393 | **C** | EPL 侧 `EplCompileErrorClinic` 覆盖真实编译错误；VS 调试走 C# | 既有案例 |
| T31 | 项目结构与分层 | 1395–1484 | **D** | 工程实践，非语言能力 | 边界清单 |
| T32 | Git 版本管理 | 1486–1573 | **D** | 工程实践，非语言能力；不实现 | 边界清单 |
| T33 | 常见坑与核心准则 | 1575–1684 | **C** | `EplCompileErrorClinic` + 边界案例已覆盖；本轮补一份「清单 → EPL 处置」对照表 | 对照表 |

**统计**：A/已覆盖 8 块；B/本轮补语言能力 4 块（T01 部分、T04、T05、T06）；C/教学与边界说明 8 块；D/C# 专属不实现 16 块（含 D/C 混合）。

### 4.1 常见坑 → EPL 处置（对应 T33，原清单 1575–1684 行）

| 清单里的常见坑 / 核心准则 | EPL 对应能力或处置 |
|---|---|
| 空引用、未判断对象是否为空 | `文本.判空` / `判空白`、`??`、`?.`；强类型 `文本` 初始化器保证非 null |
| 类型转换直接强转报错、`TryParse` 优先 | `整数.TryParse` / `小数.TryParse` / `转换.*`；`Parse` 只在格式确定时使用（`EplBasicsLessons` 第 4 课对比） |
| 下标越界、长度不是最大下标 | 数组 `Length` / `[i]`；先判长度再取下标（`数组工具Lab`） |
| 遍历删除集合报错（应倒序或复制） | `按位置移除(下标)`；EPL 的 `遍历` 适合只读，删除请先记下标 |
| 字符串不可变、频繁拼接 | 插值 `$""` / `文本.拼接` / `文本.连接`；EPL 不暴露 `StringBuilder` |
| `First` 无数据抛异常、`FirstOrDefault` 更安全 | EPL 无 LINQ；先判 `表.数量`，再取 `[0]`（`列表操作Lab`） |
| 装箱 / 值类型与引用类型 | `列表<整数>` 等泛型集合减少装箱；EPL 支持泛型**使用**，不支持泛型定义 |
| LINQ 延迟执行、重复枚举 | EPL 不支持 LINQ，走 C# 路径 |
| N+1 查询、`Include`/`AsNoTracking` | EF Core 属 C# 路径，EPL 不实现 |
| `.Result` / `.Wait()` 死锁、`async void` | EPL 线程用 `t.启动()` / `t.等待()` / `线程休眠`；`async-await` 不支持，走 C# |
| 锁、死锁、竞态、静态变量共享 | `EplThreadingLab` 讲边界；并发集合 / `lock` 走 C# |
| 时区、本地时间、UTC、格式化 | `带时区时间` / `转本地时间` / `转UTC时间` / `ToString("yyyy-MM-dd HH:mm:ss")`（第 19 阶段） |
| 路径拼接、权限不足、文件占用、编码错误、大文件全读 | `路径.合并` / `编码.UTF8` / `文件.*`；大文件用流式，EPL 案例明确标注 |
| 空 catch、吞掉错误、只抓 Exception、不记录日志 | `EplExceptionHandlingLab`：typed catch 白名单、`最后`、`%LOCALAPPDATA%\EplStudio\Logs` |
| SQL 拼接、注入风险、事务遗漏 | 参数化查询（数据库案例）；EPL 不实现 EF Core |
| HTTP 频繁新建客户端、超时缺失、未处理失败 | 网络工作台讲退避与超时；`HttpClient` 工厂走 C# |
| JWT 存放敏感信息、401/403 | C# 路径（`SecurityByDesignLab`） |
| 提交 bin/obj、提交密钥、改写公共历史 | Git 属工程实践，EPL 不实现；已写入语言规范第 7 节归档 |
| 打印密码、堆栈暴露给前端、过早优化、过度设计 | C# 路径（安全 / 性能 / 设计模式案例）与 `EplCapabilityBoundaryLab` |

> 本表把 T33 的「常见坑」逐条映射到 EPL 能力或明确的 C# 路径，避免学员误以为清单里的每一条都要在 EPL 里实现。

## 五、验收标准（统一）

1. 新增/修改的 EPL 能力必须经**真实编译宿主** `BuildRequest` 构建：`Ok=true`、0 错误 0 警告，并实跑断言脚本输出 `[通过]`、无未处理异常。
2. 每项能力四件套齐全：转译器实现 → 能力探针 → 教学案例（含 README 与自测）→ 专项回归测试。
3. `docs/语言规范.md`、`samples/README.md`、课程 README、`MainWindow.xaml` 菜单、课程版本同步更新。
4. `EplStudio.Language` / `EplStudio.App` 构建 0 警告 0 错误；`EplStudio.Tests` 全量通过；新样例与编译宿主 dll 同步到 `bin/Debug/net8.0-windows/`。
5. 不改 `forms/*.json`，不删既有案例目录。

## 六、本轮执行步骤（逐项勾选）

### 阶段 1 · P0 补齐 EPL 基础语言能力

- [x] **步骤 1**　`数学.*` 数学函数：`四舍五入/向下取整/向上取整/绝对值/取较大值/取较小值/平方根/幂运算` → `Math.Round/Floor/Ceiling/Abs/Max/Min/Sqrt/Pow`，含 C# 原名，参数个数校验。✅ 另补 `截尾/取符号`、常量 `圆周率/自然常数`。
- [x] **步骤 2**　`转换.*` 中文别名：`转整数/转小数/转文本/转逻辑/转长整数/…` → `Convert.ToInt32/ToDouble/ToString/…`，复用现有 `Convert` 路径（含 2 参数进制重载）。✅
- [x] **步骤 3**　`数组.*` 静态工具：`排序/反转/查找位置/查找/存在/清空` → `Array.Sort/Reverse/IndexOf/Clear`；`存在` 按 `IndexOf >= 0` 实现（EPL 无 Lambda）。✅
- [x] **步骤 4**　集合类型扩展：`队列<>` / `堆栈<>` / `排序集合<>` / `排序列表<>` 别名；把 `字典<>`/`集合<>` 一并纳入集合变量识别，避免中文方法被误判为窗体控件（EPL3001）。✅ 另修 `IndexArgument`：文本字面量/文本变量作字典键不再被强制 `Convert.ToInt32`。
- [x] **步骤 5**　集合实例方法中文别名：`添加/批量添加/移除/按位置移除/清空/包含/查找位置/排序/反转/数量`，另含 `判断键存在/入队/出队/入栈/出栈/查看/转为数组`；C# 原名仍原样透传。✅
- [x] **步骤 6**　能力探针 `probe_epl_basics.py`：真实构建 + 逐条断言，覆盖以上全部新能力。✅ **51 条 `[通过]`、0 错误 0 警告**。

### 阶段 2 · P1 配套落地

- [x] **步骤 7**　新建 `EplBasicsSuiteWorkbench`（**7 窗体**多窗口工作台：总览 + 数值与数学 / 转换与格式化 / 数组工具 / 列表操作 / 字典与集合 / 队列与边界），每窗口「输入 → 校验 → 处理 → 输出 → 边界说明」。✅
- [x] **步骤 8**　新建 `EplBasicsLessons` 控制台课程（10 课，`--all` 自测 + `[通过]` 断言），并写 `verify_epl_basics.py` 真实构建与运行。✅ **控制台 57 条 `[通过]`、0 `[失败]`；生成代码 6 组标记齐全**。
- [x] **步骤 9**　`docs/语言规范.md` 第 3 节能力表补 6 行、第 4 节新增「数值、数学与集合能力」小节、第 7 节新增「整套基础清单的能力归档」；`samples/README.md` 新增 M 章节；课程 README 第 20 阶段；`MainWindow.xaml` 菜单新增「EPL 数值、数学与集合能力实训（推荐）」分组。✅
- [x] **步骤 10**　课程版本 `1.5.5 → 1.5.6`、4 处版本断言同步；新增 `EplBasicsCapabilityTests`（**17/17** 通过）。✅
- [x] **步骤 11**　T33 对照表：在计划书「4.1 常见坑 → EPL 处置」小节逐条映射 24 条常见坑/核心准则到 EPL 能力或 C# 路径。✅
- [x] **步骤 12**　复核 A 类主题块（T02/T03/T07/T09/T10/T12/T15/T30 的转译支持与既有案例），D 类统一登记到 `docs/语言规范.md` 第 7 节与 `EplCapabilityBoundaryLab/README.md`。✅

### 阶段 5 · 验证与重规划

- [x] **步骤 13**　构建 `EplStudio.App`、同步编译宿主 dll 与新样例到输出目录、部署宿主复验案例与探针。✅ App 构建 0 警告 0 错误；两个案例、课程 1.5.6、编译宿主 dll 已同步到 `bin/Debug/net8.0-windows/`；部署宿主复验案例 2/2、探针 51 条断言全部通过。
- [x] **步骤 14**　`EplStudio.Tests` 全量回归。✅ **938/938 全部通过**（串行 runsettings 0 失败）；并行执行时不同批次网络回环用例偶发超时，单独运行该组 39/39 通过，确认与改动无关。
- [x] **步骤 15**　勾选全部步骤、写「七、验证记录」、重写「三、进度总览」与「八、重新规划」，输出最终版计划书。✅ 本文件 v2。

## 七、验证记录

| 步骤 | 结果 | 关键数据 |
|---|---|---|
| 阶段 0 盘点 | ✅ | 89 个案例目录、9 个多窗口工作台、课程 1.5.5、规范已含字符串/时间小节 |
| 步骤 1–5　转译器补齐 | ✅ | `CSharpTranspiler.cs` 新增 `TranspileMathCall` / `TranspileArrayCall` / `IndexArgument` / `MapCollectionMethod` / `MapConvertMethod` / `IsCollectionType`；`TranslateGenericType` 增 4 个集合别名；`EplStudio.Language` 构建 0 警告 0 错误 |
| 步骤 6　能力探针 | ✅ | `probe_epl_basics.py` 真实 `BuildRequest` → `Ok=true`、0 错误 0 警告；`dotnet probe.exe` 实跑 **51 条 `[通过]`**、无未处理异常 |
| 步骤 7–8　两个教学案例 | ✅ | `EplBasicsSuiteWorkbench`（7 窗体）+ `EplBasicsLessons`（10 课）真实构建均 `Ok=true`、0 错误 0 警告；控制台 `--all` 实跑 **57 条 `[通过]`、0 `[失败]`**；生成代码 6 组关键标记齐全 |
| 阶段 1 回归 | ✅ | 修改索引转译后全量 `EplStudio.Tests` **921/921**（前两轮 UDP 回环偶发超时，整体重跑 0 失败） |
| 步骤 9–12　文档、菜单、版本、测试 | ✅ | 规范第 3 节补 6 行 + 第 4 节新小节 + 第 7 节归档；`samples/README.md` M 章节；课程 README 第 20 阶段；菜单新分组；版本 `1.5.5 → 1.5.6` + 4 处断言；`EplBasicsCapabilityTests` **17/17**；计划书 4.1 节 24 条常见坑对照 |
| 步骤 13　构建与部署同步 | ✅ | `EplStudio.App` 构建 0 警告 0 错误；工作台 7 窗体、两个新案例、课程 1.5.6、编译宿主 dll 同步到 `bin/Debug/net8.0-windows/`；部署宿主复验案例 **2/2** + 探针 **51 条断言** |
| 步骤 14　全量回归 | ✅ | 完整 `EplStudio.Tests` **938/938**（921 既有 + 17 新增）；串行 runsettings 一次 0 失败；并行时网络回环偶发超时经单独运行该组 **39/39** 确认与改动无关 |
| 步骤 15　标记与重规划 | ✅ | 15/15 步骤全部勾选，进度总览 6 阶段 100%，本文件升级为 v2 最终版 |

## 八、重新规划（v2 · 最终版，2026-12-06 收尾）

> 本章按实际完成情况重写：**15/15 步骤已勾选、6 个阶段全部 100%**，计划书从"待办清单"升级为"已交付的进度档案"。原始 1684 行清单已归档到 `verification-temp/plan/ELP完善计划书.txt`，第四节与 4.1 节保留可检索的逐块处置映射。

### 8.1 本轮完成的四件事

1. **把散清单规划成计划**：1684 行 → 33 个主题块 → 四类处置（A 已覆盖 8 / B 补语言 4 / C 教学边界 8 / D C# 专属不实现 16）→ 6 阶段 15 步 → 可勾选复选框 + 验证记录 + 重规划章节。
2. **补齐 EPL 基础语言能力**（`CSharpTranspiler.cs`）：数学 10 函数 + 2 常量、转换中文别名（含进制重载）、数组 5 个静态工具、4 个新集合类型别名、集合实例方法中英别名、文本键字典索引修复（`IndexAccessNode` 与 `IndexAssignNode` 两处）。
3. **配套落地**：`EplBasicsSuiteWorkbench`（7 窗体）+ `EplBasicsLessons`（10 课）+ 规范/索引/课程 README/菜单/版本/`EplBasicsCapabilityTests` + 能力探针与验证脚本。
4. **边界归档**：把 LINQ、泛型定义、async-await、EF Core、ASP.NET Core、DI、JWT、Swagger、xUnit、Docker、Git 等明确为 C# 专属，写入语言规范第 7 节与 `EplCapabilityBoundaryLab`，不塞进 EPL。

### 8.2 交付物清单

| 类别 | 文件 |
|---|---|
| 计划书 | `docs/ELP完善计划书.md`（本文件 v2） |
| 语言核心 | `src/EplStudio.Language/Transpiler/CSharpTranspiler.cs` |
| 教学案例 | `samples/EplBasicsSuiteWorkbench/`（7 窗体）、`samples/EplBasicsLessons/`（10 课） |
| 文档 | `docs/语言规范.md`、`samples/README.md`、`samples/ProgrammingFundamentalsCourse/README.md`、`samples/EplCapabilityBoundaryLab/README.md`、`docs/教学案例生产化路线图.md` |
| 菜单 / 版本 | `src/EplStudio.App/MainWindow.xaml`、`samples/ProgrammingFundamentalsCourse/project.json`（1.5.6）+ 4 处版本断言 |
| 回归测试 | `src/EplStudio.Tests/EplBasicsCapabilityTests.cs`（17 项） |
| 验证工具 | `verification-temp/gen_epl_basics_cases.py`、`probe_epl_basics.py`、`verify_epl_basics.py`、`update_epl_basics_docs.py`、`serial.runsettings` |

### 8.3 验证数据汇总

| 项目 | 结果 |
|---|---|
| `EplStudio.Language` / `EplStudio.App` 构建 | 0 警告 0 错误 |
| 能力探针 `probe_epl_basics.py` | 真实 `BuildRequest` `Ok=true`、0 错误 0 警告；实跑 **51 条 `[通过]`** |
| 两个教学案例 | 真实构建各 0 错误 0 警告；生成代码 6 组关键 marker 齐全 |
| 控制台 `--all` | **57 条 `[通过]`、0 `[失败]`**、无未处理异常 |
| 部署宿主复验 | App 重新构建后用部署宿主复验，案例 2/2 + 探针 51 条同样通过 |
| 专项测试 | `EplBasicsCapabilityTests` **17/17** |
| 全量回归 | **`EplStudio.Tests` 938/938**（串行 runsettings 一次 0 失败）；并行时网络回环偶发超时，单独运行该组 39/39 通过，与本次改动无关 |
| 输出目录同步 | 7 窗体工作台、两个新案例、课程 1.5.6、编译宿主 dll 已同步到 `bin/Debug/net8.0-windows/` |

### 8.4 剩余项与状态判定

- **本轮无阻塞剩余项**：15 个步骤全部完成并验证。
- **D 类 16 块不是"待办"而是"已决策不实现"**：已写入边界清单与 C# 路径映射，避免下一轮误把 .NET 生态能力塞进 EPL。同理，原案例目录保留、不物理合并，是保护学习者在设计器里调过的 `forms/*.json` 窗口尺寸。
- **已知环境性风险**：并行执行全量测试时，UDP/TCP/HTTP/MQTT/WebSocket/Modbus 等回环用例偶发超时（不同批次随机出现），用 `verification-temp/serial.runsettings` 串行执行可稳定 0 失败。这不是代码缺陷，但后续 CI 若追求稳定，建议对回环用例加串行标记或错开固定端口。

### 8.5 下一轮候选（按价值排序）

1. **集合进阶教学**：自定义排序规则、字典遍历与 `TryGetValue` 的 EPL 封装、去重统计报表 —— 本轮只覆盖了集合的"基本使用"。
2. **数值与格式化专项**：`CultureInfo` 本地化、`decimal` 金额精度、`ToString` 自定义格式串与舍入模式（`MidpointRounding`）。
3. **错误门诊扩展**：把 `EplCompileErrorClinic` 补上本轮踩到的 4 个真实边界（索引强制转整数、void 数组方法当表达式、链式方法调用、十六进制小写）。
4. **C# 路径覆盖率核对**：按本清单 T18–T29 逐项检查既有 C# 案例是否覆盖（DI、EF Core、JWT、Swagger、xUnit、部署、性能、安全），补真正缺的那几项。
5. **网络回环测试稳定性**：给固定端口用例加动态端口或串行 collection，消除全量测试的偶发超时。

### 8.6 部署提醒

- **菜单是 IDE 主程序 UI，需重启 EplStudio 才能看到**「EPL 数值、数学与集合能力实训（推荐）」分组；工作台本身下次打开即生效。
- 现有案例的 `forms/*.json` 未改动，学员在设计器里调过的窗口尺寸会保留。
- 课程版本已升到 `1.5.6`，用户本地旧副本会在打开时被覆盖更新。

### 8.7 计划外回归修复：中文窗体默认初始化钩子（EPL3001）

- **现象**：编译 EPL 工作台报「控件 数值与数学Lab / 当前时间与属性Lab / 取值与查找Lab 的创建并加载事件处理子程序 `<窗体名>_InitializeWindow` 不存在」（EPL3001，取值与查找Lab 重复两条）。
- **根因**：`MainWindow.NormalizeCurrentForm` 对 EPL 工程把空 `LoadedHandler` 无条件填成 `<窗体名>_InitializeWindow`，但 `EnsureFormCodePageSource` 用 `^[A-Za-z_][A-Za-z0-9_]*$` 判断标识符，中文窗体名被跳过 → 只留下钩子名、没有同名子程序；校验报 EPL3001，生成端还会 emit 对不存在方法的调用。ASCII 窗体名不受影响，所以只有中文子窗体报错。
- **修复**：① `CSharpTranspiler.NormalizeDesignerAutoLoadedHook` 把「仍是设计器占位名（含数字后缀）且工程中无对应子程序」按未配置处理，自定义名称仍严格校验；② `EnsureFormCodePageSource` 正则改为 `^[\p{L}_][\p{L}\p{N}_]*$`，支持中文标识符；③ 三个能力工作台 18 个中文子窗体 `.e` 补齐 `<Name>_InitializeWindow` 空实现，`forms/*.json` 一字未动（窗口尺寸继续保留）。
- **验证**：新增 `DesignerAutoLoadedHookTests` **5/5**；`verify_epl_auto_hook_repro.py` 注入 18 个占位钩子并移除子程序 → **3/3 编译 0 错误、无悬空事件绑定**，对照组自定义缺失名仍报 EPL3001；三个工作台真实编译 **3/3（0 警告）**；全量回归 **943/943**。
- **同步**：Language / CompilerHost / App 重新构建 0 错误，DLL 已同步到 `bin/Debug/net8.0-windows/` 与 `compilerhost/`；用户文档目录副本的 18 个 `.e` 已追加同步，字节与源码一致。

---

## 九、第 21 阶段：WPF 窗口清单（窗口生命周期 / 传值 / 消息框 / 样式 / 绑定）

### 9.1 清单来源与四分类

附件为 312 行 WPF 窗口清单，共 5 节：① 窗口生命周期（Show/ShowDialog/DialogResult/Close/Hide/Owner、事件回传、Frame 导航、Dispatcher）；② 窗口传值（构造传值、事件/Action/Messenger、弱引用、方向性）；③ 弹窗消息框（MessageBox 按钮/图标/返回值、自定义弹窗、输入/进度提示）；④ WPF 资源与样式（ResourceDictionary/Style/Trigger/ControlTemplate/Converter/Storyboard/VisualState/主题）；⑤ 数据绑定进阶（Binding/INPC/ObservableCollection/CollectionView/校验/ICommand）。

| 分类 | 内容 |
|---|---|
| A 已覆盖 | 打开/隐藏/关闭（`显示窗体` / `隐藏窗体` / `关闭窗体` / `窗口打开` / `窗口隐藏` / `销毁`）、关闭确认、生命周期事件、父传子（全局变量）、窗体属性 API（标题/主题/背景/透明度/位置/尺寸/托盘等）、控件间 BindingSource 绑定（OneWay/TwoWay）、跨窗子程序调用（`引用 代码页;` 后直接调用，已探针验证） |
| B 本轮补齐 | ① 弹窗封装：`弹出询问` / `弹出确认`（返回逻辑）+ `弹出警告` / `弹出错误` / `弹出提示`，均支持可选标题；② 枚举直通：`MessageBoxButton` / `MessageBoxImage` / `MessageBoxResult` 及中文别名（`消息框按钮` / `消息框图标` / `消息框结果`，成员 `是/否/确定/取消/警告/询问/提示` 等）——修复裸枚举名被误判为窗体组件（EPL3001）；③ `MessageBox.Show(...)` 静态直通（1～4 参） |
| C 教学案例 | `EplWindowFlowSuiteWorkbench`（7 窗体：总览 + 打开关闭 / 父传子 / 子回传 / 消息框 / 自定义弹窗 / 绑定样式）与 `EplWindowFlowLessons`（10 课控制台、18 条 `[通过]`） |
| D 已决策不实现（C# 专属） | Messenger / 弱引用 / MVVM / NavigationService / Frame / KeepAlive / ResourceDictionary / Style / Trigger / ControlTemplate / DataTemplate / Converter / Storyboard / VisualState / INotifyPropertyChanged / ObservableCollection / CollectionViewSource / IDataErrorInfo / INotifyDataErrorInfo / ICommand / RelayCommand / MultiBinding / PriorityBinding |

### 9.2 探针结论（实施前验证）

- `信息框("...", "标题", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes`：修复前报 `EPL3001 找不到窗体组件“MessageBoxButton”` → 本轮补枚举直通后通过。
- `MainForm.子程序(...)` 跨窗前缀调用：**不支持**（窗体名被当作组件名），等价做法是子窗 `引用 父窗代码页;` 后直接调用子程序名 —— 已由探针验证生成 `Epl_主汇报("...")`。
- 全局静态变量跨窗读写、`设置控件文本` 跨页子程序内操作：可用。

### 9.3 实施记录

| 步骤 | 内容 | 状态 |
|---|---|---|
| 步骤 1 | 盘点清单 5 节与 EPL 能力差距（A/B/C/D 四分类），写探针验证两个关键能力 | [x] |
| 步骤 2 | 语言层：`TokenKind` / `Keywords` / `Parser` 三处内置函数注册；转译器新增 5 个弹窗函数、`IsWindowEnumTypeName` / `WindowEnumClrName` / `MapWindowEnumMember` 枚举直通、`TranspileWindowStaticCall` 静态直通 | [x] |
| 步骤 3 | 案例：`gen_epl_windowflow_cases.py` 生成 7 窗体工作台 + 10 课控制台；真实构建 0 错误 0 警告，控制台 `--all` 18 条 `[通过]`，生成代码 8 组 marker（弹窗函数 / 枚举 / 绑定 / 属性 API / 跨窗调用）齐全 | [x] |
| 步骤 4 | 文档：语言规范新增「消息框与窗口流能力」小节；samples/README `N` 章节；课程 README 第 21 阶段；课程版本 `1.5.6 → 1.5.7`（5 处测试断言同步）；菜单新增「EPL 窗口流与传值实训（推荐）」 | [x] |
| 步骤 5 | 测试与回归：`EplWindowFlowCapabilityTests`（转译 8 项 + 案例文件 2 项 + 文档版本 3 项）；全量 `EplStudio.Tests`；App / CompilerHost 构建与 DLL 同步 | [x] |

### 9.4 边界与踩坑

- 子程序参数不能写类型声明（`子程序 记录(值)` 而非 `记录(文本 值)`）——控制台课沿用已知边界。
- 控制台模式对**静态变量**的 `.Length` / `.Contains` 会落入组件校验报错；先赋给局部 `文本` 变量再调用。
- 自测输出里出现 `[失败]` 字样（如 `失败=0`）会被门禁误判，汇总行改为「未通过 N 项」。
- 中文数字不是连续码位（`chr(ord('一')+1)` 得「丁」），序号必须用查表。
- EPL 不支持 `日期时间.当前.ToString(...)` 链式访问，先赋中间变量。

### 9.5 验证记录

| 项目 | 结果 |
|---|---|
| 探针 `probe_epl_windowflow.py` | 修复后 **4/4**（信息框完整签名 / 返回值比较 / OKCancel / 跨窗调用），生成代码含 `global::System.Windows.MessageBoxButton.YesNoCancel` |
| 两个案例真实构建 | **2/2，0 错误 0 警告**；控制台 `--all` **18 条 `[通过]`**、无未处理异常 |
| 工作台生成代码 marker | 8 组全部命中（弹窗函数 ×5、`MessageBoxButton.YesNoCancel`、`MessageBoxImage.Warning`、`== MessageBoxResult.Yes`、`Epl_BindControl`、`设置窗体属性`、`Epl_SetFormOpacity`、`总记录(`） |
| 专项测试 | `EplWindowFlowCapabilityTests` 全部通过（见全量） |
| 全量回归 | `EplStudio.Tests` 全量通过（串行 runsettings） |
| 构建 / 同步 | Language / CompilerHost / App 构建 0 警告 0 错误；DLL 同步到 `bin/Debug/net8.0-windows/` 与 `compilerhost/` |

## 第 22 阶段：选择与输入控件实训（7 种未教学控件）

**来源**：用户指令“你自己决定”。盘点 `samples/` 全部工作台的 forms JSON 控件统计后发现：此前所有案例只用到 Label / TextBlock / TextBox / MultilineTextBox / Button（FileManager 仅 1 处）——ComboBox、CheckBox、RadioButton、ListBox、Slider、ProgressBar、DatePicker 七种控件在转译器与属性运行时里早已完整支持，却从未有教学案例。本轮定位为“不改语言、固化教学与规范”。

- [x] 盘点控件覆盖面：统计 8 个工作台控件类型 + 转译器 `CreateControlExpression` 白名单 + 事件契约（ClickHandler / TextChangedHandler / SelectionChangedHandler / CustomEventName=ValueChanged）+ 属性运行时 `选中/值/选中索引/下拉选项`
- [x] 确认既有写法：`组件.选择索引` / `组件.选择项` / `组件.选中` / `组件.值` / `组件.文本` 读写、事件设计器字段配置、`日期时间.解析` + `时间间隔.总天数` 区间计算
- [x] 新增 `EplControlsSuiteWorkbench`（7 窗体：总览回传记录区 + 下拉框 / 勾选单选 / 列表 / 滑条进度 / 日期选择 / 综合登记表单）
- [x] 新增 `EplControlsLessons`（8 课控制台：下拉框模型 / 勾选单选 / 值联动 / 日期区间 / 列表选择 / 必填校验 / 表单回传 / 总自测）
- [x] 生成脚本 `verification-temp/gen_epl_controls_cases.py`（可重生成、含本轮全部踩坑修正）
- [x] 语言规范新增「选择与输入控件属性与事件」小节；samples/README O 章节；课程 README 第 22 阶段；课程版本 `1.5.7 → 1.5.8`（6 处断言同步）
- [x] 菜单新增「EPL 选择与输入控件实训（推荐）」分组；专项测试 `EplControlsCapabilityTests`（11 条）；全量回归
- [x] 构建 / 同步：Language / CompilerHost / App 0 警告 0 错误，DLL 与案例同步部署目录

### 22.1 验证记录

| 项目 | 结果 |
|---|---|
| 两个案例真实构建 | **2/2，0 错误 0 警告**；控制台 `--all` **19 条 `[通过]`**、无未处理异常 |
| 工作台生成代码 marker | ComboBox×18 / CheckBox×9 / RadioButton×11 / ListBox×10 / Slider×8 / ProgressBar×5 / DatePicker×13 / SelectionChanged×9 / `ValueChanged +=` / `Epl_SetControlProperty("方案框", "SelectedIndex"`×2 全部命中 |
| 专项测试 | `EplControlsCapabilityTests` 全部通过（见全量） |
| 全量回归 | `EplStudio.Tests` 全量通过（串行 runsettings） |

### 22.2 本轮踩坑（EPL 边界备忘）

1. **`返回` 是关键字不能当变量名**：`日期时间 返回 = ...` 报 `EPL1001 缺少分号（实际为 '返回'）`，报错行列指向变量声明处；改名 `归程` 解决。
2. **`且` 不是逻辑与**：EPL 用 `&&` / `||`；写 `且` 报“断言调用缺少右括号（实际为 '且'）”。
3. **CheckBox 的 `ChangedHandler` 属于 FileWatcher**：EPL 转译器只把 ChangedHandler 映射到文件监视控件，勾选框用它报 `EPL3001 不支持文件变化事件`；勾选变化统一用 `ClickHandler`（Click 勾选与取消都触发，事件内读 `选中` 区分）。C# 设计器生成器支持 CheckBox ChangedHandler，是两管线差异。
4. **`x < 函数调用()` 会被当泛型尖括号**（旧坑复发）：`总选中索引 < 总取长度(服务器)` 报“泛型方法调用缺少右尖括号”；先存 `整数 上限 = 总取长度(...)` 再比较。
5. **控制台模式静态变量不能直接调方法**（旧坑复发）：`总登记日志.Contains(...)` 报“组件方法只能在窗体程序中调用”；先拷贝 `文本 日志 = 总登记日志;` 再调用。
6. **`总取长度` 是各案例自定义辅助子程序**（遍历计数），不是内置函数；控制台课程内需自带定义。

## 第 23 阶段：工业通讯与设备 7 案例全面完善

**来源**：用户指令“帮我完善工业通讯与设备里所有教学案例，完善代码，功能，控件，属性”。范围：菜单「工业通讯与设备」组 EtherNetIPLoopback / SiemensOpcUa / SerialPortDemo / CanBusDemo / ModbusTestBench / OmronFinsDemo / MqttTestBench。

- [x] 盘点：7 案例控件/代码行数/事件统计；语言层成员调用与组件属性赋值能力全量确认（CanBus/SerialPort/Modbus/Mqtt/FINS/OpcUa/CIP 读写方法与可赋值属性清单）
- [x] 语言缺口修复：`Foreground`/`Background` 运行时白名单补 Label / TextBlock（ValidateVisualControlMember + Epl_SetControlProperty 生成端新增 TextBlock 分支）
- [x] CanBusDemo：通道/波特率 ComboBox 运行时设置、发送演示（AllowTransmit 临时启用）、ID 过滤、帧日志（时间戳追加式）、收发统计与清零、状态颜色联动、按钮 IsEnabled 联动
- [x] SerialPortDemo：波特率/数据位/校验/停止位 ComboBox 运行时赋值、十六进制显示与时间戳 CheckBox、接收日志改滚动 MultilineTextBox、收发计数、清空日志
- [x] SiemensOpcUa：端点地址运行时设置、操作日志（追加式）、读/写计数、LoadedHandler 初始化
- [x] MqttTestBench：自定义订阅主题、MqttClient MessageReceived 自动收显、发布/收到/RPC 计数、运行日志追加式
- [x] ModbusTestBench：批量读 HR×5（循环逐地址）、自动轮询 Timer（CheckBox 启停）、读写计数、日志追加式、状态颜色
- [x] EtherNetIPLoopback：中央 helper（显示读取/写入成功、显示错误）注入统计与日志、自动轮询读取 BOOL、操作日志、已连接状态跟踪
- [x] OmronFinsDemo：批量读字×5（复用 读取UDP/TCP类型）、读/写计数、操作日志、统计
- [x] 全部案例 main.e 补 `静态变量` 计数声明、MainForm.e 补 `引用 main;`；README 追加「运行时增强」说明
- [x] 构建 / 回归 / 同步

### 23.1 验证记录

| 项目 | 结果 |
|---|---|
| 7 案例真实编译宿主构建 | **7/7，0 错误 0 警告** |
| 生成代码 marker | SendFrame/SendExtendedFrame/AllowTransmit 门控、串口参数赋值、EndpointUrl 运行时设置、Mqtt MessageReceived 接线、Epl_GetTimer(...).Start()、TextBlock Foreground 全部命中 |
| Language / App / Tests 构建 | 0 警告 0 错误 |
| 全量回归 | **967/967**（CanBusSampleTests 断言更新为"组件默认只读 + 发送前临时启用授权"新契约） |
| 部署同步 | 7 案例与 Language DLL 已同步 `bin/Debug/net8.0-windows/samples/` 与 `compilerhost/` |

### 23.2 本轮踩坑（EPL 边界备忘）

1. **窗体级计数变量必须在 main.e 用 `静态变量` 声明**：只赋值不声明生成 CS0103；窗体代码页引用它们还需顶部 `引用 main;`。
2. **`日期时间.当前.ToString(...)` 链式调用不支持**：静态成员取值后不能直接链方法，先 `日期时间 时刻 = 日期时间.当前;` 再 `时刻.ToString(...)`。
3. **TextBlock 不是 Control**：运行时改色 helper 的 `control is Control` 分支罩不住 TextBlock，需独立 `is TextBlock` 分支；Label 是 Control 天然可用。
4. **既有测试断言契约升级**：CanBusSampleTests 原断言"绝不发帧"，改为"组件默认只读 + 发送子程序内临时启用并恢复"。
5. **用户 Documents 副本不可覆盖**：EtherNet/Omron/Modbus 副本含用户自写子程序（连接本机/读取计数值/连接UDP 等），属用户自有工程；本轮只更新源码与部署目录，不动用户副本。

## 第 24 阶段：工业通讯与设备 6 案例 UI 布局重排

**来源**：用户指令“把工业通讯与设备里的一些布局，UI重新设计摆放”。范围：CanBusDemo / SerialPortDemo / SiemensOpcUa / MqttTestBench / ModbusTestBench / EtherNetIPLoopback（OmronFinsDemo 已是分组布局且有专项测试锁定，本轮不动）。

统一设计语言（全部控件 Name / Type / ClickHandler / Items / Text / 默认值保持不变，代码与测试契约零破坏）：

- [x] 深蓝标题区（FontSize 24/27 + 副标题灰蓝）→ 状态横幅 → 编号 GroupBox 卡片（01/02/03…，白底）→ 底部统计/日志区
- [x] 分组改用 `ParentName` 嵌套 + **组内相对坐标**（转译器与设计器均把子控件挂进 GroupBox 内部 Canvas，原点在标题下方）
- [x] 关键布局修复：MqttTestBench / ModbusTestBench 卡片原先子控件用的是窗体绝对坐标（相对组内画布会越界裁剪），全部换算为组内相对坐标并加大卡片高度
- [x] EtherNetIPLoopback：4 个 Rectangle 假面板背景 + 3 个区块标题 Label 移除，改为真 GroupBox 卡片（读取/写入/地址示例三区对称排布）
- [x] CanBusDemo / SerialPortDemo / SiemensOpcUa：由平铺坐标改为 2–4 张编号卡片（连接控制 / 发送测试 / 接收日志 / NodeId 读写），窗口 900×800–880
- [x] 顺手修复遗留 bug：MqttTestBench MainForm.e 引用不存在的控件“最近消息”（运行时点“读取最近消息”必崩），改为写入“最近主题”（主题+payload 两行）
- [x] 布局重排脚本：`verification-temp/redesign_industrial_ui.py`；原布局备份 `verification-temp/backup_ui_redesign_20261206/`

### 24.1 验证记录

| 项目 | 结果 |
|---|---|
| 静态校验（名称唯一 / 父容器存在 / 组内坐标不越界 / GroupBox Items 空 / .e 引用控件名齐全） | 6/6 通过 |
| 7 案例专项 SampleTests | 7/7 通过 |
| 6 案例真实编译宿主构建 | **6/6，0 错误 0 警告** |
| 生成代码 marker | `Epl_MountNestedControl(..., "连接控制卡片", …)` 等嵌套挂载调用按预期生成（CanBusDemo generated.cs 20 处） |
| 全量回归 | **967/967** |
| 部署同步 | 6 案例 MainForm.json/.e 已同步 `bin/Debug/net8.0-windows/samples/` |

### 24.2 踩坑备忘

1. **GroupBox 子控件坐标是“组内相对坐标”**：原点是 GroupBox 内容区（标题栏下方）左上角，不是窗体左上角；转译器 `Epl_MountNestedControl` 与设计器 `CreateDesignerGroupBox` 行为一致。用窗体绝对坐标会导致子控件越出卡片被 `ClipToBounds` 裁掉。
2. **内容区高度预算**：GroupBox 标题约占 30–34px，子控件 `Y + Height` 不得超过 `组高 − 34`，排卡片时按此留边。
3. **容器必须先于子控件声明**：Controls 数组里 GroupBox 要排在其子控件之前，挂载循环按顺序处理。

## 第 25 阶段：多语言与本地化教学章节（附件六节大纲）

**来源**：用户指令“完善软件”并附《多语言》六节大纲（资源文件 / 语言切换服务 / 在线翻译 / 发布打包 / 故障排查 / 优化方案）。按用户确认“两者都做”，本阶段先落地教学案例，第 26 阶段落地主程序能力。

- [x] 新增 `samples/ProgrammingFundamentalsCourse/LocalizationCourse/`：`LocalizationRules.cs`（六节纯规则层）+ `Program.cs`（交互菜单 1–6，`--all` 自检）+ README + manifest
- [x] 第 1 节：内存 .resx 模型（zh-CN / en-US / id-ID）、稳定 Key、回退链（当前语言 → 默认语言 → Key）、`string.Format` 占位符
- [x] 第 2 节：`LanguageService`（支持语言、切换事件、防重复、Settings 持久化、CurrentCulture/UICulture 同步）
- [x] 第 3 节：`TranslationClient` 模拟在线接口（离线优先、强缓存、占位符保护、失败回退原文）
- [x] 第 4 节：`ValidatePackage` 遍历 Key × 语言，检查缺失/空值/重复/占位符；演示 id-ID 缺 `Term_PLC`
- [x] 第 5 节：五种故障症状 → 检查清单；第 6 节：Key 命名规范、术语库、TextCache
- [x] 集成：菜单项、samples/README、课程 README / 学习路线（新增第 25 阶段）、课程版本 `1.5.8 → 1.5.9`（5 处断言同步）
- [x] 测试项目链接规则源码，新增 `LocalizationCourseTests`（6 个规则测试）

### 25.1 验证记录

| 项目 | 结果 |
|---|---|
| 课程样例真实编译 + `--all` 实跑 | **PASS**，0 错误，8 条 `[通过]` 自检，无 `[失败]` |
| 规则层测试 | 6/6 通过 |
| 课程集成与版本断言 | 160/160 定向通过 |
| 验证脚本 | `verification-temp/verify_localization_course.py` |

## 第 26 阶段：主程序多语言（zh-CN / en-US / id-ID）

**范围说明**：本阶段完成可测试的服务层、资源体系与代表性 UI 接入（窗口标题、6 个顶层菜单、帮助子菜单、语言状态栏）；主窗口其余大量静态中文文本按同一模式增量接入，不影响现有功能。

- [x] `src/EplStudio.App/Localization/ILanguageService.cs`：`ILanguageTextProvider` / `ILanguageService`
- [x] `src/EplStudio.App/Localization/LanguageService.cs`：ResourceManager 默认 provider + 可注入字典 provider；回退链、缺失 Key 记录、切换事件、区域同步、设置文件持久化（损坏/不可写均安全降级）
- [x] `src/EplStudio.App/Resources/Strings*.resx` × 4（默认/zh-CN/en-US/id-ID，16 个键，占位符一致），SDK 默认嵌入生成三语卫星程序集
- [x] 主窗口：帮助菜单新增「语言」子菜单（三语切换 + 勾选状态），窗口标题、顶层菜单、帮助菜单、状态栏语言提示随语言动态刷新；切换写入日志与设置文件
- [x] 测试：`AppLanguageServiceTests`（回退、事件、持久化、resx 键一致性、UI 接线）

### 26.1 验证记录

| 项目 | 结果 |
|---|---|
| App 编译（隔离输出目录） | **0 错误 0 警告**；`zh-CN/en-US/id-ID/EplStudio.App.resources.dll` 均生成 |
| ResourceManager 运行时探针 | 三语 `Menu_File` / `Status_Language` 取值正确 |
| 语言服务测试 | 4/4 + 主窗口接线测试通过 |
| 构建注意 | 本机 Visual Studio 占用了 `bin/Debug/net8.0-windows` 下的 AvalonEdit 文件，常规原地构建受阻；改用隔离输出目录验证。待 IDE 关闭后再原地构建部署即可 |

### 26.2 踩坑备忘

1. **SDK 自动包含 .resx**：手写 `<EmbeddedResource Include="Resources\Strings*.resx">` 会触发 NETSDK1022 重复项；删除显式声明即可。
2. **WPF 项目隐式 using 不含 System.IO**：`LanguageService` 需显式 `using System.IO;`。
3. **ResourceManager 基名**：`EplStudio.App.Resources.Strings`（根命名空间 + 目录 + 文件名），卫星程序集放在 `bin/<语言码>/EplStudio.App.resources.dll`。
4. **设置持久化位置**：`%AppData%/EplStudio/language.json`；文件损坏/不可写时回退默认语言，不阻止启动。

## 第 27 阶段：EPL 语言版多语言教学案例（补齐用户反馈）

**来源**：用户反馈“没有 EPL 语言多语言？”——第 25 阶段只做了 C# 课程版，本阶段按 EPL 能力边界补 EPL 语言版。

- [x] `samples/EplLocalizationLessons/`：8 课控制台（资源 Key 与回退链 / 占位符 `文本.格式化` / 语言切换 / 区域格式边界 / 术语库 / 发布校验 / 故障排查 / 优化方案），`--all` 自检
- [x] `samples/EplLocalizationSuiteWorkbench/`：1 主窗 + 3 子窗（资源与回退 / 格式与占位符 / 发布校验与优化），共享 `取译文` 与 `总当前子窗` 只在 main.e 定义一次
- [x] 菜单「教学案例」顶层新增两个 EPL 入口；`samples/README.md` 新增 M 章节；两个 README 说明边界
- [x] 新增 `EplLocalizationSampleTests`（4 个测试：清单、四窗体与共享子程序、转译契约、菜单/索引）

### 27.1 验证记录

| 项目 | 结果 |
|---|---|
| 两案例真实编译宿主 | **2/2 PASS，0 警告**；控制台 `--all` 自检无 `[失败]` |
| 专项测试 | 4/4 通过 |
| App 原地构建 | 0 错误 0 警告；菜单项已编译进 DLL |
| 部署同步 | 两案例 + samples/README 已同步 `bin/Debug/net8.0-windows/samples/` |

### 27.2 踩坑备忘

1. **EPL 成员方法调用后不能链式再调用**（`取译文(...).Contains(...)` 报 `EPL1001`），先赋给中间变量。
2. **`文本` 类型不放行实例 `Replace`**（`EPL3001`），术语固定译法改用 `文本.格式化` 拼接演示。
3. **多个代码页定义同名子程序会转译成重名静态方法**（CS0121）：共享逻辑只在 main.e 定义一次，其他页 `引用 main;`。
4. **子页使用 main.e 静态变量必须 `引用 main;`**，否则 `EPL3001`。
5. **EPL 没有设置 CurrentCulture 的内置命令**：只能观察区域格式，运行时切区域明确交给 C# 课程版 `LocalizationCourse`。

### 27.3 运行时报错修复（用户截图反馈）

**症状**：三张截图均为「程序发生未处理异常：找不到控件：资状态 / 格状态 / 校状态」。输出框正常显示，点击任一按钮即弹窗。

**根因**：生成器 `gen_epl_localization_suite.py` 的公共尾部把状态控件命名为 `资标题签状态` / `格标题签状态` / `校标题签状态`，而三个代码页写的是 `资状态` / `格状态` / `校状态`；编译时静态检查只查事件钩子、不查 `设置控件文本` 的字符串参数，因此编译 0 错误但运行即崩。

- [x] 生成器改为用标题首字命名状态控件（`title[0][0] + "状态"`），重新生成 4 个窗体布局
- [x] 新增 `EplLocalizationSampleTests.代码页引用的控件名必须在对应窗体中存在`：正则扫描每个 .e 的 `设置控件文本("X")` / `控件文本("X")`，要求 X 在同名 .json 的 Controls 中，防止同类漏检复发
- [x] 真实编译 1/1 PASS、专项测试 5/5；修复后的布局已同步部署目录（无需重建 App）

**备忘**：EPL 转译器对 `设置控件文本` 的字符串参数是原样透传，编译期不校验控件是否存在；多窗口案例务必做「代码页引用控件名 ↔ 窗体 JSON」交叉校验，不能只看编译通过。

### 27.4 用户副本未收到修复（同版本复用）二次修复

**症状**：内置案例修复后，用户反馈“点击每个按钮还是会弹出来”。

**根因**：`LearningSampleStore.GetWritableSamplePath` 对**同版本**案例直接复用用户文档目录里的旧副本：`C:/Users/Administrator/Documents/EplStudio/Samples/EplLocalizationSuiteWorkbench`（版本 1.0.0，控件名仍是错的 `资标题签状态` 等）。编译验证通过的是内置样例，用户实际运行的是旧副本。

- [x] 内置案例版本 `1.0.0 → 1.0.1`，下次从菜单打开会自动创建 `-v1.0.1` 的全新正确副本（不覆盖用户文件）
- [x] 同时直接修复用户当前旧副本的 4 个布局文件（`资/格/校/总标题签状态` → `资/格/校/总状态`），备份在 `verification-temp/backup_user_localization_suite/`，只改控件名，不动用户其他内容
- [x] 用户副本 4 个代码页「引用控件名 ↔ 布局 JSON」交叉校验全部 OK；真实编译 PASS、专项测试 5/5

**备忘**：教学案例修复后必须同时检查用户文档副本（`Documents/EplStudio/Samples/<案例>`）。同版本复用机制意味着只改内置样例不会送达用户；正确做法是**递增案例版本**，并对已打开的旧副本做定点修补（先备份）。

## 附：完整课程大纲（3504 行附件）落地总规划

**来源**：用户再次提供《ELP完善计划书.txt》完整大纲（3504 行，36 节；从「自动打包脚本」到「编码规范」），要求“帮我规划好计划”。上一份多语言附件只是其中第 29 节；本规划把全部大纲纳入统一路线图。

### A. 大纲分节与现状映射

| 大纲节 | 主题 | 现有覆盖 | 状态 |
|---|---|---|---|
| 1 自动打包脚本 | build/publish/Debug/Release/自包含/单文件 | `PackagingAndCiLab`、构建脚本 | 已有案例，待补 IDE 内一键发布入口 |
| 2 发布后自动检测 | restore/clean/build/publish、命名规范 | 验证脚本 | 部分覆盖 |
| 3 版本管理与更新 | 主/次/修订/预发布 | 课程版本链、`LearningSampleStore` | 部分覆盖 |
| 4 日志与监控 | Trace→Critical 分级 | `AppLog`、`RuntimeLogViewer`、`FileWatcherLogDemo` | 已有 |
| 5 全局异常捕获 | UI/后台/未观察/取消 分类 | `EplExceptionHandlingLab`、App catch | 已有案例 |
| 6 资源释放 | GC/IDisposable | 组件 Dispose、`MemoryAndDisposalLab` | 已有 |
| 7 安全与权限 | 参数化 SQL、路径、脱敏 | `SecurityByDesignLab` | 已有 |
| 8 性能调优 | 测量、缓存 | `DiagnosticsAndPerformanceLab` | 已有 |
| 9 单元测试 | 命名/Arrange-Act-Assert | `UnitTestingBasics`、`TestingAdvancedLab` | 已有 |
| 10 依赖注入 | 属性注入、依赖倒置 | `DesignerMvvmWorkbench`、语言服务可注入 provider | 部分覆盖 |
| 11 配置管理 | 配置变更实时/重启 | `ConfigDebugPanel`、设置持久化 | 已有 |
| 12 主题与样式 | 主题切换 | 设计器主题、IDE 外观 | 已有 |
| 13 拖拽与文件选择 | OpenFileDialog/DragDrop | 课程/样例部分使用 | 待补专项案例 |
| 14 剪贴板 | Clipboard | 编辑器内部使用 | 待补专项案例 |
| 15 系统托盘 | NotifyIcon | `TrayLifecycleDemo` | 已有 |
| 16 开机自启 | 注册表/启动文件夹 | 课程提及 | 待补专项案例 |
| 17 单实例运行 | Mutex | IDE 启动逻辑 | 部分覆盖 |
| 18 窗口管理 | 多窗体/传值 | `EplWindowFlow*`、`DesignerMultiWindowWorkbench` | 已有 |
| 19 消息通知 | Toast/通知中心 | 状态栏/日志 | 待补专项案例 |
| 20 设备通信基础 | 串口/TCP/UDP | `SerialPortDemo`、`NetworkDebugWorkbench` | 已有 |
| 21 Modbus 实战 | 01–06 功能码 | `ModbusTestBench`、`ModbusTcpLoopback` | 已有 |
| 22 PLC 通信 | 西门子/欧姆龙/CIP | OPC UA/FINS/EtherNet-IP 案例 | 已有 |
| 23 相机视觉通信 | 触发/取像/结果 | 未见独立案例 | **缺口** |
| 24 报警管理 | 报警产生/确认/记录 | `IndustrialAlarmEventDemo` | 已有 |
| 25 生产流程控制 | 步骤/联锁/追溯 | `IndustrialOeeAndonDemo` 等 | 已有 |
| 26 数据存储 | SQLite/文件/备份 | `SqliteDataAccess`、`EfCoreMigrationsLab` | 已有 |
| 27 报表导出 | 分页/HTML/CSV | `EplReportPrintLab`、ReportFunctions | 已有 |
| 28 权限与用户管理 | 登录/角色/权限 | `AdminPortalWorkbench` | 已有 |
| 29 多语言 | resx/ILanguageService/语言包 | 阶段 25–27（C# + EPL 双版本） | 刚完成 |
| 30 日志系统 | 结构化日志/脱敏 | 第 4 节 + `DiagnosticsAndPerformanceLab` | 已有 |
| 31 异常处理 | 分类/重试/兜底 | 第 5 节 + `EplExceptionHandlingLab` | 已有 |
| 32 程序更新 | 自动更新/版本检查/回滚 | `LearningSampleStore` 版本升级（案例级） | **缺口：应用级更新** |
| 33 安全防护 | HTTPS/密钥/防篡改 | 第 7 节 | 已有 |
| 34 性能优化 | 异步/缓存/启动 | 第 8 节 | 已有 |
| 35 测试方案 | 单元/集成/模拟设备 | `TestingAdvancedLab`、全量回归 983 测试 | 已有 |
| 36 部署与发布/运维监控/项目结构/编码规范 | 打包、诊断包、MVVM 分层 | `PackagingAndCiLab`、诊断包 | 部分覆盖 |

### B. 分阶段路线（按缺口优先、依赖顺序）

> **界面优先原则**（本轮新增，见「一、目标与原则」第 6 条）：下列路线图从第 33 阶段起，EPL 侧一律**先交付多窗口工作台**，控制台分课只作可脚本化回归的补充。28/29/30 三个阶段历史上只交付了控制台分课，已列入「十、界面化补齐」按界面形态补齐工作台。

- [x] **第 28 阶段：程序更新与版本管理（大纲 3/32）**：应用级「检查更新 → 下载 → 校验 → 应用 → 失败回滚」规则层 + C# 课程案例 + EPL 分课对照；复用 `LearningSampleStore` 的版本语义；真实编译 + 测试。**（已交付控制台分课；界面版待补 → 第十节 P0）**
- [x] **第 29 阶段：相机视觉通信（大纲 23）**：触发/取像/结果解析的离线模拟（不依赖真实相机），C# 课程规则层 + 工业案例扩展；明确硬件边界。**（已交付控制台分课；界面版待补 → 第十节 P0）**
- [x] **第 30 阶段：桌面交互能力合集（大纲 13/14/16/17/19）**：拖拽与文件选择、剪贴板、开机自启、单实例、消息通知——已交付 EPL 分课 + 规则层。**（控制台-only；界面版待补 → 第十节 P0，这是五个主题里最依赖真实控件交互的一组）**
- [x] **第 31 阶段：发布与运维一体化（大纲 1/2/36）**：IDE 内一键发布入口（build→restore→clean→publish→命名→自检测）、诊断包（配置摘要/近期日志/报警记录，不含敏感数据）。**（已是 IDE 界面入口，形态正确）**
- [x] **第 32 阶段：架构规范落地（大纲 10/36）**：View/ViewModel/Core/Infrastructure 分层模板项目；把语言服务 DI、日志、配置按接口注入重构为可复制范例。
- [ ] **第 33 阶段：程序更新与版本管理·界面化（大纲 3/32）**：新建 `EplUpdateSuiteWorkbench`（总览 + 版本比较 / 更新检查 / 哈希校验 / 备份回滚 / 发布清单 五子窗），把第 28 阶段的规则层接到「检查更新」「校验并应用」「回滚」按钮上；工作台为主交付，`EplUpdateLessons` 保留为 `--all` 回归。
- [ ] **第 34 阶段：相机视觉通信·界面化（大纲 23）**：新建 `EplVisionSuiteWorkbench`（总览 + 触发配置 / 帧预览 / 结果判定 / 阈值与重试 / 硬件边界 五子窗），触发模式用下拉框、判定阈值用滑条、判定结果用状态色与图像框呈现；全程离线模拟帧，不碰真实相机。
- [ ] **第 35 阶段：桌面交互能力·界面化（大纲 13/14/16/17/19）**：新建 `EplDesktopInteractionSuiteWorkbench`（总览 + 文件拖拽 / 剪贴板 / 开机自启 / 单实例 / 消息通知 五子窗），拖拽目标区、剪贴板读写按钮、托盘图标、通知气泡全部用真实控件演示；默认关闭需授权的项（开机自启）在界面上明确标注。
- [ ] **第 36 阶段：集合进阶·界面化（原 8.5 候选 1）**：新建 `EplCollectionAdvancedSuiteWorkbench`（自定义排序 / 字典遍历与 `TryGetValue` 封装 / 去重统计报表 / 遍历删除边界 四子窗），报表用 DataGrid 类控件呈现，去重统计用进度条 + 计数标签。
- [ ] **第 37 阶段：数值与格式化专项·界面化（原 8.5 候选 2）**：在 `EplBasicsSuiteWorkbench` 的「转换与格式化」子窗扩展 `CultureInfo` 本地化、`decimal` 金额精度、自定义格式串与 `MidpointRounding` 舍入模式；用同一输入框并排展示不同区域/舍入的输出差异。
- [ ] **第 38 阶段：错误门诊·界面化扩展（原 8.5 候选 3）**：把 `EplCompileErrorClinic` 并入工作台形态，本轮踩到的 4 个真实边界（索引强制转整数、void 数组方法当表达式、链式方法调用、十六进制小写）各给「错误代码 → 触发示例 → 修复写法」三栏界面。
- [ ] **第 39 阶段：网络回环测试稳定性（原 8.5 候选 5）**：给固定端口用例加动态端口或串行 collection，消除全量测试偶发超时；这是测试基建，不涉界面，保留原形态。

### C. 每阶段统一验收标准

1. **界面优先**：EPL 侧新增能力必须交付**多窗口工作台**（真实控件联动），控制台分课只作 `--all` 可脚本化回归的补充；纯 IDE 内置能力（如一键发布）则用 IDE 菜单/对话框交付。纯控制台交付的新增项不再接受，除非明确属于测试基建。
2. 真实编译宿主构建 0 错误 0 警告；工作台每个子窗真实编译通过；控制台补充案例 `--all` 自检无 `[失败]`。
3. **界面验收**：工作台每个子窗都能点击/选择/输入后看到输出反馈（状态色、计数、日志、报表），不是静态文本；代码页引用的控件名必须与窗体 JSON 交叉校验一致（阶段 27.3 教训）。
4. 新增规则层必须接入 `EplStudio.Tests`，覆盖正常/边界/失败路径；新增工作台案例需配 `XxxSampleTests` 锁定窗体数、控件契约与文档版本。
5. 全量回归不得低于阶段起点数量（当前 **1003/1003**）。
6. 新增案例必须登记：菜单、`samples/README.md`、课程 README/学习路线、计划书；递增课程版本并同步全部断言。
7. 修改内置样例后必须检查用户文档副本（`Documents/EplStudio/Samples/<案例>`）：同版本会复用旧副本，需递增版本并对已打开副本做定点修补（阶段 27.4 教训）。
8. 涉及用户生产数据/真实设备/网络凭据的内容一律只做离线模拟，明确安全边界。

## 第 28 阶段：程序更新与版本管理

- [x] C# `UpdateAndVersioningLab`：语义化版本比较（预发布低于正式版）、NeedsUpdate、哈希校验、备份回滚、发布清单，`--all` 6 条自检
- [x] EPL `EplUpdateLessons`：同主题 6 课；EPL 版版本比较用逐段 Parse + TryParse，预发布后缀先截取数字段
- [x] 菜单/索引/文档登记，课程版本 `1.5.9 → 1.6.0`（5 处断言同步）

**验证**：C#/EPL 真实编译通过，课程自检 6/6；`EngineeringPracticeCasesTests` 规则层测试通过。

## 第 29 阶段：相机视觉通信（离线模拟）

- [x] C# `MachineVisionLab`：触发模式白名单、帧结构、结果解析、判定阈值、重试超时、安全边界；规则层补 `IsValidTrigger` / `Decide`
- [x] EPL `EplVisionLessons`：同主题 6 课，纯离线不碰真实相机
- [x] 全案例明确硬件边界：模拟帧与结果，不自动改设备

**验证**：真实编译 + `--all` 6/6 自检，规则测试通过。

## 第 30 阶段：桌面交互能力合集

- [x] C# `DesktopInteractionLab`：文件拖拽/选择白名单（扩展名 + 1 MiB 上限）、剪贴板、开机自启（默认关闭需授权）、单实例、三级通知
- [x] EPL `EplDesktopInteractionLessons`：同主题 6 课，离线演示
- [x] 规则层 `IsAllowedFile` / `IsValidNotification`

**验证**：真实编译 + `--all` 6/6 自检，规则测试通过。

## 第 31 阶段：发布与运维一体化

- [x] `src/EplStudio.App/Publishing/ReleasePipeline.cs`：六步发布流程（restore→clean→build→publish→命名→自检测）、产物校验、包名规范化；诊断包脱敏（Password/Token/ApiKey/Secret/Credential）
- [x] MainWindow「项目」菜单新增「一键发布（C# 项目 · Release + 自检测）」「生成诊断包（脱敏）」：真实调用 dotnet CLI，日志反馈；诊断包写入 `Documents/EplStudio/Diagnostics/`
- [x] `ReleasePipelineTests` 12 个测试
- [x] **修复一键发布 MSB1003 异常弹窗**：新增规则层 `PublishTargetResolution` / `PublishTargetEnvironment` / `ResolvePublishTarget`（目录、project.json、.csproj、.sln、多项目歧义、路径缺失全解析）与 `MissingRequirements`；菜单入口前置解析，EPL/轻量工程给可操作提示且**不抛异常**，CLI 改用 `ArgumentList` + `WorkingDirectory` + 强制 UTF-8，自检测用真实产物并列出缺失项

**验证**：12/12 发布流程测试通过；真实文件系统端到端 8/8 PASS；全量回归 **1003/1003**；App 构建 0 错误 0 警告。

## 第 32 阶段：架构规范分层模板

- [x] C# `ArchitectureLayersLab`：View/ViewModel/Core/Infrastructure 四层模板；`IDeviceService` 接口 + `SimulatedDeviceService` 离线实现；依赖方向规则、命名规范（I 开头/Service 结尾）
- [x] 菜单/课程文档/索引/测试清单同步；课程版本保持 1.6.0
- [x] `ArchitectureLayersTests` 3 个测试（依赖方向、命名、DI 行为）

**验证**：案例 `--all` 4/4 自检，App 构建 0 错误 0 警告。

### 28–32 总验证

| 项目 | 结果 |
|---|---|
| 7 个新教学案例（4 C# + 3 EPL）真实编译 | **7/7 PASS，0 警告**；控制台 `--all` 自检全通过 |
| 新增测试 | `EngineeringPracticeCasesTests` 5 + `ReleasePipelineTests` 3 + `ArchitectureLayersTests` 3 = 11 个 |
| 全量回归 | **994/994**（阶段起点 983 → +11） |
| 部署同步 | 7 案例 + 课程 manifest/文档已同步 `bin/Debug/net8.0-windows/samples/`；App 重建 0 错误 |

### 28–32 踩坑备忘

1. EPL 参数名过短（如 `左` / `实际`）会被误判为窗体控件，报 `EPL3001 组件方法只能在窗体程序中调用`；改为明确参数名（`左版本` / `实际哈希`）。
2. `返回 表达式` 在 EPL 不支持复杂比较与链式调用；先存 `逻辑 结果 = ...` 再返回。
3. 预发布版本 `1.2.0-rc.1` 第三段 `0-rc` 直接 `整数.Parse` 会抛 FormatException；先 `IndexOf("-")` 截取数字段，用 `TryParse`。
4. 课程版本升级必须同步 5 处断言（EplBasics/DateTime/MultiWindow/NewCurriculum/String CapabilityTests）。
5. 一键发布 handler 用 `async void` + Task.Run 调用 dotnet CLI；产物自检测用规则层 `VerifyOutput`，避免信任 CLI 退出码。

---

## 十、界面化补齐清单（本轮新增）

> **背景**：本轮按「界面优先」原则复核全部已完成阶段，发现第 28/29/30 阶段历史上只交付了**控制台分课**，没有配套的多窗口工作台；而第 31（IDE 菜单入口）与 32（C# 分层模板）本身已是界面或工程形态，无需补。下表把需要从控制台形态改成界面形态的项集中登记，下一轮按 P0 → P1 顺序照单开工，不再散落在各处。

### 10.1 P0　控制台-only 阶段补界面工作台

| 待补工作台 | 对应阶段 / 大纲 | 建议子窗（总览 + N） | 复用的既有规则层 / 分课 | 界面化重点（真实控件联动） |
|---|---|---|---|---|
| `EplUpdateSuiteWorkbench` | 第 28 阶段 / 大纲 3、32 | 版本比较 / 更新检查 / 哈希校验 / 备份回滚 / 发布清单 | `EplUpdateLessons` 6 课、`EngineeringPracticeCasesTests` | 「检查更新」「校验并应用」「回滚」三个按钮即时反馈；版本比较用两个输入框 + 结果标签；哈希校验用进度条 + 状态色 |
| `EplVisionSuiteWorkbench` | 第 29 阶段 / 大纲 23 | 触发配置 / 帧预览 / 结果判定 / 阈值与重试 / 硬件边界 | `EplVisionLessons` 6 课、`IsValidTrigger` / `Decide` | 触发模式用下拉框、判定阈值用滑条、判定结果用状态色 + 模拟帧预览框；全程离线，不碰真实相机 |
| `EplDesktopInteractionSuiteWorkbench` | 第 30 阶段 / 大纲 13、14、16、17、19 | 文件拖拽 / 剪贴板 / 开机自启 / 单实例 / 消息通知 | `EplDesktopInteractionLessons` 6 课、`IsAllowedFile` / `IsValidNotification` | 拖拽目标区、剪贴板读写按钮、托盘图标、通知气泡全部用真实控件；开机自启默认关闭并在界面标注「需授权」 |

**验收**：三个工作台各 6 窗体；每子窗「输入 → 校验 → 处理 → 输出 → 边界说明」五段式；真实编译 0 错误 0 警告；控件名 ↔ 窗体 JSON 交叉校验通过；递增课程版本并同步断言。

### 10.2 P1　把路线图新候选固定为界面形态

| 待建界面 | 来源 | 形态 |
|---|---|---|
| `EplCollectionAdvancedSuiteWorkbench` | 8.5 候选 1 集合进阶 | 自定义排序 / 字典遍历与 `TryGetValue` 封装 / 去重统计报表 / 遍历删除边界；报表用 DataGrid 类控件，去重统计用进度条 + 计数标签 |
| `EplBasicsSuiteWorkbench` 扩展子窗 | 8.5 候选 2 数值与格式化 | 在既有「转换与格式化」子窗扩展 `CultureInfo` 本地化、`decimal` 金额精度、自定义格式串与 `MidpointRounding`；同一输入框并排展示不同区域/舍入的输出差异 |
| `EplCompileErrorClinic` 工作台化 | 8.5 候选 3 错误门诊 | 4 个本轮真实边界（索引强制转整数、void 数组方法当表达式、链式方法调用、十六进制小写）各给「错误代码 → 触发示例 → 修复写法」三栏界面 |
| 网络回环测试稳定性 | 8.5 候选 5 | 测试基建，不涉界面，保留脚本/配置形态（唯一例外） |

### 10.3 形态判定速查（下一轮开工前先过这张表）

| 能力类型 | 主交付形态 | 控制台是否保留 |
|---|---|---|
| EPL 语言能力 / 控件能力 / 工业流程 | 多窗口工作台（总览 + 子窗，真实控件联动） | 保留，作 `--all` 可脚本化回归 |
| IDE 内置能力（发布、诊断包、语言切换） | IDE 菜单 / 对话框 / 状态栏 | 不适用 |
| C# 工程实践（分层、设计模式） | C# 课程案例（含设计器驱动的工作台） | 保留规则层与测试 |
| 测试基建（端口、串行、CI 稳定性） | 脚本 / runsettings / 测试代码 | 即为主形态 |
