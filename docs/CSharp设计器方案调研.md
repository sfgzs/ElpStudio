# C# 使用窗口设计器：GitHub 方案调研与 EplStudio 落地选择

> 调研目的：让 C# 工程也能用 EplStudio 自带的窗口设计器画界面，而不是只能用 C# 代码拼 UI。结论先行：采用“**设计器 JSON 作为中立设计文档 + 构建期生成 partial 代码 + C# code-behind**”的路线，先支持教学常用控件子集。

## 一、GitHub 上的四类方案

| 方案 | 代表仓库 | 设计文档载体 | 代码侧配合 | 对 EplStudio 的启发 |
|---|---|---|---|---|
| 声明式标记 + partial 代码后置 | WinForms / WPF / Avalonia | `.Designer.cs` 或 `.axaml` | `partial class`、`InitializeComponent()`、`x:Name` | 最成熟的分离契约：设计器只写自己那一份，业务代码永远在另一份 |
| 设计器引擎 + 独立 DOM | `icsharpcode/WpfDesigner` | XAML 文本 ⇄ `DesignItem` 树 | `DesignSurface` 与 `PropertyGridView`，`OpenGroup()` 进撤销栈 | 设计器不该依赖业务程序集；要有控件元数据注册和单一活动视图 |
| 项目/模板生成式 | `BruceGreene/BuilderHMI.Lite` | 内存布局 → XAML + VS 项目模板 | 生成空事件处理器，开发者接手补 MVVM | 独立 IDE 不一定内嵌实时画布，生成可编译项目也是有效路线 |
| 跨进程设计服务 | `microsoft/winforms-designer-extensibility` | `InitializeComponent()` 代码本身 | Roslyn 解析/重写 C#，`DesignToolsServer.exe` + IPC | 设计文档可以就是窄语法子集的 C#；进程隔离更稳但代价高 |

关键共识：
1. **先定“设计文档”格式**，再选引擎。XAML、`.Designer.cs`、自有 JSON DOM 都可以，但必须可序列化、可重放。
2. **代码侧只靠一种机制分离**：`partial` + 固定的 `InitializeComponent()` 契约。设计器只写生成文件，学员只写 code-behind。
3. **控件元数据必须显式注册**：WpfDesigner 的 `DesignerAssemblies`/`TypeFinder`、Avalonia 的 `x:Class`/`x:Name` 都在做这件事。
4. **双向同步用“单一活动视图 + 整份重载”**，不要细粒度双向绑定；SharpDevelop 的 `Document.Mode` setter 是标准范例。
5. **进程隔离分级**：同进程最简单但会被用户控件构造函数拖垮；WinForms .NET 用独立进程 + 代理对象最稳，但自定义 `UITypeEditor` 要自己做代理通道。
6. 生成代码要**格式窄且稳定**：进程外 WinForms 设计器要求 `InitializeComponent()` 逐属性单行赋值，不能用对象初始化器或匿名局部变量；否则解析/回写会失败。

## 二、EplStudio 现状

- `project.json` 已支持 `FormNames` / `MainFormName`，`forms/<Name>.json` 是设计器保存的窗体定义，`forms/<Name>.e` 是 EPL 代码页。
- 但构建请求目前只在 `Language == "epl" && OutputType == "window"` 时把 `_forms` 传给编译器；`CompileCSharp` 完全忽略 `Request.Forms`。
- 因此现有 C# 窗口案例（`IndustrialDesktop`、`NetworkDebugWorkbench`）都是纯 C# 代码创建 UI，设计器用不上。

## 三、采用的落地方案（A/B 混合，教学优先）

1. **设计文档**：继续用 `forms/*.json`（`FormDefinition`），它就是中立表示；不引入 XAML，避免与现有 EPL 课程割裂。
2. **生成物**：构建期由 `DesignerFormCodeGenerator` 生成 `Designer.g.cs`，为每个真实存在的窗体输出 `public partial class <Name> : Window`，包含：
   - 控件字段（名称来自设计器）；
   - `InitializeComponent()`：按 Canvas 坐标放置控件、设置文本/尺寸/字体等教学常用属性；
   - 事件绑定：按钮 `ClickHandler`、文本 `TextChangedHandler` 绑到 C# code-behind 的同名方法；**窗体级事件不绑定**（详见第五节）；
