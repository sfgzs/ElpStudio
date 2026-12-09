# C# 设计器驱动项目：窗体设计 + C# 代码

这个案例演示怎样在 EplStudio 里**用窗口设计器画界面、用 C# 写业务逻辑**：`forms/MainForm.json` 是设计器保存的界面定义；`MainForm.cs` 是你维护的 code-behind；构建时编译器从中立窗体定义生成 `Designer.g.cs`（`partial class`），把控件字段、`InitializeComponent()` 和事件绑定补齐。它借鉴了 WinForms/WPF/Avalonia 的 `partial` + `InitializeComponent` 契约，以及 SharpDevelop WpfDesigner 的“设计文档独立于业务代码”思路。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# 设计器驱动项目”打开工程：

1. 在设计器里打开 `MainForm`，拖动按钮或修改文本、位置，保存后 JSON 会变化。
2. 按 F5 构建运行。编译器读取最新 `forms/MainForm.json`，重新生成界面 partial 代码；你手写的 `MainForm.cs` 不会被覆盖。
3. 输入设备编号和描述，点击“登记工单”，观察结果文本和底部状态栏。
4. 清空任一字段再点击，查看错误状态。所有数据只在本窗口内存中计数，退出即丢失。

## 文件职责

| 文件 | 谁维护 | 内容 |
|---|---|---|
| `forms/MainForm.json` | 窗口设计器 | 标题、控件类型、坐标、文本、事件处理器名称 |
| `MainForm.cs` | 学员 | 构造函数、`登记工单()` 等 C# 业务逻辑 |
| `Program.cs` | 学员 | 带 `[STAThread]` 的显式 `Main`，启动 WPF `Application` 并显示 `MainForm` |
| `project.json` | EplStudio | 语言 `csharp`、输出 `window`、`FormNames` 指向设计器窗体 |
| 构建期 `Designer.g.cs` | 编译器 | 控件字段、坐标布局、`InitializeComponent()`、事件绑定 |

设计器控件名会转换为 C# 标识符（中文可用，空格等字符变成 `_`），因此 `设备输入` 在 C# 里就是同名字段。按钮的 `ClickHandler` 填 `登记工单`，只要 `MainForm` 的 partial 类里声明了 `private void 登记工单()`，生成代码就会把按钮的 **`Click`** 事件绑定到它。`StatusBar` 控件在 C# 侧暴露为内部 `TextBlock` 字段（本例的 `状态栏`），直接设置 `.Text` 即可，实际 StatusBar 由生成代码创建并放入该文本块。

### 控件事件：Button 用 `Click`，且只连接已实现的方法

- **Button 绑定 `Click`，不是 `MouseLeftButtonUp`。** WPF 的 `ButtonBase` 类处理器会把 `MouseLeftButtonUp` 标记为 `Handled`，之后添加的实例处理器收不到 —— 程序能编译、窗口能启动，但按钮点了没反应。生成器现在对 Button 生成 `this.<按钮>.Click += (_, _) => this.<方法>();`；Label 没有 `Click` 事件，仍使用 `MouseLeftButtonUp`。
- **只连接已实现的方法。** 编译器先用 Roslyn 扫描窗体 partial 类中声明的非 static 实例方法，只为确实存在的处理器生成绑定。这修掉了「双击控件」路径的坑：设计器早期会生成 `EplStudio______Click`（中文控件名被正则全替换成下划线）并插入一个静态类空方法，生成器若盲目绑定就会报 `CS1061：MainForm 未包含 EplStudio______Click 的定义`。未实现的处理器现在只在 `Designer.g.cs` 里留说明注释，并在构建结果给出 `EPLDESIGN1` 警告，不会静默让按钮失效。
- **双击控件现在会生成可用代码。** 对 C# 工程双击设计器里的控件，EplStudio 会生成可读的 `EplStudio_<控件名>_Click`（保留中文），并在 `MainForm` 的 partial 类中插入可编辑的 `private void` 方法存根（自动匹配命名空间）。在方法体内写逻辑、按 F5，点击按钮就会触发；生成器扫描到该方法后自动连接。

### 窗口级事件：请在 code-behind 里订阅（重要）

