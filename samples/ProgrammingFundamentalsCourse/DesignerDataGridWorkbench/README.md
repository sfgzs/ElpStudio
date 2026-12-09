# C# 设计器案例：数据绑定工单表格

这个案例把 `CSharpDesignerWorkbench` 的 7 种基础控件扩展到 **ListBox / ComboBox / CheckBox / DataGrid**：界面仍然完全由窗口设计器保存的 `forms/MainForm.json` 描述，数据集合、校验和筛选规则写在 C# 里。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开本工程，按 F5。输入设备编号与描述，点击“添加工单”；选中表格行后点“完成选中”；用下拉框和复选框筛选；底部状态栏会显示每一步结果。所有数据只在内存中，退出即丢失。

## 设计器新增控件契约

| 控件 | 设计器字段 | 生成代码 | code-behind 用法 |
|---|---|---|---|
| `ComboBox` | `Items`（用 `|`、换行或逗号分隔）、`SelectionChangedHandler` | `Items = { ... }`、`SelectionChanged` 绑定 | 读 `SelectedItem?.ToString()` |
| `CheckBox` | `Text`、`ChangedHandler` | `Content`、`Click` 绑定 | 读 `IsChecked == true` |
| `DataGrid` | `DataGridColumns`、`SelectionChangedHandler` | `DataGridTextColumn` + `Binding` | 设置 `ItemsSource` |
| `ListBox` | `Items`、`SelectionChangedHandler` | 同 ComboBox | 同上 |

- `DataGridColumns[].Header` 同时用作表头和绑定路径，因此 `WorkOrderRow` 的属性名就是中文的 `设备编号`、`描述`、`状态`。这是本课程中文标识符约定的延伸，不是通用 WPF 规范。
- `DataGridRows` 不写进生成代码：数据行属于业务逻辑，应由 code-behind 的 `ItemsSource` 提供，避免把示例数据固化进界面定义。
- `CheckBox.ChangedHandler` 绑定到 `Click` 而不是 `Checked`：勾选与取消勾选都会触发，读取 `IsChecked` 即可；只绑 `Checked` 会漏掉取消勾选。
- Button 仍绑 `Click`（不是 `MouseLeftButtonUp`），Label 仍绑 `MouseLeftButtonUp`，窗口级事件仍需在 code-behind 用标准 WPF 方式订阅。

## 文件职责

| 文件 | 维护者 | 内容 |
|---|---|---|
| `forms/MainForm.json` | 窗口设计器 | 控件类型、坐标、列定义、事件处理器名 |
| `MainForm.cs` | 学员 | `ObservableCollection`、校验调用、筛选与事件逻辑 |
| `WorkOrderGridRules.cs` | 学员 | 可单元测试的纯规则（校验、完成、筛选） |
| `Program.cs` | 学员 | `[STAThread] Main` 启动 WPF |
| 构建期 `Designer.g.cs` | 编译器 | 控件字段、`InitializeComponent()`、列与事件绑定 |

## 练习

1. 在设计器里给 `DataGrid` 增加一列「负责人」，并在 `WorkOrderRow` 添加同名属性，观察绑定自动生效。
2. 把 `ComboBox` 的 `Items` 改成换行分隔，确认生成器按换行、竖线、逗号都能拆分。
3. 为 `WorkOrderGridRules.Filter` 增加「已完成且仅未完成」冲突组合的边界测试。

## 边界

不连接数据库、网络或设备；筛选视图是一次性快照，新增工单会回到全量集合。`DataGrid` 只演示列与绑定，不演示排序、编辑、虚拟化或生产级大数据量。生成代码每次构建重新产生，不覆盖学员源码。