3. **业务代码**：学员在 `MainForm.cs` 写 `partial class MainForm`，构造函数调用 `InitializeComponent()`，实现事件方法。这就是 WinForms/WPF/Avalonia 共用的 partial 契约。
4. **兼容性**：只有工程目录里确实存在 `forms/<Name>.json` 时才注入生成代码；现有纯代码 C# 窗口工程不受影响。
5. **边界**：首轮先支持 TextBlock、Label、TextBox、Button、StatusBar 等常用控件（第 12 阶段已扩展到 ListBox/ComboBox/CheckBox/DataGrid，详见第八节）；工业组件（OPC UA/串口/Modbus 等）仍建议用运行时组件或 EPL 工程，不在本次生成范围。生成文件不覆盖用户文件，每次构建重新生成内存源码。窗口级生命周期事件由 code-behind 用标准 WPF 方式订阅，不进入生成代码（见第五节）。

## 四、为什么不直接照搬某个仓库

- `icsharpcode/WpfDesigner` 需要引入整套设计器库和 XAML DOM，且同进程承载真实控件，改造量远超教学案例目标。
- WinForms 进程外设计器依赖 Visual Studio 生态和 `Microsoft.WinForms.Designer.SDK`，与 EplStudio 自托管 IDE 不匹配。
- `BuilderHMI.Lite` 生成的是 Visual Studio 项目模板，而不是 EplStudio 原生 `project.json`。
- 所以取它们共同的内核（设计文档中立 + partial 生成 + 单一数据源），用 EplStudio 已有的 `FormDefinition` 和 Roslyn 编译管线实现最小闭环。

## 五、首轮回归与修复：CS1061（窗口级事件误绑定）

**现象**：在 EplStudio 里打开 C# 窗体工程按 F5，报
`Designer.g.cs(95,39): error CS1061: “MainForm”未包含“MainForm_InitializeWindow”的定义`。

**根因链**：
1. `MainWindow.xaml.cs` 的 `CreateStarterForm` / `NormalizeCurrentForm` / 新建窗体 / 复制窗体四处会**无条件**把空的 `LoadedHandler` 自动填成 `<窗体名>_InitializeWindow`。这是 EPL 代码页 `forms/<Name>.e` 里 `子程序 ..._InitializeWindow()` 的约定名，由 `CreateFormInitializationHandlerName` 生成。
2. 首轮落地时让 `Language == "csharp"` 的构建请求也把 `FormDefinition` 传给编译器，`CompileCSharp` 据此注入 `Designer.g.cs`。
3. `DesignerFormCodeGenerator.AppendWindowEvents` 把这个 EPL 钩子当成 C# 方法，生成 `this.Loaded += (_, _) => this.MainForm_InitializeWindow();`。
4. C# code-behind 没有该方法 → CS1061。

上一轮用独立脚本直读 `forms/MainForm.json` 调用生成器验证，绕过了 `NormalizeCurrentForm` 的自动填充，因此没有复现。复现方法：反序列化后手动补一句 `form.LoadedHandler = "MainForm_InitializeWindow"` 再生成并编译，即可稳定重现第 95 行报错。

**双层修复**：
- **生成层（硬防线）**：`DesignerFormCodeGenerator` 不再为窗口级事件生成任何 C# 绑定；改为输出说明注释，列出被忽略的 `Loaded`/`Closing`/… 配置，并提示在 code-behind 构造函数里用 `Loaded += (_, _) => 初始化();` 订阅。控件级事件（`ClickHandler`/`TextChangedHandler`）是 C# 案例的显式契约，保持不变。
- **源头层**：`MainWindow.xaml.cs` 仅在 `_project.Language == "epl"` 时自动注入初始化钩子；C# 工程加载、新建、复制窗体都不再被写入 EPL 专用名字。EPL 工程行为不变（`LoadDesignerForm` 在 `_project` 赋值之后调用，语言已就绪）。

