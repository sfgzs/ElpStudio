# 复刻易语言风格 IDE（C# / .NET 8 + WPF）落地开发路线

> 目标：做一套「中文关键字 + 可视化窗体拖拽 + 代码编辑 + 编译生成 EXE」的桌面 IDE，形态对标易语言。
> 技术栈已定：**C# / .NET 8 + WPF**。
> 本文给的是可直接开工的结论性方案，不含中立罗列；每个模块都标注了选型理由、官方地址、验收标准和踩坑点。

---

## 0. 一句话结论（先看这个）

**不要自己写 IL 生成器和虚拟机。** 最省力、最能落地的路线是：

```
中文源码(.e)
   │  ① 词法分析 Lexer（手写递归下降）
   ▼
Token 流
   │  ② 语法分析 Parser
   ▼
AST（抽象语法树）
   │  ③ 转译 Transpiler：AST → 标准 C# 源码
   ▼
C# 源码
   │  ④ Roslyn 编译（Microsoft.CodeAnalysis.CSharp）
   ▼
EXE / DLL（复用 .NET 运行时，自带 GC、标准库、WinForms/WPF 控件）
```

- 前端（语言长什么样）自己造；后端（怎么变成可执行程序）**直接借 Roslyn**，不重复造编译器后端。
- IDE 界面壳用 WPF；代码编辑器用 **AvalonEdit**；窗体拖拽设计器参考开源 **WpfDesigner**。
- 第一版只做「控制台/单窗体 + 常用命令」跑通全链路，调试器、组件市场、打包安装器全部后置。

> 关键限制：**.NET 的 WPF 只能在 Windows 上编译和运行**。开发机必须是 Windows；最终生成的 EXE 也跑在 Windows。跨平台需求不在本期范围。

---

## 1. 整体架构（分层）

```
┌─────────────────────────────────────────────────────────┐
│  IDE 壳层 (WPF)                                            │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌───────────────┐ │
│  │ 窗体设计器│ │ 代码编辑器│ │ 属性面板 │ │ 工具箱/解决方案│ │
│  │(拖拽画布) │ │(AvalonEdit)│ │(PropertyGrid)│ │  管理器       │ │
│  └──────────┘ └──────────┘ └──────────┘ └───────────────┘ │
├─────────────────────────────────────────────────────────┤
│  语言服务层 (Class Library，可单测)                          │
│  Lexer → Parser → AST → 语义检查 → C# 转译 → Roslyn 编译   │
├─────────────────────────────────────────────────────────┤
│  运行时/标准库 (Class Library，被生成的 EXE 引用)            │
│  中文命令封装：输出、输入、变量、消息框、文件、控件绑定…      │
└─────────────────────────────────────────────────────────┘
```

分层原则：**语言服务层不依赖 WPF**，做成独立类库，命令行可单独跑「源码 → EXE」，IDE 只是它的一个前端。这样编译器逻辑能用单元测试覆盖，不被界面卡住。

---

## 2. 技术选型（组件 / 用途 / 官方地址 / License）

| 模块 | 选型 | 用途 | 官方地址 | License |
|---|---|---|---|---|
| 桌面框架 | .NET 8 + WPF | IDE 主界面、窗体设计器画布 | https://dotnet.microsoft.com/ | MIT |
| 代码编辑器 | AvalonEdit 5.x | 代码编辑、语法高亮、折叠、行号 | https://github.com/icsharpcode/AvalonEdit | MIT |
| 窗体设计器参考 | WpfDesigner（SharpDevelop） | 拖拽、选中、对齐、属性联动的实现参考 | https://github.com/icsharpcode/WpfDesigner | MIT |
| 后端编译器 | Roslyn（Microsoft.CodeAnalysis.CSharp） | 把转译出的 C# 编译成 EXE/DLL | https://github.com/dotnet/roslyn | Apache-2.0 |
| 解析器（可选） | Sprache | 若不想手写递归下降，用组合子解析器 | https://github.com/sprache/Sprache | MIT |
| 解析器（可选） | ANTLR4 + C# 运行时 | 语法复杂后再上，先用不上 | https://github.com/antlr/antlr4 | BSD-3 |
| 属性网格 | 自绘 / 或开源 PropertyGrid | 选中控件后编辑属性 | — | — |
| 序列化 | System.Text.Json | 保存工程、窗体布局、控件属性 | .NET 内置 | MIT |