**控件级事件**（`ClickHandler` / `TextChangedHandler`）是 C# 设计器案例的显式契约，生成代码会绑定；但**窗口级生命周期事件**（设计器属性面板里的 `LoadedHandler`、`ClosingHandler`、`ContentRenderedHandler` 等）不会生成 C# 绑定。

原因是这些处理器名指向 `forms/<Name>.e` 里的 EPL 子程序，而且设计器在打开或新建窗体时会**无条件**把空的 `LoadedHandler` 自动填成 `<窗体名>_InitializeWindow`。C# code-behind 里没有这些方法，若照搬就会生成 `this.Loaded += (_, _) => this.MainForm_InitializeWindow();` 并触发 **CS1061：找不到 MainForm_InitializeWindow 的定义**。生成代码现在只输出一段说明注释并列出被忽略的配置，不会静默丢信息。

正确做法就是本例 `MainForm.cs` 构造函数里的标准 WPF 写法：

```csharp
public MainForm()
{
    InitializeComponent();
    Loaded += (_, _) => 状态栏.Text = "窗口已加载：界面来自设计器，事件逻辑来自 C#";
}
```

> 同时，EplStudio 现在只对 EPL 语言工程自动注入 `<Name>_InitializeWindow` 初始化钩子；C# 工程加载窗体时不再被写入这个 EPL 专用名字。已有的 EPL 工程行为不变。

### 入口必须是 `[STAThread]`（否则 F5 后运行时崩溃）

WPF 的 `Window` 构造要求入口线程为 STA。若把 `Program.cs` 写成顶层语句：

```csharp
var application = new Application();
application.Run(new MainForm());
```

Roslyn 会合成 `<Main>$` 入口点，它**不带** `[STAThread]`，程序一运行就抛
`InvalidOperationException: 调用线程必须为 STA，因为许多 UI 组件需要此项要求`
（堆栈指向 `Window..ctor()` → `MainForm..ctor()`）。所以本案例用标准写法：

```csharp
[STAThread]
public static void Main()
{
    var application = new Application();
    application.Run(new MainForm());
}
```

EplStudio 现在有两层保护：新建 C# 窗口工程的默认模板就带 `[STAThread] Main`；若你仍写了纯顶层语句入口，编译宿主会用 `CSharpWindowEntryPointGuard` 自动把它包装成显式 `[STAThread] Main`（保留 `using` 并用 `#line` 还原行号）。已有显式 `Main`、已标注线程模型或含 `return`/`await`/类型声明的复杂入口不会被改写。

> 顺带修复了生成代码的坐标类型：`Canvas.LeftProperty` / `TopProperty` 必须收到 `double`，写成整数字面量 `24` 会在运行时抛 `ArgumentException: “24”不是属性“Left”的有效值`；生成器现在输出 `24.0`。

**当前支持范围**

设计器代码生成支持教学常用控件：**TextBlock、Label、TextBox、Button、StatusBar、Border、GroupBox、ListBox、ComboBox、CheckBox、DataGrid**（第 12 阶段扩展）。新案例 `DesignerDataGridWorkbench` 等演示了新控件：`ComboBox`/`ListBox`/`DataGrid` 用 `SelectionChangedHandler` → `SelectionChanged`，`CheckBox` 用 `ChangedHandler` → `Click`；设计器双击这些控件会自动写入对应字段并在窗体 partial 类生成可编辑实例方法。`Border` 继承 `Decorator`，生成器不再给它设置 `FontSize`（否则 CS0117）。工业组件（OPC UA、串口、Modbus、摄像头等）仍应通过 EPL 工程或运行时组件使用，不在本次生成范围。布局按设计器的 Canvas 坐标还原，含 ScrollViewer；复杂 Grid/Dock 容器和样式不在首轮范围。窗口级生命周期事件不生成绑定，请在 code-behind 构造函数里订阅（见上节）；控件级事件只在 code-behind 已实现时才生成绑定（Button 用 `Click`，Label 用 `MouseLeftButtonUp`），未实现会给出 `EPLDESIGN1` 警告。

**窗口尺寸与滚动条**

设计器 JSON 里的 `Width` / `Height` 是**设计画布（客户区）**尺寸；而 WPF 的 `Window.Width` / `Height` 是含标题栏与系统边框的**外框**尺寸。早期生成器把两者设成同一个值，客户区永远比画布小一圈，于是运行窗口无条件出现水平/垂直滚动条；而且画布尺寸跟着窗口一起变大，单靠把窗口调大消不掉。