**设计取舍**：也可以让设计器窗口事件名直接指向 C# 方法，但那样要求学员在 code-behind 里为自动生成的钩子写空实现，且与 EPL 代码页共用一套名字容易混淆。WPF 的惯例就是 code-behind 订阅，因此选择「窗口级事件不进入生成代码」，既消除 CS1061，也让界面/逻辑边界更清晰。

**回归保护**：`DesignerFormCodeGeneratorTests` 新增 2 项用例，断言带 `MainForm_InitializeWindow` 及各窗口事件时不产生任何 `this.Loaded +=` / `this.X();` 悬空调用、输出说明注释、控件事件仍绑定；独立 WPF 工程用「注入自动钩子后」的窗体定义重新生成并编译，确认 0 错误。

## 六、二次回归：运行时 STA 与附加属性类型（已修复）

编译通过后，按 F5 实际运行仍连续暴露两个运行时问题，均由「只验证编译、未验证运行」导致：

**1）入口线程不是 STA** — `InvalidOperationException: 调用线程必须为 STA`，堆栈
`Window..ctor()` → `MainForm..ctor()` → `Program.<Main>$(String[] args)`。
首轮 `Program.cs` 用了顶层语句，Roslyn 合成的 `<Main>$` 不带 `[STAThread]`；EplStudio 里
`IndustrialDesktop`、`NetworkDebugWorkbench` 都显式写 `[STAThread] Main`，EPL 转译器也会在
`_formMode` 下 `Emit(0, "[STAThread]")`，只有这个新案例漏了。

- 案例层：`Program.cs` 改为显式 `[STAThread] public static void Main()`。
- 模板层：`SampleSource("csharp", "window")` 新增带 `[STAThread]` 的 WPF 默认模板（原来给的是控制台 `Console.WriteLine`，本就不适合窗口工程）。
- 编译宿主层：新增 `CSharpWindowEntryPointGuard`，对 C# 窗口工程检测纯顶层语句入口，自动包装成 `[STAThread] Main`（保留 using、`#line` 还原行号）；已有显式 `Main`/线程模型或含 `return`/`await`/类型声明时不改写。`CompileCSharp` 在收集全部源码后调用它，因此多文件工程也能覆盖。
- 版本升至 `1.4.2`：`LearningSampleStore` 对同版本已存在的用户副本会**直接复用、不覆盖**，不升版本用户重新打开案例拿不到修复。

**2）Canvas 附加属性收到 int** — `ArgumentException: “24”不是属性“Left”的有效值`。
`Number(24.0)` 生成整数字面量 `24`，对象初始化器里 `Width`/`FontSize` 有 C# 隐式转换没问题，但 `SetValue(Canvas.LeftProperty, ...)` 由 WPF 严格校验附加属性类型，只接受 `double`。生成器改用 `DoubleLiteral()` 输出 `24.0`。

**验证**：新增 `CSharpWindowEntryPointGuardTests`（7 项）与坐标类型断言；搭建两个独立 WPF 工程**实际运行**——
① 顶层语句入口经守卫包装 + 注入 EPL 钩子的设计器窗体：退出码 0，写出 `[通过] Window 构造与 Application.Run 正常完成`；
② 案例真实 `Program.cs`（显式 `[STAThread] Main`）+ `MainForm.cs`：稳定运行至超时终止，无未处理异常。
两条路径同时证明 CS1061 修复、STA 修复、坐标类型修复均生效。

**经验**：设计器生成代码必须做「编译 + 实际运行」双层验证。仅编译通过会漏掉 STA 线程模型、WPF 依赖属性类型这类只有运行时才暴露的错误；仅直读 `forms/*.json` 又会漏掉 `NormalizeCurrentForm()` 在 IDE 加载时注入的默认值。

## 七、三次回归：控件事件 CS1061 与「按钮点了没反应」

**现象**：在 EplStudio 里双击设计器按钮后按 F5，报
`Designer.g.cs(82,55): error CS1061: “MainForm”未包含“EplStudio______Click”的定义`；
用户同时反馈「点击按钮没有反应」。

