# EPL 窗口流与传值多窗口实训台

对照《ELP 完善计划书》第 21 阶段（WPF 窗口清单五节）的多窗口实训台，全部离线运行。

## 子窗口

- **打开关闭Lab**：显示窗体 / 隐藏窗体 / 关闭窗体 / 窗口打开 / 窗口隐藏 / 销毁；对应 C# 的 Show、Hide、Close，模态弹窗与反复创建的规范。
- **父传子Lab**：对应构造传参 / 属性传参 / DataContext：EPL 用入口文件的全局静态变量传递，子窗加载时即可读到父窗写入的值。
- **子回传Lab**：对应事件回传 / Action 回调 / Messenger：子窗代码页 引用父窗代码页后，直接调用父窗定义的子程序，把结果写回总览窗的记录区。
- **消息框Lab**：弹出询问 / 弹出确认 / 弹出警告 / 弹出错误 / 弹出提示（本轮新增），以及 信息框 的完整签名 MessageBox.Show(消息, 标题, 按钮, 图标) 与返回值比较。
- **自定义弹窗Lab**：用子窗体模拟 ShowDialog：总览窗写入请求 → 打开本窗 → 输入并 确定/取消 → 结果写全局变量并回传；覆盖输入框、选择与进度提示的落点。
- **绑定样式Lab**：两个输入框经 BindingSource 双向绑定（改一个另一个同步）；用设置窗体属性 / 设置窗体背景色 / 设置窗体透明度 与 组件.属性 赋值做运行时换肤。资源字典、模板、触发器归 C# 专属。

## 关键知识点

- 打开 / 隐藏 / 关闭：`显示窗体` / `隐藏窗体` / `关闭窗体`、`窗体名.窗口打开 / 窗口隐藏 / 销毁`，`关闭确认`、`确保单实例`。
- 父 → 子：父窗写 `main.e` 全局静态变量后再打开子窗（构造传参 / 属性赋值 / DataContext 的等价物）。
- 子 → 父：子窗 `引用 MainForm;` 后直接调用父窗子程序 `总记录(...)`（事件 / Action 回调的等价物）。
- 消息框（本轮新增）：`弹出询问` / `弹出确认` 返回逻辑；`弹出警告` / `弹出错误` / `弹出提示`；`信息框` 完整签名与 `MessageBoxButton` / `MessageBoxImage` / `MessageBoxResult` 枚举直通（含中文别名）。
- 自定义弹窗：子窗体 + 全局结果变量 = ShowDialog / DialogResult 的 EPL 组合。
- 运行时样式与绑定：`设置窗体属性` / `设置窗体背景色` / `设置窗体透明度`、`组件.属性 = 值`、forms JSON 的 `BindingSource`（OneWay / TwoWay）。

## 边界（归入 C# 专属生态，EPL 不实现）

- Messenger / 弱引用 / MVVM / NavigationService / Frame / KeepAlive。
- ResourceDictionary / Style / Trigger / ControlTemplate / DataTemplate / Converter / Storyboard / VisualState。
- INotifyPropertyChanged / ObservableCollection / CollectionViewSource / IDataErrorInfo / INotifyDataErrorInfo / ICommand / RelayCommand / MultiBinding / PriorityBinding。

## 自动验证

见 `src/EplStudio.Tests/EplWindowFlowCapabilityTests.cs` 与 `verification-temp/verify_epl_windowflow.py`（真实 CompilerHost 构建 + 生成代码 marker）。
