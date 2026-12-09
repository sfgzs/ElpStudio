# C# 设计器案例：多窗体导航与传参

`CSharpDesignerWorkbench` 只有一个窗体。本案例用 **3 个设计器窗体** 演示真实项目里的窗口组织：`LoginForm → MainForm → DetailForm`，每个窗体都有独立的 `forms/*.json` 和 code-behind，编译器在构建期为**每一个** `FormNames` 条目生成 `partial class : Window`。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开工程并按 F5：

1. 登录窗口输入用户名（如 `学员01`），点“登录并打开主窗口”。直接关闭会先拦截一次并在界面提示。
2. 主窗口显示欢迎语和工单 `ListBox`；选中一项后点“打开详情”。
3. 详情窗口由 `ShowDialog()` 以主窗口为 `Owner` 打开，内容来自构造函数参数；点“返回主窗口”关闭。
4. 主窗口点“注销返回”回到登录窗口。

三个窗体都在同一进程内，数据只在内存，不写文件、不连网络。

## 关键教学点

- **一个工程多个窗体**：`project.json` 的 `FormNames` 列出全部窗体，`MainFormName` 指向启动窗体；每个名字都要有对应的 `forms/<Name>.json` 和 `<Name>.cs`。
- **跨窗体传值用构造函数参数**，不用全局静态变量：`new MainForm(user)`、`new DetailForm(item)`。
- **切换窗体要先 Show 再 Close**：WPF `Application.ShutdownMode` 默认是 `OnLastWindowClose`，先关掉唯一的窗口会直接退出应用。
- **窗口级生命周期事件在 code-behind 订阅**：本例 `LoginForm` 用 `Closing += ...` 做一次关闭拦截，生成代码不会把设计器里的 `ClosingHandler` 绑成 C# 方法调用（否则触发 CS1061）。
- 控件事件仍由设计器 `ClickHandler` / `SelectionChangedHandler` 声明，并且只有在 code-behind 中确实声明了同名**无参实例方法**时才会连接；未实现会给出 `EPLDESIGN1` 警告而不是静默失效。

## 文件清单

| 文件 | 说明 |
|---|---|
| `forms/LoginForm.json`、`forms/MainForm.json`、`forms/DetailForm.json` | 三个窗体的界面定义 |
| `LoginForm.cs`、`MainForm.cs`、`DetailForm.cs` | 三个窗体的 partial code-behind |
| `NavigationRules.cs` | 可单元测试的纯规则：登录校验、欢迎语、详情格式化、关闭拦截判断 |
| `Program.cs` | `[STAThread] Main`，`Application.Run(new LoginForm())` |
| 构建期 `Designer.g.cs` | 为三个窗体分别生成字段、`InitializeComponent()` 与事件绑定 |

## 练习

1. 在设计器里给 `MainForm` 增加一个 `TextBox` 与 `TextChangedHandler`，在 code-behind 实现同名方法，观察输入实时更新状态栏。
2. 把 `DetailForm` 改成非模态 `Show()`，比较 `Owner` 与 `ShowDialog()` 的行为差异。
3. 为 `NavigationRules.TryLogin` 补充长度边界和纯空格输入的单元测试。

## 边界

这是教学导航演示，没有身份认证、密码存储、权限或会话持久化；`Closing` 拦截只是界面提示，不是数据保护。窗口布局仍是设计器的 Canvas 绝对坐标，未使用 Grid/ Dock 自适应布局。