**根因链（两个独立缺陷）**：

1. **双击控件生成的方法与生成器契约不一致。** `MainWindow.xaml.cs` 的
   `OpenOrCreateControlHandler` 对 C# 工程双击控件时调用 `GetLanguageHandlerName`：
   用 `Regex.Replace(control.Name, "[^A-Za-z0-9_]", "_")` 把中文控件名（`登记按钮`，
   4 个字）全替换成下划线，得到 `EplStudio______Click`；随后插入的是一个
   `internal static class ... { internal static void ...() {} }` **静态类空方法**，
   并提示「该语言的窗体事件尚未自动连接」。而 `DesignerFormCodeGenerator`
   把这个名字当成 `MainForm` 的实例方法，生成 `this.EplStudio______Click()` → CS1061。
   即便编译通过，方法也是空的、且不在窗体类里，按钮自然没反应。
2. **Button 绑错了事件（更隐蔽）。** 生成器一直把控件 `ClickHandler` 绑到
   `MouseLeftButtonUp`。WPF 的 `ButtonBase` 类处理器会把该路由事件标记为 `Handled`，
   之后用 `+=` 添加的实例处理器收不到 —— 程序能编译、窗口能启动，**真实点击也不触发**。
   之前几轮的端到端验证只检查「Window 构造 + Application.Run 正常完成」，没模拟点击，
   因此一直没发现。

**三层修复**：

- **生成层（硬防线）**：`Generate` 新增重载，接收 code-behind 中已声明的方法集合；
  只为确实存在的处理器生成 `this.X()` 绑定，未实现的改为输出说明注释并返回缺失列表，
  彻底消除 CS1061。旧重载（不传集合）保持显式契约，供独立脚本与单测使用。
- **编译宿主层**：`CompileCSharp` 调整顺序，先用 Roslyn 扫描窗体 partial 类里的非 static
  实例方法名再生成 `Designer.g.cs`；未连接的处理器输出 `EPLDESIGN1` Warning，让学员
  知道按钮为何不响应（`resp.Ok` 独立判定，Warning 不会让构建失败）。
- **设计器源头层**：C# 双击控件改为生成 `EplStudio_<控件名>_Click`（复用生成器
  `Identifier`，保留中文），并在 `MainForm` 的 partial 类里插入可编辑的 `private void`
  方法存根（自动匹配块级 namespace；file-scoped namespace 不需要额外声明）；提示改为
  「已创建并自动连接」。
- **事件类型**：Button 改绑 `Click`，Label 保留 `MouseLeftButtonUp`。

**验证**：搭 `verification-temp/click-runtime-check`，复刻编译宿主「扫描 → 生成」链路：
① 坏窗体（`EplStudio______Click` + 静态类空方法）编译 **0 错误**，生成说明注释并报告
未连接处理器；② 干净窗体生成 `this.登记按钮.Click += (_, _) => this.登记工单();`，
编译后**实际运行 WPF 程序并用 `Button.ClickEvent` 触发按钮**，结果文本从「尚未登记」
变为「已登记第 1 张工单：P-101 — 更换轴承」。新增 4 项生成器回归测试与 App/宿主静态
断言。课程版本升至 `1.4.3`（同版本用户副本会被复用而不覆盖）。

**经验**：「界面能启动」不等于「控件能交互」。设计器生成代码除了编译与启动，还必须
**实际触发一次控件事件**做行为验证；`Button` 这类有类处理器的控件尤其容易踩 `Handled`
陷阱。另外，设计器双击控件自动生成的代码必须与生成器的绑定契约使用**同一套命名与
类型规则**，否则两者会各自「自洽」却拼不到一起。

## 参考来源

