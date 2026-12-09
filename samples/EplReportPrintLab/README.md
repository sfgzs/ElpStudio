# EPL 报表与打印预览工作台

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplReportSuiteWorkbench`](../EplReportSuiteWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：使用语言规范已实现但原先没有教学案例的 `分页报表文本 / 导出报表打印预览 / 导出报表CSV`，理解分页、CSV 转义与「拒绝覆盖」的安全边界。

**先修条件**：`FileDeskTutorial`（文件管理器沙箱）；`EplExceptionHandlingLab`。

## 运行

按 F5 运行，输入 `1`–`4` 或 `0` / `--all`。第 1 课纯内存；第 2、3 课会在**程序当前工作目录**写 `report-preview.html` 与 `report.csv`，重复运行时会捕获「目标已存在，拒绝覆盖」并给出说明，因此可重复执行。

| 课 | EPL 调用 | 生成 C# |
|---|---|---|
| 1 | `分页报表文本(行, 标题, 每页行数?)` | `ReportFunctions.ExportPagedText` |
| 2 | `导出报表打印预览(行, 标题, HTML路径, 每页行数?)` | `ReportFunctions.ExportHtmlPreview` |
| 3 | `导出报表CSV(行, 路径)` | `ReportFunctions.ExportCsv` |
| 4 | 边界说明 | — |

二维行集合写法：`变量 行 = [["编号", "设备"], ["1001", "温度传感器"]];`

## 边界（必须知道）

- 分页文本最多 100000 行、单页 1–1000 行、单元格最多 4096 字符；所有行列数必须一致。
- 导出目标已存在时**拒绝覆盖**，不会静默替换；这是安全设计，不是 bug。
- CSV 使用 UTF-8 无 BOM，自动转义逗号、双引号与换行。
- **打印预览是 HTML 报告，不等于 PDF，也不替代真实打印机**。语言规范提到的「原生打印机枚举与打印」由宿主打印组件提供，EPL 便捷命令只覆盖上述 3 个报表函数；不要在案例里硬写不存在的 `打印文本` 命令，否则会生成悬空调用。
- 不要把这些函数当成事务性写入：一次导出要么成功生成，要么明确报错。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e`，断言生成 C# 含 `ExportPagedText` / `ExportHtmlPreview` / `ExportCsv` 与 4 个课程序号；真实构建与 `--all` 自测由 `verification-temp/verify_epl_new_samples.py` 完成。