我已下载到项目所在文件夹C:\Users\Administrator\source\repos\EXE\the

**选型理由（倾向性结论）：**
- 解析器第一版**手写递归下降**。易语言风格语法（如果/循环/赋值/调用）规则简单，手写比引 ANTLR 快、报错位置好控；等语法膨胀再换 ANTLR。
- 后端**只用 Roslyn，不做 IL .emit 直写**。直写 IL 要自己处理类型系统、引用解析、异常表，工作量是转译路线的数倍，第一版不值得。
- 设计器**直接读 WpfDesigner 源码学交互模型**，不要从零发明拖拽命中测试、吸附对齐、多选框。

---

## 3. 解决方案目录结构

```
EplStudio/
├─ EplStudio.sln
├─ src/
│  ├─ EplStudio.App/              # WPF 启动工程（IDE 壳）
│  │  ├─ Views/                   # 主窗口、设计器视图、编辑器视图
│  │  ├─ ViewModels/
│  │  └─ Controls/
│  ├─ EplStudio.Language/          # 语言服务层（无 WPF 依赖，可单测）
│  │  ├─ Lexer/                   # 词法分析
│  │  ├─ Parser/                  # 语法分析
│  │  ├─ Ast/                     # 语法树节点定义
│  │  ├─ Semantics/               # 语义检查（类型、未定义符号）
│  │  ├─ Transpiler/              # AST → C# 源码
│  │  └─ Compiler/                # Roslyn 封装：C# 源码 → EXE
│  ├─ EplStudio.Runtime/          # 标准库：被生成程序引用的中文命令实现
│  └─ EplStudio.Tests/             # Lexer/Parser/Transpiler 单元测试
├─ samples/
│  └─ 示例工程/                    # .e 源码 + 窗体 json
└─ docs/
```

---

## 4. 分阶段里程碑（每阶段都有可验收产物）

### M1 — IDE 壳骨架（不碰编译器）
**交付物：** 能打开的 WPF 主窗口，布局分四区。
- 左侧：解决方案/工具箱面板；中间：代码编辑器（AvalonEdit）；右侧：属性面板；底部：输出/错误列表。
- 菜单：新建工程、打开、保存、生成、运行。
- 工程文件用 JSON 落盘：`project.json`（工程名、引用、窗体列表）+ `*.e`（源码）+ `forms/*.json`（窗体与控件）。

**验收标准：** 新建工程 → 写一段文本 → 保存 → 重新打开内容不丢；编辑器有行号、中文不乱码。

### M2 — 语言前端：Lexer + Parser + AST
**交付物：** 命令行程序能把一段中文源码解析成 AST，并打印树结构。
- 先支持最小子集：变量声明、赋值、算术/字符串拼接、`如果…则…否则`、`循环`、命令调用、注释。
- 中文关键字表集中放一张映射表（见 §6.1），便于后期改语法。
- 报错必须带**行列号**，定位到源码位置。

**验收标准：** 单元测试覆盖：正常语句解析、缺分号/括号报错、未闭合字符串报错；AST 结构与预期一致。

### M3 — 转译 + Roslyn 编译，跑通第一个 EXE
**交付物：** 「输出一行字」从中文源码编译成可双击运行的 EXE。
- Transpiler 把 AST 拼成标准 C# 源码（包一层 `class Program { static void Main() }`）。
- Roslyn 引用 `EplStudio.Runtime.dll` 和基础程序集，Emit 成 EXE。
- 错误列表把 Roslyn 的 Diagnostic 映射回 IDE 底部面板。

**验收标准：** 示例源码 `输出("你好，世界")` → 生成 EXE → 运行弹出/打印「你好，世界」；编译失败时错误列表显示原因和行号。

