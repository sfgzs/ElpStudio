# 三步向导导航示例

> **已并入综合工作台**：本案例已并入 [`EplWindowUiSuiteWorkbench`](../EplWindowUiSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

展示如何把窗体 `TabControl` 当作向导步骤容器：启动时隐藏标签栏，用“上一步”“下一步”按钮控制所选页，并显示当前页码。三个页面分别包含真实的说明、确认框和任务名称输入框；切换步骤会显示对应页面，而不是空白页。

- `向导下一步` / `向导上一步` 在边界返回假，不会越过首尾页。
- `向导跳转到页` 使用从 0 开始的页索引；非法索引返回假。
- `向导当前页` 在无选中页时返回 `-1`；`向导页数` 返回页面总数。
- `设置向导模式` 隐藏或恢复 TabControl 页签；关闭向导模式时标签重新显示。
- 页面内容通过 `ParentName` 和 `ParentTabIndex` 放入对应 TabControl 页面；普通 TabControl 仍保留原有选择改变事件行为。

此示例按常见 WPF 向导结构将每一步建模为独立页面并承载实际控件。可参考 [WPFWizardControl](https://github.com/newky2k/WPFWizardControl) 的多页面向导设计；本项目继续使用原生 `TabControl` 和现有嵌套控件机制，不依赖该第三方库。
