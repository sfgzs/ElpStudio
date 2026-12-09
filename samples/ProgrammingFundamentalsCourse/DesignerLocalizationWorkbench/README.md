# C# 设计器案例：多语言与区域格式

界面仍由 `forms/MainForm.json` 生成，但**所有可见文本在运行时由 C# 字典替换**：设计器里的 Text 只是初始预览值。案例同时演示 `CultureInfo`、金额格式与 UTC 时间的正确处理方式。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开工程并按 F5：下拉框选 `中文` / `English`，点“应用语言”，标题、说明、标签、按钮、金额和状态栏一起切换。底部状态栏会显示当前语言与固定的 UTC 示例时间。

## 教学点

- **界面文本不硬编码在设计器里**：`LocalizationRules.GetText(key, language)` 是单一数据源，切换语言只更新控件属性，不改 `forms/*.json`。这比把两套界面存成两份 JSON 更可维护。
- **区域格式 vs 稳定格式**：`FormatAmount` 用 `zh-CN` / `en-US` 的 `N2` 格式；`FormatUtc` 用 `CultureInfo.InvariantCulture` 固定 `yyyy-MM-dd HH:mm:ss 'UTC'`。前者面向人，后者面向日志、持久化和跨系统交换。
- **UTC 不受本机时区影响**：`FormatUtc` 先 `ToUniversalTime()`，再格式化；`FormatLocal` 作为对照，展示同一时刻按区域文化显示会不同。本课程 `OrmComparison` 的 UTC 时间戳、`PricingRules` 的 `InvariantCulture` 修复都是同一条原则。
- 未知语言键会抛 `ArgumentException`，未知语言名被 `NormalizeLanguage` 回退到中文，避免把异常暴露给界面。
- 设计器 `ComboBox.Items` 用 `|` 分隔，`Button.ClickHandler="应用语言"` 由生成器绑定到 `Click`；控件事件契约与其余 C# 设计器案例一致。

## 文件职责

| 文件 | 说明 |
|---|---|
| `forms/MainForm.json` | 控件与坐标，Text 为初始预览 |
| `MainForm.cs` | 读取语言选择、批量更新控件文本 |
| `LocalizationRules.cs` | 可单测的文本字典、语言规范化、金额/UTC 格式化 |
| `Program.cs` | `[STAThread] Main` |
| 构建期 `Designer.g.cs` | 控件字段、`InitializeComponent()`、事件绑定 |

## 练习

1. 增加第三种语言（如 `日本語`），补字典项与 `CultureFor` 分支，并加一条 `NormalizeLanguage` 测试。
2. 为 `FormatAmount` 写 `[Theory]`，覆盖 `1234.50m`、零、负数在两种语言下的输出。
3. 把示例时间改成本机 `DateTime.Now`，观察 `FormatUtc` 与 `FormatLocal` 的差异。

## 边界

这是最小本地化演示，没有 `.resx` 资源程序集、卫星程序集、右到左布局或翻译工作流；金额用固定 `CNY`/`USD` 文本而不是真实汇率。`zh-CN` / `en-US` 数字分组在本例输出相同（逗号 + 点），差异主要体现在文本与区域文化对象上。