- `https://github.com/icsharpcode/WpfDesigner` — README、Core Architecture、Integration、`XamlDesigner/Document.cs`
- `https://github.com/trunghieumickey/WinForms-Designer` — 独立 WinForms 设计器
- `https://github.com/ToTt0G/winforms-designer-vscode` — 直接读写 `.Designer.cs` 的 VS Code 设计器
- `https://learn.microsoft.com/dotnet/desktop/winforms/controls-design/designer-differences-framework` — .NET WinForms 进程外设计器
- `https://github.com/microsoft/winforms-designer-extensibility` — 设计器 SDK 与代理架构
- `https://docs.avaloniaui.net/docs/basics/user-interface/code-behind` — `x:Class`/`x:Name`/generated partial 契约
- `https://github.com/BruceGreene/BuilderHMI.Lite` — 布局模型生成完整可编译项目

## 八、第 12 阶段：控件集扩展与交互一致性（2026-12-06）

首轮只支持 7 种基础控件，且 `Border` 因为继承 `Decorator` 没有 `Control.FontSize`，生成器无条件输出 `FontSize` 会在编译期报 `CS0117`。第 12 阶段做了三件事：

1. **控件集**：新增 `ListBox` / `ComboBox` / `CheckBox` / `DataGrid`。`Items` 按换行、竖线或逗号拆分并生成集合初始化器；`DataGridColumns` 生成 `DataGridTextColumn`，表头同时作为绑定路径（中文属性名在本课程合法）；`DataGridRows` 不写进生成代码，数据由 code-behind 的 `ItemsSource` 提供。
2. **事件契约**：`SelectionChangedHandler` → `SelectionChanged`（ComboBox/ListBox/DataGrid），`ChangedHandler` → `Click`（CheckBox，勾选与取消勾选都触发，读取 `IsChecked` 即可）。Button 仍 `Click`、Label 仍 `MouseLeftButtonUp`；`Generate` 只为 code-behind 中确实声明的方法生成绑定，未实现输出 `EPLDESIGN1` 警告。
3. **设计器双击一致性**：`MainWindow.xaml.cs` 的 `OpenOrCreateControlHandler` 原本把 CheckBox 归到默认 `ClickHandler`，而生成器只认 `ChangedHandler`，两者各自「自洽」却拼不到一起。现改为 C# 工程双击 CheckBox 时读写 `ChangedHandler`，与生成器契约统一；`ComboBox`/`ListBox`/`DataGrid` 本来就走 `SelectionChangedHandler`，无需改动。EPL 工程行为不变。

**验证**：19 个新案例独立编译 0 错误；5 个 WPF 案例实际启动无未处理异常；新增端到端工程（`verification-temp/curriculum-check/event-check`）实际触发 `Button.Click`、`DataGrid.SelectionChanged`、`ComboBox.SelectionChanged`、`CheckBox.Click`，状态栏依次从「已添加 P-101，共 1 条」变为「筛选 待处理 / 仅未完成：显示 1 / 1 条」。经验仍然是：**生成代码必须做「编译 + 实际运行 + 触发一次控件事件」三层验证**，且设计器双击生成的代码必须与生成器绑定契约使用同一套字段与命名规则。

## 九、窗口尺寸属性与两条生成路径一致性（2026-12-06）

学员反馈「运行窗口出现下拉和横拉（滚动条）」，排查发现 `DesignerFormCodeGenerator` 把 `Window.Width/Height`（含标题栏与边框的**外框**尺寸）和 `Canvas.Width/Height`（**客户区/画布**尺寸）设成同一个值；EPL 转译器 `EmitCreateForm` 早就有 `SizeToContent = WidthAndHeight` + `ContentRendered` 恢复 `Manual` 的正确解法，C# 设计器路径漏了。修复后进一步把「隐式行为」升级为**可配置属性**，避免引擎替学员偷偷决定窗口行为：

