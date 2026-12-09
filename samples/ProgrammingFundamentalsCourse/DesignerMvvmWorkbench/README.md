# C# 设计器案例：code-behind 与 MVVM 对照

两个窗体的 `forms/*.json` **布局与控件完全相同**，唯一的差别是逻辑写法：一个由窗体类直接读写控件，另一个由 `ViewModel` 持有状态、控件通过 `Binding` 与 `ICommand` 连接。这是 `IndustrialDesktop`（纯代码 WPF）里 ViewModel 经验在窗口设计器工程中的延续。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开工程并按 F5，默认启动 **MVVM 版**；在输入框改设备编号、点“提交”，观察结果与状态栏。若 IDE 支持命令行参数，传 `--codebehind` 可启动对照版；也可以直接把 `Program.cs` 中 `useCodeBehind` 的默认值改为 `true`。两版都只在本机内存运行。

## 对照表

| 维度 | `CodeBehindForm` | `MvvmForm` |
|---|---|---|
| 状态存放 | 窗体字段 `_count` | `WorkOrderViewModel` 的 `Input` / `Result` |
| 输入传递 | 事件方法里读 `输入.Text` | `TextBox.Text` 双向 `Binding` 到 `Input` |
| 结果呈现 | 直接赋值 `结果.Text` | `TextBlock.Text` 单向 `Binding` 到 `Result` |
| 触发提交 | 设计器 `ClickHandler="提交"` → 生成器绑定 `Click` | `Button.Command = ViewModel.Submit` |
| 可测试性 | 需启动窗口才能验证 | `MvvmRules` / `WorkOrderViewModel` 可直接单元测试 |

两版共用 `MvvmRules.Evaluate`，所以业务校验结果完全一致；差别只在「谁持有状态、谁更新界面」。

## 设计器契约要点

- 生成代码只负责控件字段、`InitializeComponent()` 与**已声明**的事件方法绑定；`DataContext`、`SetBinding`、`Command` 属于业务逻辑，写在 code-behind。
- MVVM 版的 Button 在 JSON 里**不填** `ClickHandler`，否则生成器会去找窗体类的 `提交()` 方法，与本例不符；未实现的处理器现在只会给出 `EPLDESIGN1` 警告，不会生成悬空调用。
- ViewModel 只用 `INotifyPropertyChanged` / `ICommand`（均在 .NET 基础类库中），不引用 `Window`/`Application`，因此可以被不启动 UI 的测试项目直接引用。

## 练习

1. 给 `WorkOrderViewModel` 增加 `CanSubmit`（`Input` 非空），用 `RelayCommand` 的 `canExecute` 与 `RaiseCanExecuteChanged()` 让按钮自动禁用。
2. 为 `MvvmRules.Evaluate` 补空白、超长与正常输入的 `[Theory]` 用例，再写一个不启动窗口的 ViewModel 提交测试。
3. 在设计器里把两个窗体的某个控件改名，观察生成字段与两版 code-behind 的联动。

## 边界

这是最小 MVVM 演示，没有依赖注入、消息聚合、导航服务或数据模板；`RelayCommand` 只实现最基础的 `ICommand`。界面仍是设计器 Canvas 绝对坐标布局。