### M4 — 可视化窗体设计器
**当前交付：** 工具箱支持按名称/说明搜索和分类筛选，可拖放或双击添加内置控件与非可视组件；可视控件覆盖常用输入、选择、列表、布局、媒体和图形类型，非可视组件包括 Timer、文件监视、TCP、CIP 和数据库数据源等。控件属性已覆盖名称/内容、坐标与尺寸、字体、文本/内容对齐、前景/背景色、透明度、Tab 顺序、提示、列表项、数值范围、选中/只读/可见/启用等，以及多种控件专属选项。窗体属性支持尺寸约束、背景、图标、窗口样式、启动位置/状态、置顶和任务栏选项。
- 设计器支持多选、整体移动、复制/粘贴/重复/删除、对齐、分布、统一尺寸、窗体内居中、网格吸附；单控件有八方向缩放手柄，窗体有尺寸手柄。提供控件层次结构、非可视组件托盘以及设计操作撤销/重做。
- 多选属性面板可批量编辑坐标、尺寸、透明度、Tab 索引、提示、启用/可见/Tab 聚焦，并显示混合值。设计器撤销/重做快照覆盖完整窗体属性、全部控件属性及选择状态，历史按窗体独立维护；纯单元测试覆盖属性修改的撤销/重做、序列化重开及多窗体历史隔离。仍需通过 WPF 用户流程验证不同属性编辑器的撤销粒度和完整交互。
- 容器控件支持使用 `ParentName` 保存真实父子关系，并可将工具箱控件拖入容器，加载和转译时校验循环、非容器父级及不存在的父控件。控件支持分组标识、整组选择、撤销重做和复制隔离；支持控件间只读/双向基础数据绑定及白名单通用事件映射。可视化事件参数编辑仍未完成。
- 项目工具窗口支持工程文件打开、新建、重命名、删除、刷新和打开工程目录；资源窗口支持资源导入、双击打开、复制路径和删除。编辑器、资源及项目切换流程提供未保存修改处理。
- `window` 工程将窗体和控件定义转译为 WPF 窗口；事件创建会在 `.e` 编辑器生成并定位处理子程序。窗体代码支持按控件名称读写文本/选择值和数值，并支持信息框。编辑代码或设计后会废弃旧 EXE，避免运行旧构建。
- 工程目标可选 `window` 或 `console`，新工程默认窗体；旧控制台工程仍保留控制台编译路径。窗体及控件布局保存在工程 JSON 中。

**建议验收：** 对代表性控件逐类执行“编辑属性→保存/重开→生成→运行”，并验证非法属性反馈、撤销/重做、多个窗体之间切换和资源路径解析；当前自动化测试主要覆盖语言/运行时及插件逻辑，WPF 主窗口和设计器 UI 尚缺少端到端回归覆盖。

### 工具箱插件与开发者扩展（已交付）
- 插件采用声明式 `.epltoolbox.json` 清单，不在 IDE 中加载第三方 DLL 或脚本。插件可贡献多个工具箱预设，指定内置控件类型、显示名称、分类、说明、图标字形、默认属性、用法说明及可选代码模板；生成的控件继续使用现有设计器、属性面板、序列化和编译流程。
- 可视控件预设支持默认 `text`、`items`、`width`、`height`；不可视 Timer/TCP/CIP/FileWatcher 预设支持 `intervalMs`、`remoteAddress`、`port`、`timeoutMs`、`directoryPath`、`watcherFilter`、`includeSubdirectories`。控件属性名以 `DesignerControlDefinition` 支持范围为准；不是新加 C# 控件类型。
- `usage` 在选中控件时显示，可用 `{{name}}` 自动替换控件名。不可视控件可选 `codeTemplate`：双击底部托盘项目时插入当前 EPL 编辑器，支持 `{{name}}` 和 `$` 光标占位符；它是可编辑源码，不会被插件自动执行。可视 Button 事件和不可视 Timer/FileWatcher 事件仍通过既有事件属性/事件创建功能绑定。
- 完整开发项目在 `samples/ToolboxPluginDemo/`：清单同时定义 Button/TextBlock 与 Timer/TcpClient，包含可打开的 `project.json`、窗体 JSON、EPL 事件代码和中文 README；打开样例工程可看事件绑定及控件调用。使用流程：工具箱“安装插件”选择样例清单 → 添加预设 → 设置事件名 → 编写/查看 `forms/MainForm.e` → 生成运行。TCP 例子需在本机另有服务端监听时才连接。
- 在工具箱点击“安装插件”选择清单；插件自动加载，也可“刷新插件”。“开发模板”会在 `%LOCALAPPDATA%\\EplStudio\\ToolboxPlugins` 创建可编辑示例；“插件目录”打开安装位置，删除对应清单即可卸载。插件目录也可直接放入清单。
- 清单 `schemaVersion` 当前为 `1`；`id` 和每个工具的 `id` 必须唯一且仅含字母、数字、点、下划线和连字符。一个插件最多 50 个工具，清单最大 256 KB；只接受工具箱现有控件类型，重复 ID、超限尺寸/数值、超长文本和不支持的控件会被拒绝并报告。修改 JSON 后点刷新。
- 示例：
  ```json
  {
    "schemaVersion": 1,
    "id": "my-first-plugin",
    "name": "我的第一个工具箱插件",
    "version": "1.0.0",
    "tools": [
      {
        "id": "primary-action",
        "name": "主操作按钮",
        "type": "Button",
        "category": "我的插件",
        "description": "一个自定义默认值的按钮预设。",
        "glyph": "★",
        "text": "开始",
        "width": 120,
        "height": 36
      }
    ]
  }
  ```
