# EPL 正则工作台

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplDiagnosticsSuiteWorkbench`](../EplDiagnosticsSuiteWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：把 `InputValidationDemo` 的手工校验升级为可配置规则，掌握 `正则.匹配 / 查找 / 替换 / 分割`。

**先修条件**：`InputValidationDemo`；`EplSyntaxLessons` 第 1 课。

## 运行

按 F5 运行，输入 `1`–`4` 或 `0` / `--all`。全部使用固定字符串，离线可重复。

| 课 | EPL 调用 | 生成 C# | 断言 |
|---|---|---|---|
| 1 | `正则.匹配(文本, 模式)` | `Regex.IsMatch` | 设备编号格式、大小写敏感 |
| 2 | `正则.查找(文本, 模式)` | `Regex.Match` | `Match.ToString()` 返回匹配文本 |
| 3 | `正则.替换(文本, 模式, 替换文本)` | `Regex.Replace` | 日志脱敏后不再出现长数字串 |
| 4 | `正则.分割(文本, 模式)` | `Regex.Split` | 按 `[,;]` 切成 3 段 |

## 与手工校验的对比

`InputValidationDemo` 用 `int.TryParse` + 范围判断，适合结构化数值；正则适合**文本形状**（编号、HEX、邮箱前缀）。两者可以组合：先 `Trim()`，再正则判形状，最后做数值/范围校验。

## 安全边界

- 不要把用户输入直接拼进正则模式：特殊字符会改变语义，还可能造成灾难性回溯。
- 嵌套结构（JSON、HTML、表达式）不要用正则硬解析，用专门的解析器。
- EPL 便捷调用没有超时参数；生产环境用 C# `Regex` 的 `matchTimeout`，避免恶意输入拖死线程。
- 脱敏只是**显示层**处理，原始敏感值仍可能留在内存或上游日志中。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e` 并断言生成 C# 含 `Regex.IsMatch` / `Regex.Match` / `Regex.Replace` / `Regex.Split`。