| 层 | 改动 |
| --- | --- |
| 数据模型 | `FormDefinition` 新增 `SizeToContentMode`（`Auto`/`Manual`/`Width`/`Height`）与 `CanvasHorizontal/VerticalScrollBarVisibility`（`Auto`/`Visible`/`Hidden`/`Disabled`），默认 `Auto` 保证旧 JSON 零回归 |
| IDE 属性面板 | 「窗口尺寸策略」「画布滚动条」两个分组 + 实时尺寸诊断（画布尺寸、预计外框、控件内容边界、超出警告）；宽高标签改为「画布/客户区」；`NormalizeCurrentForm` 做白名单收敛；`DesignerFormSnapshot` 同步撤销/重做 |
| C# 生成路径 | `SizeToContentValue()` / `ScrollBarValue()` 把属性映射为 WPF 枚举，非法值回退默认；`Manual` 时不生成自适应与 `ContentRendered` 恢复订阅 |
| EPL 转译路径 | `EmitCreateForm` 使用同一组属性生成 `SizeToContent` 与两处 `ScrollViewer` 可见性；`Epl_SetFormSize` 运行时改尺寸仍走 ScrollViewer 分支设 `Manual`，与初始策略不冲突 |

**验证**：`verification-temp/verify_form_properties_build.py` 用真实 `--build` 请求对同一案例构造三组场景并反射加载生成的 exe：默认 `Auto` → 窗口自适应到画布+16×39、无滚动条；`Manual`+`Disabled/Disabled` → 固定外框、滚动条被禁用（内容裁剪）；`Manual`+`Visible/Visible` → 固定外框、两个滚动条均 `Visible`。6 个设计器案例默认回归全部 `NO_SCROLLBAR`。经验：**只要一个属性影响生成结果，就必须同时检查 C# 与 EPL 两条生成路径、撤销快照和属性搜索，否则属性面板里改了值却只有一条路径生效**；另外 `ScrollBarVisibility.Disabled` 会把 `Extent` 压成视口大小，运行时断言不能只靠 `Extent/Viewport`，要用窗口外框与画布的尺寸关系判断。

## 十、属性改动实时反映到设计预览（GitHub 案例复核，2026-12-06）

用户追问「属性里选择，窗体设计预览里也要实时显示样式，能实现吗？看看 GitHub 有没有案例」。复核结论：**业界有三条成熟路线，EplStudio 已经具备其中最轻的一条所需的全部骨架**。