现在生成代码在窗口正常显示时先按内容自适应（`SizeToContent = WidthAndHeight`），把窗口撑到「画布 + 非客户区」，内容呈现后恢复 `Manual`：初始状态没有滚动条，之后你主动把窗口缩小时，滚动条才会按真实需要出现。`Maximized` / `Minimized` 以及屏幕工作区放不下画布时会退回固定尺寸并允许滚动。布局仍是 Canvas 绝对坐标，缩小窗口时被遮住的控件靠滚动条查看，不是自适应 Grid/Dock 布局。

## 窗口尺寸策略与画布滚动条（属性面板）

「窗口调多大都有滚动条」的根源是**窗口外框尺寸**和**设计画布尺寸**被当成了同一个数。现在属性面板把这件事拆开，并全部持久化到 `forms/*.json`：

| 属性 | 可选值 | 默认 | 作用 |
| --- | --- | --- | --- |
| `SizeToContentMode` | `Auto` / `Manual` / `Width` / `Height` | `Auto` | 窗口是否按画布自适应。`Auto` 会把运行窗口撑到「画布 + 标题栏/边框」，初始不出现滚动条；`Manual` 使用固定外框尺寸，画布比客户区大时按滚动条属性处理。最大化/最小化窗口一律按 `Manual`。 |
| `CanvasHorizontalScrollBarVisibility` | `Auto` / `Visible` / `Hidden` / `Disabled` | `Auto` | 设计画布的水平滚动条。 |
| `CanvasVerticalScrollBarVisibility` | 同上 | `Auto` | 设计画布的垂直滚动条。 |

属性面板「窗体属性」里对应「窗口尺寸策略」「画布滚动条」两个新分组，下方还有**实时尺寸诊断**：设计画布尺寸、预计运行窗口外框（约 +16×39，随 DPI/主题变化）、所有控件的最大内容边界，以及控件超出画布时的警告。改宽高、拖动控件、切换策略都会即时刷新；宽高标签也已改成「宽度 / 高度（画布/客户区）」，避免再把它当成窗口外框。

示例（写在 `forms/MainForm.json` 中，其余字段省略）：

```json
{
  "Name": "MainForm",
  "Width": 560,
  "Height": 400,
  "SizeToContentMode": "Manual",
  "CanvasHorizontalScrollBarVisibility": "Disabled",
  "CanvasVerticalScrollBarVisibility": "Disabled"
}
```

这组属性同时驱动 **C# 设计器生成路径**（`DesignerFormCodeGenerator`）和 **EPL 转译路径**（`CSharpTranspiler`），改一处两条路径都生效；撤销/重做快照、属性搜索与非法值白名单校验也已同步。旧工程 JSON 没有这些字段时反序列化得到默认 `Auto` / `Auto` / `Auto`，行为与修复后一致，不会回归。

> 注意：这些属性既驱动**生成出来的窗口**，也驱动 **IDE 设计画布上方的窗口预览**（见下一节）。属性面板与预览属于 IDE 自身 UI，需要重启 EplStudio（或从源码重新构建后启动）才会出现新控件；JSON 里手工写入新属性也会即时反映到预览。

## 设计预览实时反映窗口样式

设计画布上方本来就有一层「窗口预览」：标题栏、图标、标题文字、最小化/最大化/关闭按钮、边框与阴影，都会随「窗口边框样式」「窗口调整方式」「标题」「图标」「宽高」「背景色」即时变化。本轮把刚加的三组样式属性也接进同一条链路，所以**在属性面板里选择，预览立刻变化**：

