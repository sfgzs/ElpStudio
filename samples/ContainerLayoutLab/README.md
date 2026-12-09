# 容器与嵌套布局实训

> **已并入综合工作台**：本案例已并入 [`EplWindowUiSuiteWorkbench`](../EplWindowUiSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例演示在窗体设计器中使用 `ParentName` 建立父子控件关系，以及常见布局容器如何排列子控件。示例均为本地 UI，不连接设备或外部服务。

## 内容

- **DockPanel**：左侧和右侧停靠，最后一个子项填充剩余空间。
- **Grid**：用行列定义把窗口分成区域，并通过 `GridRow` / `GridColumn` 放置内容。
- **Border + StackPanel**：组合边框和纵向控件，展示嵌套容器及按钮事件。
- **ScrollViewer + StackPanel**：通过超出视口的内容演示独立滚动。
- **WrapPanel**：排列标签按钮，容器变窄时自动换行。
- **UniformGrid**：将子控件均匀放入指定行列。

## 动手练习

1. 打开“教学案例 → 工具箱控件实训 → 容器与嵌套布局实训”。
2. 在设计器中选择子控件，观察 `ParentName` 和 `GridRow` / `GridColumn` 属性。
3. 调整主网格行列定义、容器方向或子项尺寸，再运行窗体观察差异。
4. 在设备名称框输入文本并应用，或点击布局提示按钮，观察状态区更新。
5. 把 ScrollViewer 中的滚动内容增多，验证它只滚动自身内容，不影响其他布局区域。

控件需先创建父容器，再创建其子项；`ParentName` 必须引用实际容器名称。Grid 的行列索引从 0 开始，未指定时按子项顺序放置。Border、Viewbox、ScrollViewer 和 Frame 是单内容容器；需要多个子项时，可把 Grid 或 StackPanel 放入其中，再把实际控件放在内层容器下。
