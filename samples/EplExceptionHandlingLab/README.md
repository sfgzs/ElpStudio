# EPL 异常处理与诊断实训

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplDiagnosticsSuiteWorkbench`](../EplDiagnosticsSuiteWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：把课程第 11 项的「`Convert.ToInt32` 捕获」扩展为完整的异常模型：typed catch、多捕获顺序、`最后` 清理、显式防御与错误定位。

**先修条件**：`EPL 编程基础与应用课程` 第 3、11 项；`EplSyntaxLessons` 第 1 课。

## 运行

按 F5 运行，输入课号 `1`–`5` 或 `0` / `--all`。全部使用内存与字符串，不写文件、不联网、不改系统设置。

| 课 | 内容 | 断言 |
|---|---|---|
| 1 | `尝试 { Convert.ToInt32 } 捕获(异常 错误)` | 非数字输入被捕获，给回退值而不崩溃 |
| 2 | typed `捕获(参数异常 …)` 在前、通用 `捕获(异常 …)` 在后 | 未被映射的 `FormatException` 落到通用分支 |
| 3 | `最后 { … }` | 无论是否捕获都会执行，用于释放资源 |
| 4 | 除零与范围校验 | 显式检查优先于让运行时抛异常 |
| 5 | 诊断路径 | 错误行号映射、运行日志目录、脱敏要求 |

## 关键结论

- EPL 支持 typed/untyped catch 与 `finally`；异常对象用 `错误.Message` 读取说明。
- **typed catch 只映射三种类型**：`异常`(Exception)、`IO异常`(IOException)、`参数异常`(ArgumentException)。写 `格式异常` 等未映射名字会得到 `CS0246`，`FormatException` 必须靠通用 `捕获(异常 …)` 或切到 C# 精确捕获。
- 捕获顺序必须从具体到通用，否则具体分支永远不可达。
- `最后` 适合清理，但不要把「业务成功」写在这里；成功结果仍应放在 `尝试` 末尾。
- 对可预期错误（空输入、非数字、除零、越界）优先做**显式校验**，异常留给真正意外的失败。

## 能力边界

EPL 不支持自定义异常类的完整层次设计、异常筛选器（`when`）与 `async` 异常聚合；复杂场景请用 C# 工程。日志目录为 `%LOCALAPPDATA%\EplStudio\Logs`，不要在其中写入密码、令牌或凭据。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e` 并断言生成 C# 含 `try` / `catch` / `finally` 与 `Convert.ToInt32`，以及 5 个课程序号。
