# EPL 设计器属性代码控制工作台

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

**学习目标**：理解「属性面板」不是设计期静态配置，而是运行时可读可写的一份属性目录；掌握 `设置窗体属性(窗体名, 属性名, 值)` 与 `取窗体属性(窗体名, 属性名)`。

**先修条件**：`EPL 编程基础与应用课程`（变量、子程序、事件）；会在窗口设计器里选中窗体并修改右侧属性。

## 运行步骤

1. 从「文件 → 教学案例 → EPL 语言与能力实训」打开本案例，按 F5 运行。
2. 点击「读取当前属性」：状态区列出 标题 / 窗口尺寸策略 / 画布水平滚动条 / 画布垂直滚动条 / 主题 的当前值。
3. 点击「用代码改标题」「固定外框 Manual」「两条滚动条可见」「切换明暗主题」，逐项观察窗口外观变化。
4. 回到设计器，在属性面板里改同一个属性（例如把「画布水平滚动条」改成 `Disabled`），再运行；对比设计期设置与代码设置的先后关系。
5. 点击「专用函数对照」：用 `设置窗体标题` 改标题，再用统一 API 读回，确认两条路径读写同一份值。
6. 点击「恢复初始属性」：把 5 项属性写回初始值。

## 关键 EPL 能力

| EPL 调用 | 作用 |
|---|---|
| `取窗体属性("MainForm", "标题")` | 读取属性当前运行值，统一返回文本 |
| `设置窗体属性("MainForm", "标题", "新标题")` | 写入属性，立即作用到 `Window` / `Canvas` / `ScrollViewer` |
| `设置窗体属性("MainForm", "窗口尺寸策略", "Manual")` | 枚举值只允许 `Auto / Manual / Width / Height` |
| `设置窗体属性("MainForm", "画布水平滚动条", "Visible")` | 枚举值只允许 `Auto / Visible / Hidden / Disabled` |
| `设置窗体属性("MainForm", "主题", "深色")` | 主题允许 `浅色 / 深色 / Light / Dark` |

属性名可用中文名，也可用 `DesignerPropertyCatalog` 里的英文别名（如 `Title`、`SizeToContentMode`）。传入非法值会抛出带可用值清单的 `ArgumentException`，不会静默忽略。

## 能力边界与安全说明

- 这是 **EPL 窗体侧** 的统一属性接口；C# 设计器工程对应的是 `设计器.Get/Set/Reset` 与 `GetControl/SetControl`（见 `ProgrammingFundamentalsCourse/CSharpDesignerWorkbench/README.md`）。
- EPL 侧当前只开放**窗体级**统一属性；控件属性仍用 `设置控件文本`、`设置控件位置` 等专用函数。
- `名称` 是编译期确定的只读属性，运行时写入会报错。
- EPL 侧没有 `Reset()`：请像本案例一样，先记录初始值，再显式写回。
- 窗口宽度在设计器中指**客户区**；`Auto` 会按画布自适应，避免出现无条件的横/纵滚动条。

## 自动验证

`EplNewCurriculumSampleTests` 会解析 `forms/MainForm.json` 与 `forms/MainForm.e`，转译并断言生成代码同时包含 `Epl_SetFormProperty` 与 `Epl_GetFormProperty`，以及 5 个中文属性名。案例不访问网络、数据库或真实设备。
