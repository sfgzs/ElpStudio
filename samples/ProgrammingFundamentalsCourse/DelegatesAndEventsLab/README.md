# C# 委托、Lambda 与事件

补上 `CSharpBasics`（只到 LINQ 入门）与 `AdvancedTopics`（泛型/LINQ/异步）之间最明显的一块语言空白，并且**直接解释 EplStudio 设计器按钮事件的真实坑**。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开工程并按 F5，输入 1–4 运行单课、0 运行全部、`q` 退出；也可带 `--all` 一次跑完。全部为纯内存演示，不访问网络、文件或设备。

| 课 | 内容 |
|---|---|
| 1 | `Func<int,int>`、Lambda、把方法当值传递、链式串接 |
| 2 | 多播委托：`Func` 只返回最后一个返回值，`Action` 会依次调用全部订阅者 |
| 3 | 自定义 `event Action<string>`、订阅 / 退订、`GetInvocationList()` 计数 |
| 4 | WPF 路由事件 `Handled` 与设计器 Button 事件绑定 |

## 与设计器案例的衔接

`DesignerFormCodeGenerator` 把设计器里的 `ClickHandler` 生成 `this.按钮.Click += (_, _) => this.方法();`。理解委托后才能读懂这行代码：`+=` 是订阅，`(_, _) =>` 是 Lambda，`Click` 是路由事件。旧版把 Button 绑到 `MouseLeftButtonUp`，`ButtonBase` 的类处理器会把它标记为 `Handled`，导致**编译能过、窗口能开、点击没反应**；本案例第 4 课把这个现象讲清楚。

## 规则与验证

`DelegateRules` / `SignalSource` 不依赖 WPF，可直接被单元测试引用：`Apply`、`InvokeAll`、`ComposeLastResult`、`RunActions`、`DescribeRoutedEvent` 与订阅计数都有可断言的行为。

## 边界

只演示语言层面的委托与事件，不涉及 `EventHandler<T>` 泛型事件、弱事件、线程安全发布或 `.NET` 事件设计规范的全部细节。
