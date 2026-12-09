# Frame、Viewbox 与 Canvas 容器实训

> **已并入综合工作台**：本案例已并入 [`EplWindowUiSuiteWorkbench`](../EplWindowUiSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例聚焦此前较少有单独教学说明的内容容器和坐标布局控件：`Frame`、`Viewbox`、`Canvas` 与 `Separator`。所有示例都在本地界面运行。

## 学习内容

- **Frame**：单内容容器。示例用 `StackPanel` 作为根内容，再在面板中放入说明文字和按钮；点击按钮可验证嵌套事件仍能触发。
- **Viewbox**：按可用区域缩放整个子元素。观察固定设计尺寸卡片在不同窗口尺寸中的变化。
- **Canvas**：通过 `X` / `Y` 指定子控件位置；子元素可包括形状、文本和其他控件。
- **Separator**：在不同功能区域之间提供视觉分隔。

## 练习

1. 打开“教学案例 → 工具箱控件实训 → Frame、Viewbox 与 Canvas 容器实训”。
2. 点击 Frame 内按钮查看状态区变化。
3. 调整窗口尺寸观察 Viewbox 如何缩放内容；再分别改变子元素和容器尺寸。
4. 在设计器中移动 Canvas 子项的 `X` / `Y`，观察设备示意布局变化。
5. 注意 Frame、Viewbox、Border 等是单内容容器；多个子项应放入 StackPanel 或 Grid，再把该面板作为容器的单一子项。
