# EPL ↔ C# 能力边界对照（EPL 侧）

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplBoundarySuiteWorkbench`](../EplBoundarySuiteWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：用 EPL 自己把「能做什么 / 必须走 C#」讲清楚。与 `ProgrammingFundamentalsCourse/EplToCSharpTranslationLab`（用 C# 写的 16 项翻译表）互补：那边是 C# 视角，这边是 EPL 视角。

**先修条件**：`EPL 编程基础与应用课程`；了解 IDE 里可以切换工程语言为 C#。

## 运行

按 F5 运行，输入 `1`–`4` 或 `0` / `--all`。纯输出，无副作用。

| 课 | 范围 | 条目 |
|---|---|---|
| 1 | EPL 基础语法 | 1–3：变量/运算、分支/循环、一维数组与基础集合 |
| 2 | EPL 类型子集 | 4–7：子程序、类/结构体/接口/枚举、异常、可空值类型 |
| 3 | EPL 内置命令 | 8–11：文件配置、数据库、网络、窗体与系统 |
| 4 | 必须走 C# | 12–16：LINQ/Lambda、泛型定义、异步并发、高级类型特性、工程化 |

## 一句话结论

> EPL 是编译为 C# 的**中文风格子集**，不是完整 C#。能声明 ≠ 能直接跑（例如自动索引器只生成 `get` 骨架）。需要 LINQ、泛型定义、`async-await`、自定义构造函数、反射、EF Core 迁移、ASP.NET Core、xUnit 等能力时，把工程语言设为 C# 并写 `.cs` 代码页。

## 与现有资料的关系

- `docs/语言规范.md` 第 2 节是权威能力表，第 7 节是已知边界。
- `EplToCSharpTranslationLab`：16 项逐条 EPL→C# 翻译（C# 侧）。
- `ProgrammingFundamentalsCourse/AdvancedTopics`：泛型、LINQ、多态、异步文件 I/O 的 C# 实作。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e`，断言生成 C# 含 16 个条目编号文本与 4 个课程序号。
## 整套基础清单归档（第 20 阶段补充）

《ELP完善计划书》把 C# 整套基础拆成 33 个主题块并逐块判定处置：8 块已覆盖、4 块本轮补语言能力、8 块教学/边界说明、16 块为 C# 专属不实现。完整决策表见 `docs/ELP完善计划书.md`，语言层归档见 `docs/语言规范.md` 第 7 节「整套基础清单的能力归档」。

本轮新增的可运行对照案例：`EplBasicsSuiteWorkbench`（数值与数学 / 转换与格式化 / 数组工具 / 列表操作 / 字典与集合 / 队列与边界）与 `EplBasicsLessons`（10 课自测）。它们演示了"清单里哪些属于 EPL、哪些必须切 C#"：EPL 支持一维数组、泛型集合的**使用**、数学与转换、Parse/TryParse；不支持 LINQ/Lambda、泛型定义与约束、async-await、自定义构造函数、运算符重载，以及 EF Core / ASP.NET Core / DI / JWT / Docker / Git 等 .NET 生态与工程实践。