- 安全边界：插件只能声明式配置已支持控件，不执行插件代码或任意 XAML；若未来需要第三方运行时代码扩展，必须另行提供明确的权限、信任和隔离机制。

### AI 多服务商、聊天与窗体生成（已交付）
- 参考 [Dyad](https://github.com/dyad-sh/dyad) 的 BYOK 和自定义模型服务商配置做法，AI 面板支持 OpenAI、DeepSeek、通义千问、智谱、Moonshot/Kimi、SiliconFlow、OpenRouter、Ollama、LM Studio 和自定义 OpenAI 兼容 API。DeepSeek 使用官方文档中的 `https://api.deepseek.com` 与 `deepseek-flash`；各账号可用模型可能不同，模型 ID 可编辑。
- 主菜单“AI”只保留右侧停靠助手入口。交互参考 [VS Code Copilot Chat](https://github.com/microsoft/vscode) 的统一对话工作流与 [Open WebUI](https://github.com/open-webui/open-webui) 的轻量聊天布局：服务商选择在顶部，低频连接设置折叠，用户只需在同一个聊天框描述问题或任务。
- 助手根据明确的任务表达与当前工程上下文，将消息自动路由为普通问答、代码生成或窗体设计，不再要求用户先选择“代码/窗体”模式。代码草稿在聊天中预览，用户确认后才应用到原目标文件并调用现有构建器；窗体草稿在聊天中展示摘要，确认后应用到原工程设计器。生成内容不会自动运行，切换目标文档/工程后会阻止误应用。
- 勾选后才会将当前源码/窗体定义与编译诊断发送给选定模型；修改现有窗体需要显式勾选上下文分享。聊天框支持拖放或选择 PNG/JPEG/WebP 图片及常见 UTF-8 文本/源码附件；最多 8 个附件、单图 5 MB、单文本文件 1 MB、总计 15 MB，图片需要服务商提供视觉模型。附件只随当次请求发送，不写入聊天历史；其他任意二进制文件和 PDF 暂不支持。更换服务商会清理聊天上下文并作废待应用草稿。窗体设计仍转换为经过白名单、属性和尺寸校验的 JSON 控件定义，可撤销；AI 不生成或执行窗体脚本/XAML。
- 兼容 API 统一使用 `/chat/completions`，图片采用多模态 `image_url` 内容块（参考 [OpenAI Images and vision](https://developers.openai.com/api/docs/guides/images-vision)）；远程服务必须使用 HTTPS（仅 localhost 可使用 HTTP）。模型/端点配置可先保存并切换，连接地址与模型在发送请求时校验，避免未配置完成的服务商阻止切换。OpenAI 兼容层降低供应商耦合，无需每个兼容服务商单独引入 SDK。

### M5 — 调试器（先做轻量版）
**交付物：** 断点、单步、查看变量。
- 第一版**不做原生调试器**：转译时在语句级插桩，在受控进程内执行，断点/变量通过插桩回调回 IDE。
- 断点按源码行号映射到转译后 C# 行号。

**验收标准：** 在某行打断点 → 运行停在该行 → 单步进入/跳过 → 局部变量面板显示当前值。

### M6 — 标准库扩充 + 打包
- 扩充中文命令：输入框、消息框、文件读写、日期、数学、字符串、简单控件绑定。
- 生成单文件 EXE（Roslyn `PublishSingleFile` / 自包含），做安装目录与运行时依赖检查。

**验收标准：** 自带 5 个以上示例工程可编译运行；打包产物在干净 Windows 机器上能跑。

---

## 5. 起步代码骨架

### 5.1 工程与 NuGet 引用

`EplStudio.App.csproj`（WPF 工程）核心包：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <RootNamespace>EplStudio.App</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AvalonEdit" Version="5.0.12" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\EplStudio.Language\EplStudio.Language.csproj" />
    <ProjectReference Include="..\EplStudio.Runtime\EplStudio.Runtime.csproj" />
  </ItemGroup>
</Project>
```

`EplStudio.Language.csproj`（语言服务类库）核心包：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.8.0" />
  </ItemGroup>
</Project>
```

### 5.2 中文关键字映射表（Lexer/Parser 共用）

```csharp
// EplStudio.Language/Lexer/Keywords.cs
namespace EplStudio.Language.Lexer;

public static class Keywords
{
    public static readonly Dictionary<string, TokenKind> Map = new()
    {
        ["如果"]   = TokenKind.If,
        ["否则"]   = TokenKind.Else,
        ["循环"]   = TokenKind.While,
        ["返回"]   = TokenKind.Return,
        ["子程序"] = TokenKind.Func,
        ["真"]     = TokenKind.True,
        ["假"]     = TokenKind.False,
        ["输出"]   = TokenKind.BuiltinPrint,
    };

    // 标识符允许中文：字母、汉字、下划线开头，后接字母/汉字/数字/下划线
    public static bool IsIdentifierStart(char c) =>
        char.IsLetter(c) || c == '_' || IsChinese(c);

    public static bool IsIdentifierPart(char c) =>
        char.IsLetterOrDigit(c) || c == '_' || IsChinese(c);

    private static bool IsChinese(char c) => c >= 0x4E00 && c <= 0x9FFF;
}
```

### 5.3 最小 Lexer（递归下降词法）

```csharp
// EplStudio.Language/Lexer/Lexer.cs
namespace EplStudio.Language.Lexer;

public enum TokenKind
{
    Identifier, Number, String,
    If, Else, While, Return, Func, True, False, BuiltinPrint,
    Assign, Plus, Minus, Star, Slash,
    LParen, RParen, LBrace, RBrace, Semicolon, Comma,
    Eof
}

public readonly record struct Token(TokenKind Kind, string Text, int Line, int Col);

public class Lexer(string source)
{
    private int _pos;
    private int _line = 1;
    private int _col = 1;

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (_pos < source.Length)
        {
            char c = source[_pos];

            if (char.IsWhiteSpace(c)) { Advance(); continue; }
            if (c == '\n') { _line++; _col = 1; _pos++; continue; }
            if (c == '/' && Peek(1) == '/') { while (_pos < source.Length && source[_pos] != '\n') Advance(); continue; }

            if (Keywords.IsIdentifierStart(c)) { tokens.Add(ReadIdentifier()); continue; }
            if (char.IsDigit(c)) { tokens.Add(ReadNumber()); continue; }
            if (c == '"') { tokens.Add(ReadString()); continue; }

            tokens.Add(c switch
            {
                '=' => Single(TokenKind.Assign),
                '+' => Single(TokenKind.Plus),
                '-' => Single(TokenKind.Minus),
                '*' => Single(TokenKind.Star),
                '/' => Single(TokenKind.Slash),
                '(' => Single(TokenKind.LParen),
                ')' => Single(TokenKind.RParen),
                '{' => Single(TokenKind.LBrace),
                '}' => Single(TokenKind.RBrace),
                ';' => Single(TokenKind.Semicolon),
                ',' => Single(TokenKind.Comma),
                _ => throw new ParseException($"无法识别的字符 '{c}'", _line, _col)
            });
        }
        tokens.Add(new Token(TokenKind.Eof, "", _line, _col));
        return tokens;
    }

    private Token ReadIdentifier()
    {
        int start = _pos, line = _line, col = _col;
        while (_pos < source.Length && Keywords.IsIdentifierPart(source[_pos])) Advance();
        string word = source[start.._pos];
        TokenKind kind = Keywords.Map.TryGetValue(word, out var k) ? k : TokenKind.Identifier;
        return new Token(kind, word, line, col);
    }

    private Token ReadNumber()
    {
        int start = _pos, line = _line, col = _col;
        while (_pos < source.Length && char.IsDigit(source[_pos])) Advance();
        return new Token(TokenKind.Number, source[start.._pos], line, col);
    }

    private Token ReadString()
    {
        int line = _line, col = _col;
        Advance(); // 跳过开引号
        int start = _pos;
        while (_pos < source.Length && source[_pos] != '"') Advance();
        if (_pos >= source.Length) throw new ParseException("字符串未闭合", line, col);
        string val = source[start.._pos];
        Advance(); // 跳过闭引号
        return new Token(TokenKind.String, val, line, col);
    }

    private Token Single(TokenKind kind) { var t = new Token(kind, source[_pos].ToString(), _line, _col); Advance(); return t; }
    private char Peek(int n) => _pos + n < source.Length ? source[_pos + n] : '\0';
    private void Advance() { _pos++; _col++; }
}
```

### 5.4 AST 节点 + 转译成 C#

```csharp
// EplStudio.Language/Ast/Expressions.cs
namespace EplStudio.Language.Ast;

public abstract record AstNode;
public record NumberExpr(double Value) : AstNode;
public record StringExpr(string Value) : AstNode;
public record IdentifierExpr(string Name) : AstNode;
public record BinaryExpr(AstNode Left, string Op, AstNode Right) : AstNode;
public record CallExpr(string Name, List<AstNode> Args) : AstNode;
public record AssignStmt(string Var, AstNode Value) : AstNode;
public record ExprStmt(AstNode Expr) : AstNode;
public record BlockStmt(List<AstNode> Stmts) : AstNode;
```

```csharp
// EplStudio.Language/Transpiler/CSharpTranspiler.cs
using System.Text;
using EplStudio.Language.Ast;

namespace EplStudio.Language.Transpiler;

public class CSharpTranspiler
{
    private readonly StringBuilder _sb = new();
    private int _indent;

    public string Transpile(List<AstNode> program)
    {
        _sb.Clear();
        _indent = 0;
        _sb.AppendLine("// 由 EplStudio 自动生成，请勿手改");
        _sb.AppendLine("using System;");
        _sb.AppendLine("using EplStudio.Runtime;");
        _sb.AppendLine("namespace EplGen {");
        _sb.AppendLine("  internal static class Program {");
        _sb.AppendLine("    private static void Main() {");
        _indent = 2;
        foreach (var stmt in program) Emit(stmt);
        _sb.AppendLine("    }");
        _sb.AppendLine("  }");
        _sb.AppendLine("}");
        return _sb.ToString();
    }

    private void Emit(AstNode node)
    {
        switch (node)
        {
            case AssignStmt a:
                Line($"var {a.Var} = {Expr(a.Value)};"); break;
            case ExprStmt e:
                Line($"{Expr(e.Expr)};"); break;
            case BlockStmt b:
                Line("{"); _indent++;
                foreach (var s in b.Stmts) Emit(s);
                _indent--; Line("}"); break;
        }
    }

    private string Expr(AstNode node) => node switch
    {
        NumberExpr n => n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        StringExpr s => $"\"{s.Value}\"",
        IdentifierExpr i => i.Name,
        BinaryExpr b => $"({Expr(b.Left)} {b.Op} {Expr(b.Right)})",
        CallExpr c => c.Name switch
        {
            "输出" => $"RuntimeLib.Print({Args(c.Args)})",
            _ => $"{c.Name}({Args(c.Args)})"
        },
        _ => throw new InvalidOperationException("未知表达式节点")
    };

    private string Args(List<AstNode> args) => string.Join(", ", args.Select(Expr));
    private void Line(string text) => _sb.AppendLine(new string(' ', _indent * 2) + text);
}
```

### 5.5 Roslyn 编译成 EXE

```csharp
// EplStudio.Language/Compiler/RoslynCompiler.cs
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using System.Reflection;

namespace EplStudio.Language.Compiler;

public class RoslynCompiler
{
    public EmitResult CompileToExe(string csharpSource, string outputPath, IEnumerable<string> referenceAssemblies)
    {
        var tree = CSharpSyntaxTree.ParseText(csharpSource);

        var references = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Console).Assembly.Location),
        };
        foreach (var asm in referenceAssemblies)
            references.Add(MetadataReference.CreateFromFile(asm));

        var compilation = CSharpCompilation.Create(
            assemblyName: Path.GetFileNameWithoutExtension(outputPath),
            syntaxTrees: new[] { tree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        using var fs = File.OpenWrite(outputPath);
        return compilation.Emit(fs);
    }
}
```

> 生成的错误用 `emitResult.Diagnostics` 过滤 `Severity = Error`，映射行号后丢进 IDE 底部错误列表。

### 5.6 标准库（被生成 EXE 引用）

```csharp
// EplStudio.Runtime/RuntimeLib.cs
namespace EplStudio.Runtime;

public static class RuntimeLib
{
    public static void Print(object? value) => Console.WriteLine(value);
    public static string Input(string tip) { Console.Write(tip); return Console.ReadLine() ?? ""; }
    // 后续：消息框、文件读写、日期、字符串…
}
```

---

## 6. 关键难点与排查

### 6.1 中文编码
- 工程文件、源码文件**统一存 UTF-8（带 BOM 或显式声明）**；读写时 `File.ReadAllText(path, Encoding.UTF8)`，不要依赖系统默认 ANSI，否则在中文/非中文 Windows 上会乱码。
- Lexer 标识符区间要覆盖汉字（见 `IsChinese`），否则中文变量名切词错误。

### 6.2 Roslyn 引用程序集解析（最容易卡的点）
- 自包含/单文件发布时，`typeof(object).Assembly.Location` 可能为空；要用 `AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")` 拿到平台程序集路径列表来建引用。
- 引用 `EplStudio.Runtime.dll` 时，传它的实际磁盘路径；生成 EXE 后把 Runtime.dll 同目录复制过去，否则运行时找不到类型。
- 目标框架一致：IDE、Runtime、被编译程序都用 `net8.0`，避免引用版本不一致。

### 6.3 窗体设计器交互
- 拖拽命中测试、选中框、8 个尺寸控制点、对齐吸附，直接参考 `WpfDesigner` 的 `Placement`/`DesignItem` 模型，不要自己从零写。
- 设计器画布和代码视图要共享同一份工程模型（ViewModel），改属性双向同步，避免画布和代码各存一份状态。

### 6.4 调试器行号映射
- 转译 C# 时记录「源码行 → 生成行」映射表；断点、报错、单步都靠这张表回定位到 `.e` 源码。第一版别追原生 PDB 调试。

### 6.5 报错体验
- Lexer/Parser 的异常必须带行列号；Roslyn 的 Diagnostic 也要通过映射表回到中文源码行。错误信息用中文展示。

---

## 7. 无管理员权限 / 封闭环境适配

- **SDK 免安装：** 下载 .NET 8 SDK 的 **zip 免安装版**（非 installer），解压到用户目录，把 `dotnet` 加入用户 PATH；不需要管理员权限。
- **NuGet 离线：** 有网机器上 `dotnet restore` 把包缓存下来，复制 `~/.nuget/packages` 到离线机器对应目录；或在内网搭 NuGet 源。AvalonEdit、Roslyn 相关包提前备好。
- **不写注册表 / 不装服务：** 工程、缓存、输出 EXE 都放用户目录（文档或工程目录下的 `bin/`）。
- **运行依赖：** 最终给用户的 EXE 优先做**自包含发布**（self-contained），目标机器无需装 .NET 运行时；单文件体积会大，但省掉目标机部署问题。

---

## 8. MVP 范围建议（先砍这些，别一开始全做）

第一版**只做**：
- 单窗体 / 控制台输出；变量、赋值、算术、字符串、如果、循环、子程序调用；
- 按钮、标签、输入框三种基础控件；
- 断点 + 单步 + 局部变量（插桩版）。

**明确后置：**
- 自定义控件、组件市场、第三方库导入；
- 原生 IL 编译 / 独立虚拟机；
- 多线程、异步、复杂泛型与 OOP 继承体系；
- 代码重构、查找引用、可视化积木编程。

---

## 9. 参考与延伸阅读

- AvalonEdit 仓库与文档：https://github.com/icsharpcode/AvalonEdit ，官网 https://avalonedit.net/
- WpfDesigner（SharpDevelop WPF 设计器，拖拽交互参考）：https://github.com/icsharpcode/WpfDesigner
- Roslyn 仓库：https://github.com/dotnet/roslyn ；Roslyn SDK 官方文档：https://learn.microsoft.com/dotnet/csharp/roslyn-sdk/
- Sprache 组合子解析器：https://github.com/sprache/Sprache
- .NET 下载（选 SDK zip 免安装版）：https://dotnet.microsoft.com/download/dotnet/8.0
- 同类中文编程语言思路参考：文言文 wenyan（https://github.com/wenyan-lang/wenyan ，前端解析 + 后端转译到多语言的范式可借鉴）

---

## 10. 开工顺序（本周可执行）

1. 装 .NET 8 SDK（zip 免安装），新建 WPF 解决方案 + 三个类库（Language / Runtime / Tests）。
2. 跑通 M1 主窗口四区布局，接入 AvalonEdit。
3. 写 §5.2–5.3 的 Lexer，先在控制台把「输出("你好")」切成 Token。
4. 补 Parser + AST + Transpiler + Roslyn 编译，做出第一个能运行的 EXE（M3 打通全链路）。
5. 再回头做设计器（M4）和调试（M5）。

---

## 附：项目实施进度（2026-11-30 更新）

**当前状态：** M1–M3 的 IDE、语言前端和编译全链路已落地；M4 设计器已具有多选、布局操作、八方向缩放、属性检查器及控件/窗体事件等主要能力；轻量调试器、AI 助手、插件和项目/资源管理也已进入产品。路线图应以当前代码和验收结果为准，不再把这些已存在功能列为未来事项。

- 解决方案 `EplStudio.slnx` 包含 WPF IDE、语言服务、运行时、Roslyn 编译宿主、CLI、xUnit 测试和 AvalonEdit 源码项目。语言服务保持不依赖 WPF，编译仍通过单独的 CompilerHost。
- 现有测试覆盖 Lexer/Parser/转译、编辑器语言服务、运行时组件、数据库、插件、工程清单兼容及构建相关逻辑；目前缺少针对 WPF 主窗口和完整用户操作流程的自动化 UI 回归测试。工程 `project.json` 采用 schemaVersion 1；旧文件缺少版本字段时按 v1 兼容，未知版本和缺少必需字段会拒绝加载；清单、窗体 JSON 与源码保存使用同目录临时文件原子替换。不要把测试数量写死在路线图，应以实际测试运行结果为准。
- CompilerHost 当前面向 `net11.0`，用于调用 SDK Roslyn 编译面向 .NET 8 的产物；这是宿主运行时与目标程序运行时的区别。Windows CI 已构建并运行测试，发布自包含 IDE/编译器宿主工件，并在隔离用户配置目录验证两次启动关闭；这不是安装器、代码签名或自动更新器。具体 SDK/部署限制以 `docs/语言规范.md` 的最新说明为准。
- 最近优先工作建议：建立关键设计器用户流程的可重复回归验证，重点覆盖属性编辑、撤销/重做、保存重开及多窗体切换；完整窗体属性和控件属性的撤销/重做快照已实现并有单元测试。暂不为追求“功能齐全”而引入 ANTLR/Sprache、第三方 PropertyGrid 或不必要的 UI 框架重写；只有当现有实现已成为明确瓶颈时再评估替换。