- **画布滚动条**：预览在画布右侧 / 下方画出模拟滚动条轨道与滑块。选「固定外框尺寸」→ 客户区比画布小 16×39，横拉与下拉立刻出现；切回「按画布自动调整」→ 窗口撑到画布 + 非客户区，两个滚动条立刻消失。`Width` / `Height` 单向自适应会出现连锁滚动条（一条出现后占去 17px，反过来触发另一条），与真实 WPF `ScrollViewer` 一致。
- **滚动条可见性**：`Visible` 常显、`Auto` 按需、`Hidden` / `Disabled` 不画轨道（诊断文字会说明两者运行期语义差别）。
- **尺寸策略徽标**：标题栏右侧显示当前策略与「有/无滚动条」，一眼看清属性与预览的对应关系。
- **尺寸诊断**：预览下方的文字同步说明客户区、预计外框、控件内容边界；控件超出画布时会明确提示「超出部分不在滚动范围内，请增大画布或移动控件」——滚动范围由固定尺寸的画布决定，而不是控件边界。

模拟规则集中在 `src/EplStudio.App/DesignerScrollBarPreviewRules.cs`（纯计算、不引用 WPF 类型，便于单元测试），由 `ApplyDesignerWindowChrome()` 在每次 `RenderDesignerCanvas()` 时调用；属性变更（`DesignerFormOption_Changed` / `DesignerProperty_Changed`）都会触发重绘，因此不需要按 F5 或重新生成。预览轨道放在画布外侧的 `DesignerCanvasViewportGrid` 中，不遮挡控件，也不受 `DesignerCanvas.Children.Clear()` 影响；「适应窗口」缩放会把滚动条占用的 17px 一并计入外框。

> 边界：预览是**几何模拟**，不是把生成的窗口真的跑起来；非客户区按 16×39 DIP 估算，随系统 DPI/主题略有差异。`Hidden` 与 `Disabled` 在预览里都不画轨道，区别只在运行期是否允许程序化滚动。无边框窗口没有标题栏，策略徽标也随标题栏一起隐藏，但下方文字诊断仍然有效。

## 用代码控制所有属性

属性面板里的每一项不只是设计期静态配置：**生成的窗口自带一个 `设计器`（`Properties`）控制器，可以在 code-behind 里读、写、恢复任意属性**。EPL 路径本来就有 `设置窗体标题` 等专用函数，本轮补齐了统一的 `设置窗体属性 / 取窗体属性`，两条路径现在都能用代码控制面板里的全部功能。

### 能做什么

| 代码 | 作用 |
| --- | --- |
| `设计器.Get("标题")` | 读取窗体属性当前运行值（统一返回字符串） |
| `设计器.Set("标题", "生产看板")` | 设置窗体属性，立即作用到 `Window` / `Canvas` / `ScrollViewer` |
| `设计器.属性名列表` / `设计器.Names` | 全部可代码控制的窗体属性名（25 项） |
| `设计器.Describe("窗口尺寸策略")` | 属性说明与可用值 |
| `设计器.Reset("标题")` / `设计器.Reset()` | 恢复一个或全部属性的设计值 |
| `设计器.Control("登记按钮")` / `设计器.控件(…)` | 按设计器里的控件原名取得原生 WPF 控件 |
| `设计器.控件名列表` / `设计器.ControlNames` | 本窗体全部控件名 |
| `设计器.GetControl("登记按钮", "文本")` | 读取控件通用属性 |
| `设计器.SetControl("登记按钮", "文本", "开始采集")` | 设置控件通用属性（20 项） |
| `设计器.控件属性名列表` | 全部控件通用属性名 |

属性名支持中文名、FormDefinition 英文字段名和简称，例如 `标题` / `Title`、`画布宽度` / `Width`、`窗口尺寸策略` / `SizeToContentMode` 都能解析到同一属性。常用属性还提供中文强类型便捷写法：`设计器.标题 = "…"`、`设计器.画布宽度 = 880`、`设计器.窗口置顶 = true`、`设计器.背景色 = "#FFF8F9FB"` 等。

### 完整示例（写在窗体代码页的构造函数或事件处理器里）

