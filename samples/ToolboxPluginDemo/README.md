# 工具箱插件开发示例：星际专注任务控制台

这不是一页静态预设目录，而是一套可以直接运行的“专注挑战”小工具。示例插件通过声明式工具箱贡献按钮、任务卡、状态栏、倒计时显示和 Timer；项目代码把它们组装成可交互的 30 秒专注 + 10 秒休息循环。

## 试玩

1. 在 EplStudio 工具箱点击“安装插件”，选择本目录的 `EplStudio.Toolbox.Sample.epltoolbox.json`，再点“刷新插件”。你会看到“星际任务 / 操作”“星际任务 / 显示”和“星际任务 / 不可视组件”分类。
2. 直接打开本目录的 `project.json`，或从 EplStudio 教学案例菜单打开新版副本。当前版本为 1.1.1；旧的 1.1.0 用户目录会保留以免覆盖个人修改，请运行新版目录中的工程。切换到窗体设计器底部托盘可看到“专注计时器”。
3. 点击“换个任务”领取任务卡，再点“开始专注”。倒计时每秒更新；专注结束弹出完成提示并自动开始 10 秒短休息。
4. 试试“暂停”和“重置挑战”。休息结束后计时停止，按“开始专注”进入下一轮；完成轮数会累计显示。
5. 双击 Timer 托盘项，把模板插入编辑器。模板中的 `{{name}}` 会替换为控件名，`$` 标记插入位置；对照 `forms/MainForm.e` 查看完整事件代码。

## 插件清单怎么贡献功能

- 9 个工具项全部来自 JSON 清单：4 个 Button、4 个 TextBlock 和 1 个 Timer。插件本身不运行代码，而是把安全的内置控件预设放进工具箱。
- 在 `forms/MainForm.json` 里，每个预设通过 `ToolboxPluginId` + `ToolboxPluginToolId` 关联来源；按钮的 `ClickHandler` 和 Timer 的 `TickHandler` 指向 `forms/MainForm.e` 的子程序。
- `forms/MainForm.e` 展示 `设置控件文本(...)`、`输出(...)`、`信息框(...)`、Timer 的 `Start()` / `Stop()` 以及 Timer 的 `IsEnabled` 属性。共享计时状态放在 `main.e`，窗体页通过 `引用 main;` 明确引用。
- 修改清单后点击“刷新插件”。卸载时删除插件目录里的 `.epltoolbox.json` 清单并刷新。模板只是插入编辑器的文本，不会自动执行。

## 开发边界与安全

EplStudio 当前支持声明式工具箱预设，不是可加载任意 WPF 控件的二进制插件 SDK。清单只能选 IDE 已支持的控件类型；控件绘制、属性编辑、事件绑定、保存和生成代码仍由宿主负责。插件不能借 JSON 注册自定义 C# 类型或在 IDE 进程中执行任意 DLL。

设计参考：

- [VS Code Extension API](https://code.visualstudio.com/api)：以 manifest 声明扩展贡献点，由宿主控制能力范围。这里用更轻的 JSON manifest 描述工具箱贡献。
- [WpfPluginSample](https://github.com/jbe2277/WpfPluginSample)：强调进程隔离及插件故障边界；任意插件代码若要执行，应先设计版本化接口和隔离机制，不能简单反射加载 DLL。

## 清单字段

- 必填：`schemaVersion`（当前为 1）、插件 `id` / `name` / `version`、`tools`；每项需有 `id`、`name`、`type`、`category`、`description`、`glyph`。
- 可视预设：`text`、`items`、`width`、`height`，以及 `usage`。控件仍由 EplStudio 设计器绘制、属性面板编辑、窗体 JSON 序列化和编译器生成。
- 不可视预设：`intervalMs`（Timer）、`remoteAddress`、`port`、`timeoutMs`（TCP/CIP）、`directoryPath`、`watcherFilter`、`includeSubdirectories`（FileWatcher）。底部托盘、属性面板和编译行为使用 IDE 已有实现。
- `usage` 是控件提示中的 EPL 说明，支持 `{{name}}` 占位符。不可视组件可选 `codeTemplate`；双击托盘项目时插入，可使用 `{{name}}` 和 `$` 光标占位符。
- 限制：清单最大 256 KB，每插件最多 50 项；名称/说明/模板和尺寸/数值均有长度或范围限制。`type` 必须是 IDE 已支持的内置类型。未知的自定义类型会被拒绝。

## 当前扩展边界与安全

EplStudio 目前实现的是**声明式工具箱预设插件**，不是可加载任意 WPF 控件的二进制插件 SDK。第三方不能在清单中注册新的 C# 类型、自定义属性面板、事件系统或编译器后端；需要新控件类型时，须先由 EplStudio 增加其设计器/窗体协议/运行时编译支持。插件清单和代码模板都不会自动执行，模板仅在用户双击后插入代码编辑器。

设计参考：

- [WpfPluginSample](https://github.com/jbe2277/WpfPluginSample)：独立进程加载插件，强调插件故障隔离及依赖并存；它也指出宿主与插件 UI 线程同步等隔离限制。
- [VS Code Extension API](https://code.visualstudio.com/api)：以 manifest 声明贡献点、再由宿主控制扩展能力。EplStudio 当前采用更窄的声明式清单，因为任意 DLL 在 IDE 进程中执行会带来完整的本机代码权限，不适合默默启用。

如果未来要支持开发者提供任意新运行时控件，应先设计版本化接口、编译/项目引用传递、签名/信任与隔离进程协议；不能只把 DLL 放进插件目录并反射加载。
