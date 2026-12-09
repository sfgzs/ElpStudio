# EPL 常见编译错误排查手册

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplBoundarySuiteWorkbench`](../EplBoundarySuiteWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：把本项目真实踩过并修好的 6 个坑整理成「症状 → 原因 → 修复」对照，让初学者能自己定位同类问题。错误示例只作为**文本输出**，案例本身保持可编译。

**先修条件**：会看 IDE 错误列表；`EplSyntaxLessons`（知道生成代码与 EPL 源码的对应关系）。

## 运行

按 F5 运行，输入 `1`–`4` 或 `0` / `--all`。纯输出，无副作用。

| 课 | 病例 | 错误 |
|---|---|---|
| 1 | ① 中文事件名被替换 | `CS1061` 悬空事件处理器 |
| 1 | ② 按钮点击无反应 | `MouseLeftButtonUp` 被 `Handled` |
| 2 | ③ Canvas 坐标 | `ArgumentException: 24 不是 Left 的有效值` |
| 2 | ④ 自动索引器 | `CS0501 get 必须声明主体` |
| 3 | ⑤ 异常类型名 | `CS0246 格式异常` |
| 3 | ⑥ 可空注解（C# 工程） | `CS8632` |
| 4 | 通用排查顺序 | — |

## 修复要点速查

- **中文标识符**：设计器生成事件名时不能把中文控件名全替换成下划线；生成器只绑定确实声明的实例方法。
- **Button 用 `Click`**：`MouseLeftButtonUp` 会被 `ButtonBase` 标记 `Handled`，实例处理器收不到。
- **坐标是 double**：`Canvas.Left/Top` 只接受 `double`，生成 `24.0` 而不是 `24`。
- **typed catch 白名单**：只有 `异常 / IO异常 / 参数异常`，其它用通用捕获或切 C#。
- **STA 入口**：WPF 窗体需要 `[STAThread]`；顶层语句入口由编译宿主自动包装。
- **CS8632**：`project.json` 工程没有 `.csproj`，编译宿主默认 `Annotations`，源码顶部可补 `#nullable enable annotations`。

## 排查顺序

1. 看错误码与 `.e` 行号（错误列表双击跳转）。
2. 区分「生成代码错」还是「自己写的 EPL 语法不受支持」——查 `docs/语言规范.md` 第 2、7 节。
3. 窗体高频坑：中文控件名、double 坐标、STA 入口、事件绑定。
4. 运行期异常看 `%LOCALAPPDATA%\EplStudio\Logs`；日志不要写凭据。
5. **修复样例后必须升课程版本**，否则用户本地旧副本不会被覆盖。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e`，断言生成 C# 含 6 个病例编号与 `CS1061` / `CS0501` / `CS0246` / `CS8632` 等错误码文本。
