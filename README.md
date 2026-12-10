# EplStudio

**中文可视化桌面开发工具** —— 用中文写脚本、拖控件做界面，一键编译成 Windows 软件。

[![最新版本](https://img.shields.io/github/v/release/sfgzs/ElpStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=%232563eb)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![平台](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![界面语言](https://img.shields.io/badge/%E7%95%8C%E9%9D%A2%E8%AF%AD%E8%A8%80-%E4%B8%AD%E6%96%87%20%C2%B7%20English%20%C2%B7%20Bahasa-16a34a)](#三语界面实时切换)
[![许可](https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF-%E5%85%8D%E8%B4%B9%E7%94%A8%E4%BA%8E%E4%B8%AA%E4%BA%BA%E4%B8%8E%E5%95%86%E4%B8%9A-eab308)](#九许可与第三方组件)

<p align="center">
  <img src="docs/images/ui-zh.png" alt="EplStudio 主界面（简体中文）" width="920">
</p>

> 本仓库只发布**可运行的更新包与安装包**，不包含源代码。下面从使用与架构两个角度介绍这个工具。
>
> [English](README.en.md) · [Bahasa Indonesia](README.id.md)

---

## 一、这是什么

EplStudio 是一个面向**工业自动化与桌面工具开发**的集成开发环境（IDE）。它的取舍很明确：

- **让不熟悉框架的人也能做出专业软件**：脚本用中文关键字，界面靠拖拽，编译和打包都是一键。
- **能直接对接现场设备**：Modbus、S7、OPC UA、MQTT、EtherNet/IP、串口、CAN 等工业协议内置为组件，属性面板填参数即可。
- **产出是真正的 Windows 程序**：不是脚本解释运行，而是编译成 EXE / DLL，可分发、可安装、可自动升级。

它**不是**低代码网页工具，也不依赖浏览器宿主：设计器、调试器、编译器宿主都在本地，离线可用。

## 二、快速开始

| 方式 | 步骤 |
| --- | --- |
| **安装包（推荐）** | 下载 `EplStudio-Setup-x.y.z.exe` → 双击 → 阅读许可 → 选择位置 → 完成。不需要管理员权限，自动创建桌面快捷方式与卸载项 |
| **便携版** | 下载 `EplStudio-x.y.z-win-x64.zip` → **整个 zip 解压到同一目录** → 运行 `EplStudio.App.exe`（不要只复制单个 exe） |
| **自动升级** | 软件内「帮助 → 检查更新 → 下载并安装」，退出后自动替换并重启 |
| **系统要求** | Windows 10 / 11（x64）；已自带 .NET 运行时，无需另外安装 |

默认安装位置 `%LOCALAPPDATA%\Programs\EplStudio`，卸载走「设置 → 应用」或安装目录下的 `uninstall.ps1`。

## 三、界面

主界面是典型的四区布局，所有面板都可停靠、浮动、隐藏，布局可保存：

| 区域 | 作用 |
| --- | --- |
| 左侧 | **项目**树（源码、窗体、资源、依赖）、**资源**目录、**工具箱**（按类别分组的控件） |
| 中间 | **可视化设计器**：拖控件、调属性、看设计预览；上方标签页切换代码页与窗体页 |
| 右侧 | **属性**面板（含搜索、分类、事件页）与**层次结构**（控件树，可展开/定位/重命名） |
| 底部 | **输出 / 程序控制台 / 错误列表 / 提示**，编译诊断可双击定位到行 |

非可视组件（定时器、通讯客户端、数据库连接等）在画布下方独立托盘，不挤占界面空间。

### 三语界面实时切换

「帮助 → 语言」可在**简体中文 / English / Bahasa Indonesia** 之间即时切换，无需重启：

<p align="center">
  <img src="docs/images/ui-en.png" alt="English UI" width="440">
  <img src="docs/images/ui-id.png" alt="Antarmuka Bahasa Indonesia" width="440">
</p>

- 切换会同时更新窗口标题、菜单、工具栏、面板、按钮与提示文字，并记住选择（下次启动保持）。
- 词表是 `Localization/ui-texts.tsv`（中文原文 / 英文 / 印尼语三列，一行一条）：命中的才替换，没有译文的保持中文，**不会出现空白或乱码**。
- 项目自身的名称、控件文字属于用户内容，不参与翻译。

## 四、它能做什么

| 能力 | 说明 |
| --- | --- |
| **三种语言同一工程** | 中文脚本（EPL）、C#、C++ 可共存；EPL 由 Roslyn 转译为 C# 后编译 |
| **可视化设计** | 多窗体、拖拽布局、属性编辑、层次树、实时预览、控件对齐/分布/等距 |
| **业务控件** | 表格、树、图表、趋势曲线、报警、配方、定时器、文件监视、数据库表/视图 |
| **工业通讯** | Modbus TCP / RTU / UDP、西门子 S7、OPC UA、MQTT、EtherNet/IP（CIP）、串口、TCP/UDP、WebSocket、CAN、FTP、HTTP 代理 |
| **调试** | 断点、逐语句/逐过程/跳出、调用堆栈、变量监视、运行日志、编译错误定位与修复建议 |
| **打包发布** | 一键生成独立 EXE / DLL / 控制台 / ASP.NET Core 网页；内置自更新 |
| **AI 辅助** | AI 代码助手与 AI 窗体设计：支持 DeepSeek、通义、智谱、Kimi、OpenRouter、本地 Ollama 及自定义 OpenAI 兼容 API；密钥用 DPAPI 加密保存在本机，不随工程分发 |
| **教学案例** | 内置 **112 个**示例工程，从语法基础到工业看板、多窗体方案、通讯实训 |

### 工业通讯参数可直接在代码里控制

属性面板负责可视化配置，代码负责最终取值——**两者冲突时以代码为准**，方便现场调试与参数化：

```epl
// 中文属性名支持补全与悬浮说明
PLC.地址 = "127.0.0.1";
PLC.端口 = 44818;
PLC.超时 = 3000;

如果 PLC.连接() 则
    输出("已连接：" + PLC.读取("D100"))
否则
    输出("连接失败：" + PLC.错误信息)
结束如果
```

## 五、架构

EPL 不是解释执行：源码先经**词法 / 语法分析**转译为 C#，再由 Roslyn 编译，产物是标准 .NET 程序。

```
EPL 源码(.e) ──词法/语法分析──► AST ──转译──► C# 源码 ──Roslyn 编译──► EXE / DLL
                                                          ▲
                                                  独立编译器宿主进程
```

| 模块 | 职责 | 关键点 |
| --- | --- | --- |
| `EplStudio.App` | IDE 主体：设计器、编辑器、调试器、属性面板、更新窗口 | WPF；属性/事件驱动；布局可持久化 |
| `EplStudio.Language` | EPL 词法、语法、AST、C# 转译、诊断 | 中文关键字与标识符；错误定位到行列 |
| `EplStudio.Runtime` | 程序运行时：通讯协议栈、数据库、图表、文件、系统能力 | 纯库，不依赖 IDE，编译产物直接引用 |
| `EplStudio.CompilerHost` | 独立编译器宿主进程（net11 目标） | 与 IDE 隔离，编译崩溃不影响编辑器 |
| `EplStudio.Update` | 自更新：Release 解析、SemVer 比较、下载校验、安装脚本 | 见第七节 |
| `EplStudio.Setup` | exe 安装器：负载打包、解压安装、快捷方式、卸载 | 单文件、免管理员 |
| `EplStudio.Cli` | 命令行构建 / 诊断入口 | 便于 CI 与批处理 |
| `EplStudio.Tests` | 单元与端到端测试 | 转译契约、通讯回环、更新链路 |

**设计取舍**：编译器宿主独立进程，避免用户代码把 IDE 带崩；更新用「退出后脚本替换」而非热加载，避开 DLL 占用；通讯组件统一「属性 + 代码」双通道配置，保证界面所见即代码所得。

## 六、编译与发布

```bash
# 编译 IDE
dotnet build src/EplStudio.App/EplStudio.App.csproj -c Release

# 发布自包含 win-x64（含编译器宿主）
dotnet publish src/EplStudio.App/EplStudio.App.csproj -c Release -r win-x64 --self-contained true -o out

# 一键打包安装包
tools/自动发布工具/一键打包安装包.bat

# 一键发布到 GitHub Releases（打包 zip + 安装包并上传）
tools/自动发布工具/Publish.ps1 -PublishVersion 0.1.11
```

- **单一版本源**：`src/Version.props` 的 `EplStudioVersion` 是唯一需要改的版本号，程序集版本、文件版本、安装包版本、Release 标签全部跟随。
- **发布工具**：构建 → 捆绑编译器宿主并做启动冒烟测试 → 压缩 zip → 生成安装包（校验文件版本）→ 建 Release → 传两个附件 → 写更新说明。
- 发布**只上传可运行程序，不上传源码**。

## 七、更新与版本管理

- **版本号**：SemVer 2.0（`MAJOR.MINOR.PATCH[-pre][+build]`），预发布优先级低于同名正式版，构建元数据不参与比较。
- **取最新版**：客户端拉取 Release **列表**后按版本号取最高正式版，而不是用 `/releases/latest`——后者按创建时间返回“最近发布”，补发旧版本或 draft 先建后发时会指错版本。
- **完整性**：优先用 Release 资源自带的 `sha256:` digest 校验下载包，不匹配就拒绝安装。
- **安装方式**：下载到 `%LOCALAPPDATA%\EplStudio\Updates` → 生成脚本等待 IDE 退出 → 解压覆盖 → 重启，避开 DLL 占用。
- **发布顺序**：先建草稿，传完 zip 与安装包后再写入完整说明并正式发布——用户不会看到缺附件的半成品 Release。

## 八、教学案例（112 个）

按能力分层组织，可在「帮助 → 学习案例」直接打开运行：

| 方向 | 例子 |
| --- | --- |
| 语言基础 | EPL 语法分课、数值/字符串/日期能力实训、异常处理、正则工作台 |
| 界面设计 | 多窗体传值、容器布局、选择与输入控件、Frame/Viewbox/Canvas |
| 工业通讯 | Modbus 回环与帧解析、S7 / OPC UA 读写、MQTT 工作台、WebSocket 长连接、CAN 收发 |
| 数据与业务 | SQLite 台账、工业报警追溯、OEE 与 Andon、SPC 控制图、配方批次追溯 |
| 工程化 | 更新与版本管理、NuGet 调用、测试与诊断、分层架构规范 |
| C# 路线 | 现代语法、异步进阶、EF Core 迁移、ASP.NET Core 本机 API、MVVM 对照 |

案例同时是「元案例」：可以在 IDE 里看到它们的源码、窗体布局与运行效果，改完即跑。

## 九、许可与第三方组件

EplStudio 免费供个人与商业使用：可以用它开发并发布你自己的软件，**程序产出归你所有**；不允许反向工程、转售本软件或移除版权声明。软件按「现状」提供，不附带担保。

- 协议全文：`LICENSE.txt`（安装目录内也有，安装时会先展示）
- 第三方组件：`THIRD-PARTY-NOTICES.txt`（AvalonEdit、NetSparkleUpdater、WebView2、NModbus、OPC UA、OpenCvSharp 等按各自许可授权）

## 十、常见问题

**首次运行提示「Windows 已保护你的电脑」？**
安装包没有数字签名，点「更多信息 → 仍要运行」即可。这是 SmartScreen 对未签名程序的通用提示。

**便携版打不开 / 提示缺少文件？**
必须把 zip **完整解压**到一个目录再运行，不能只复制 `EplStudio.App.exe`——它旁边还有运行时、编译器宿主和示例。

**检查更新提示“当前已是最新”但仍想升级？**
到 [Releases](https://github.com/sfgzs/ElpStudio/releases) 手动下载最新安装包覆盖安装，用户工程与设置不会被删除。

**通讯连不上设备？**
先用内置示例验证链路：Modbus 用「Modbus 多传输协议测试台」，S7 / OPC UA 用对应案例；确认地址、端口、站号 / NodeId 与防火墙。写操作默认关闭，需确认设备安全后显式启用。

## 十一、反馈

遇到问题请到 [Issues](https://github.com/sfgzs/ElpStudio/issues) 描述：**版本号 + 操作步骤 + 现象 + 截图/日志**（「帮助 → 生成诊断包」可导出脱敏日志）。功能建议同样欢迎。