| 路线 | GitHub / 官方案例 | 机制 | 是否适合本项目 |
| --- | --- | --- | --- |
| A. 真实元素树 + 设计时 DOM | [icsharpcode/WpfDesigner](https://github.com/icsharpcode/WpfDesigner)（SharpDevelop，MIT，1.1k stars）：`WpfDesign/` 设计引擎、`WpfDesign.XamlDom/`、`WpfDesign.Designer/`、`XamlDesigner/` 示例；NuGet `ICSharpCode.WpfDesigner` | `DesignItem` 包装真实 WPF 元素，`DesignPanel` 直接把元素挂到设计表面；属性面板经 `PropertyGrid` 改写 `DesignItem`，视觉树本身就是渲染结果，天然 WYSIWYG；`Extension` / `Adorner` 负责选中框、拖拽手柄 | 否。本项目设计画布是 **Canvas 绝对坐标 + 自定义 `forms/*.json` DOM**，不是 XAML 元素树；引入等于重写整个设计器 |
| B. 运行进程镜像 + 热重载 | [Visual Studio XAML Live Preview](https://learn.microsoft.com/en-us/visualstudio/xaml-tools/xaml-live-preview) 配 [XAML Hot Reload](https://learn.microsoft.com/en-us/visualstudio/xaml-tools/xaml-hot-reload) | 调试期把运行中的窗口捕获进工具窗口（`PrintWindow` 等截图 API），XAML 改动经热重载实时反映；支持 WPF / UWP / WinUI3 / .NET MAUI，带元素选择、标尺、缩放；17.14 起 MAUI 设计期也可用 | 否。需要一个真实运行进程 + 截图捕获管线，对离线教学工具过重，且无法编辑设计画布 |
| C. 设计表面叠加「模拟窗口外框」 | WinForms Designer 的 [`IComponentChangeService`](https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.design.icomponentchangeservice)：`PropertyDescriptor` 改值 → `ComponentChanged` 广播 → 设计表面/撤销/持久化同步重绘；Blend artboard 与 [WPF Adorner / AdornerLayer](https://learn.microsoft.com/en-us/dotnet/api/system.windows.documents.adorner)（独立渲染层、不影响布局） | 属性变更事件驱动设计表面重绘；装饰层模拟非客户区外观 | **是**。项目里 `ApplyDesignerWindowChrome()` 早已按此路线画标题栏、图标、标题、窗口按钮、边框与阴影，且 `RenderDesignerCanvas()` 每次属性变更都会重跑它 |

另外查到的 [MahApps.Metro](https://github.com/MahApps/MahApps.Metro) / `WindowChromeKit.Wpf` 属于**运行时自绘窗口外框**库，解决的是「换掉系统标题栏」，不是设计器预览，因此只作对照、不采用。

**本轮落地**（沿用 C 路线，不引入新依赖）：

- 缺口定位：上一轮新增的 `SizeToContentMode` 与画布水平/垂直滚动条可见性只驱动了生成链路，IDE 预览没有画出来；README 里甚至写着「运行后才看到效果」。
- 核心洞察：把「尺寸策略 → 客户区与画布差 16×39 → 是否出滚动条」的**因果关系可视化**。`Auto` 时窗口撑到画布 + 非客户区、客户区恰等于画布 → 无滚动条；`Manual` 时外框固定为画布尺寸、客户区小一圈 → 横拉/下拉必然出现；`Width` / `Height` 单向自适应会出现连锁滚动条（一条占去 17px 又触发另一条）。选属性即时看到滚动条出现/消失。
- 实现：`DesignerScrollBarPreviewRules.cs` 抽出**纯计算**（不引用 WPF 类型，便于非 Windows 目标测试工程直接链接），模拟 `ScrollViewer` 的 Extent（固定尺寸画布）/ Viewport / `ScrollBarVisibility` 四态 / 17px 连锁布局 / 滑块比例；`ApplyDesignerWindowChrome()` 调用它把轨道、滑块、策略徽标、外框尺寸画进预览，并把滚动条占用计入「适应窗口」缩放。轨道放在画布外侧的 `DesignerCanvasViewportGrid`，不遮挡控件、不受 `DesignerCanvas.Children.Clear()` 影响。
- 联动：属性变更本就走 `DesignerFormOption_Changed` / `DesignerProperty_Changed` → `RenderDesignerCanvas()`，因此无需新事件总线；这也正对应 `IComponentChangeService` 的「改值 → 广播 → 重绘」思路，只是本项目用直接重绘替代服务总线。
- 边界：预览是几何模拟而非真实运行窗口，非客户区按 16×39 DIP 估算；`Hidden` / `Disabled` 都不画轨道，运行期语义差别写在诊断文字里。

**验证**：`DesignerScrollBarPreviewRulesTests` 覆盖四种尺寸策略 × 四种滚动条模式、连锁判定、`Visible` 常显、`Hidden`/`Disabled` 不画、`Maximized`/`Minimized` 强制 Manual、非法值回退、滑块比例钳制、控件超出画布提示；完整套件 826/826 通过，App 构建 0 警告 0 错误，编译后的 `EplStudio.App.dll` 中可检出全部新预览控件名。**本次只改 IDE 主程序**：`EplStudio.Language.dll` hash 与仓库一致、生成链路未动，9 个 `forms/*.json` 与课程版本 `1.5.1` 均未改动，学员自定义窗口尺寸不会丢；属性面板与预览属于 IDE 自身 UI，需重启程序才能看到。

**参考来源**：icsharpcode/WpfDesigner（GitHub，MIT）；Microsoft Learn「XAML Live Preview」「XAML Hot Reload」「IComponentChangeService」「Adorner」；WinForms 设计器组件变更通知的相关实践文章。

## 十一、让属性面板的全部功能都能用代码控制（2026-12-06）

**问题**：前三轮把「窗口尺寸策略 / 画布滚动条」做成了面板属性、接进了设计预览，但这些都还是**设计期静态配置**。EPL 路径早已有 `设置窗体标题 / 设置窗体尺寸 / 设置窗体背景色 / 设置窗体置顶 / 设置控件属性 / 取控件属性` 等 30+ 个运行时函数，C# 设计器路径却一条都没有：`Designer.g.cs` 把 `eplCanvas`、`ScrollViewer` 写成 `InitializeComponent()` 的局部变量，code-behind 根本拿不到，画布尺寸/背景、滚动条、尺寸策略尤其无法在运行期用代码碰。教学上形成「只会点面板、不会写代码控制」的断层。

**选型**：不引入运行时依赖、不改学员工程配置。沿用项目已有的 `TrendChartControlSource` 模式——把运行时控制器源码写成 C# 11 raw string 常量 `DesignerPropertyRuntimeSource.Source`，由 `DesignerFormCodeGenerator` 拼进 `Designer.g.cs`（全局只输出一次，兼容多窗体工程）；校验表由 `DesignerPropertyCatalog.ToRuntimeSource()` 注入占位符，目录是单一数据源。这样生成出来的 exe 只依赖 .NET/WPF，且 C# 与 EPL 两条路径共用同一份属性语义。

**架构**：`DesignerPropertyCatalog.cs`（纯逻辑、不引用 WPF）定义 25 项窗体属性 + 20 项控件通用属性的规格（中文 Key、别名、类型、枚举白名单、说明、示例值），提供 `Resolve` / `TryNormalize` / `ReadDesignValues` / `ToRuntimeSource`。四层消费方：① 生成器把 `eplCanvas`/`ScrollViewer` 提升为字段、生成控件名字典与设计值快照、注入 `EplDesignerPropertyController`；② IDE 属性面板用同一目录生成代码提示；③ 运行时控制器用同一目录做校验；④ 回归测试用同一目录做覆盖断言——**面板里新增一个编辑器却没登记到目录，测试会直接失败**。

**运行时 API**：`设计器`（英文别名 `Properties`）提供 `Get/Set(属性名, 值)`、`Names/Describe`、`Reset()/Reset(属性名)`、`Control(控件名)/ControlNames`、`GetControl/SetControl(控件名, 属性名, 值)`，以及 21 个中文强类型便捷属性。所有写入真实作用到 `Window + Canvas + ScrollViewer`，非法值抛带可用值清单的 `ArgumentException`。EPL 路径新增 `设置窗体属性 / 取窗体属性` 统一入口，其余委托给既有 `Epl_SetFormXxx` 以避免两套行为。

**关键决策**：① 把「设计值读取」也收敛到 `DesignerPropertyCatalog.ReadDesignValues`，让生成器快照、面板代码提示、测试共用一份映射；② `Reset()` 跳过只读的 `名称` 与派生的 `可调整大小`，并把「启动位置」放最后应用，避免「左侧/顶部位置」为生效而切到 `Manual` 后覆盖设计值；③ 故意**不升课程版本、不改 `forms/*.json`**——生成侧修复同步 `EplStudio.Language.dll` 到 `compilerhost/` 后，用户当前打开的 `v1.5.1` 副本按 F5 就自动获得能力，重新打开课程也不会丢掉学员调过的窗口尺寸；④ 属性面板的「代码控制」区属于 IDE 主程序，需重启才能看到，因此单独构建完整可启动输出。

**验证**：`verification-temp/verify_property_code_control.py` 用真实 `--build` 请求生成 exe，再由 WPF 探针反射调用 `设计器.Get/Set/SetControl/GetControl/Reset`，19 项断言全部 PASS（含非法值异常、控件可见性、主题、Reset 恢复设计值）；6 个设计器案例真实构建 + 滚动条回归全部 `NO_SCROLLBAR`；`verify_epl_form_property.py` 在真实 EPL 工程里注入 `设置窗体属性 / 取窗体属性` 调用，`Ok=true` 且生成 C# 含新 helper；完整测试 841/841 通过，Language / CompilerHost / App 构建 0 警告 0 错误（测试项目 4 个既有告警与本次改动无关）。经验：**「属性」不能停在设计期 JSON**，必须把面板、生成器、运行时 API、文档做成同一份目录的四个视图；否则学员永远只能点选，学不到用代码控制界面。