```csharp
public partial class MainForm
{
    public MainForm()
    {
        InitializeComponent();

        // 1. 窗体属性：属性面板里的每一项都能这样控制
        设计器.Set("标题", "生产看板");
        设计器.Set("画布宽度", "880");
        设计器.Set("窗口尺寸策略", "Manual");
        设计器.Set("画布水平滚动条", "Visible");
        设计器.Set("背景色", "#FFFFF4E5");
        设计器.Set("窗口置顶", "true");
        设计器.Set("主题", "深色");

        // 2. 读取与自查
        string 当前标题 = 设计器.Get("标题");
        string 说明 = 设计器.Describe("窗口尺寸策略");
        foreach (string 名称 in 设计器.属性名列表)
            Console.WriteLine(名称 + " = " + 设计器.Get(名称));

        // 3. 控件属性：用设计器里的控件原名
        设计器.SetControl("登记按钮", "文本", "开始采集");
        设计器.SetControl("设备输入", "可见", "false");
        设计器.SetControl("设备输入", "字体大小", "18");
        string 按钮文字 = 设计器.GetControl("登记按钮", "文本");
        var 原生按钮 = 设计器.Control("登记按钮");   // 之后可访问任意 WPF 原生属性

        // 4. 恢复设计值
        Loaded += (_, _) => 设计器.Reset("标题");
        // 设计器.Reset();   // 恢复全部
    }
}
```

### 属性清单与校验

窗体属性（25 项）：`名称`（只读）、`标题`、`窗体图标`、`画布宽度`、`画布高度`、`背景色`、`窗口背景色`、`窗口边框样式`、`窗口调整方式`、`可调整大小`、`窗口尺寸策略`、`画布水平滚动条`、`画布垂直滚动条`、`最小宽度`、`最小高度`、`最大宽度`、`最大高度`、`启动位置`、`左侧位置`、`顶部位置`、`启动状态`、`窗口置顶`、`在任务栏显示`、`窗体透明度`、`主题`。

控件通用属性（20 项）：`名称`（只读）、`文本`、`X`、`Y`、`宽度`、`高度`、`字体大小`、`前景色`、`背景色`、`透明度`、`可见`、`启用`、`鼠标提示`、`Tab顺序`、`Tab停靠`、`选中`、`只读`、`值`、`选中索引`、`下拉选项`。

`Set` 会按属性类型校验：枚举属性只接受白名单值（非法值抛出带可用值清单的 `ArgumentException`）、数值属性用 `InvariantCulture` 解析有限数值、布尔接受 `true/false` 以及 `真/假`、`是/否`、`1/0`、颜色交给 `BrushConverter`。控件属性按控件实际类型分发，不支持的组合会给出明确错误，而不是静默失败。

### EPL 工程对照

EPL 路径保留 `设置窗体标题` / `设置窗体尺寸` / `设置窗体背景色` / `设置控件文本` 等专用函数，同时新增统一入口：

```epl
设置窗体属性("MainForm", "窗口尺寸策略", "Manual");
设置窗体属性("MainForm", "画布水平滚动条", "Visible");
输出(取窗体属性("MainForm", "标题"));
```

### IDE 属性面板里的「代码控制」区

属性面板窗体属性区下方新增一个「代码控制」分组：下拉选择任意属性，立即显示对应的 `设计器.Set / Get / Reset` 三行代码（值取自当前设计值）；「复制当前代码」写入剪贴板，「复制全部属性示例」生成一份覆盖 25 项窗体属性、控件属性与枚举属性的完整示例。属性改动会实时刷新代码预览，学员可以直接从 UI 过渡到代码。

> 边界：`名称` 是编译期确定的类名，只读；`Reset()` 会跳过只读与派生别名属性，并把「启动位置」放在最后应用，避免定位属性为生效而切到 `Manual` 后覆盖设计值。`Get` 返回的是**当前运行值**，例如自动尺寸策略在窗口呈现后会回到 `Manual`，这是 WPF 的真实状态而非设计值；需要设计值时用 `Reset`。控制器由生成器注入 `Designer.g.cs`，不需要在学员工程里添加任何引用或 NuGet 包。

## 练习与安全边界

- 在设计器里新增一个“清空”按钮，`ClickHandler` 填 `清空表单`，再到 `MainForm.cs` 实现该方法，把两个输入框清空。
- 修改按钮文本后直接 F5，确认界面来自 JSON 而不是硬编码。
- 在 `MainForm.cs` 里加一个空值校验测试规则，保持 UI 事件方法尽量薄。

本案例不连接数据库、网络、PLC 或文件系统，不写入用户数据。界面生成是构建期行为，不覆盖学员源码；但设计器保存 JSON 时会更新界面定义，重要逻辑应始终写在 code-behind，而不是 Designer 生成区域。方案背景见 `docs/CSharp设计器方案调研.md`。
