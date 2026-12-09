# C# 多语言与本地化六节实训

按《ELP 完善计划书 · 多语言》六节大纲编排的可运行控制台课程。所有规则都在 `LocalizationRules.cs`（内存资源表与纯函数），`Program.cs` 提供交互式菜单（输入 1–6；`--all` 一次跑完，输出 `[通过]` / `[失败]` 自检行）。不访问网络、不写文件、不依赖第三方包。

## 第 1 节 资源文件与本地化基础

真实 WPF 项目使用 `Resources.resx`（默认）、`Resources.zh-CN.resx`、`Resources.en-US.resx`、`Resources.id-ID.resx`；每条文本以稳定 `x:Key` 标识（例如 `Common_Save`），`ResourceManager.GetString(key, culture)` 按区域取译文。本例用内存字典模拟同样的键值语义：

- `GetText(key, language)` 实现回退链：**当前语言 → 默认语言 zh-CN → Key 本身**，`id-ID` 的 `Term_PLC` 故意缺失用来演示回退。
- `Format(key, language, args)` 用 `string.Format` 处理 `{0}` 占位符——各语言参数顺序可能不同，禁止手工拼接。
- 日期、时间、数字、货币格式交给 `CultureInfo`；持久化用 UTC + `InvariantCulture`，显示时才用区域文化。

## 第 2 节 语言切换服务

`ILanguageService` 思路的最小实现 `LanguageService`：`SupportedLanguages`、`CurrentLanguage`、`SetLanguage(code)`、`GetText(key, args)`、`LanguageChanged` 事件、`SaveSelection()` 模拟 Settings 持久化。要点：

- 同时设置 `Thread.CurrentThread.CurrentCulture` 与 `CurrentUICulture`；
- 重复设置同一语言不触发事件（防重复刷新）；
- 业务代码只调用 `GetText`，不直接操作控件；
- WPF 用 `DynamicResource` 或绑定刷新，复杂界面可重新加载页面，不必强制重启。

## 第 3 节 在线翻译接入

`TranslationClient` 用可注入的委托模拟 HttpClient 接口（真实项目用 `HttpClient` + API Key + 超时/重试/熔断 + `CancellationToken`）。原则：

- **离线优先**：内置 `.resx` 完整可用，只有缺失 Key 才请求在线接口；
- 强缓存 + 批量请求 + 语言包版本号，避免重复调用；
- 译文占位符必须与原文一致，否则拒绝写入缓存；
- 失败（断网/超时/配额耗尽）回退原文，不阻塞界面、不记录密钥。

## 第 4 节 发布与资源打包

`ValidatePackage(keys, languages)` 遍历全部 Key × 全部语言，检查重复 Key、缺失译文、空译文、占位符不一致。发布前确认 zh-CN / en-US / id-ID 附属程序集都打包（自包含/单文件发布尤其容易遗漏）；语言包带版本号，更新失败保留旧包。

## 第 5 节 常见故障排查

`Diagnose(symptom)` 给出五种典型症状的检查清单：显示 Key、切换无效、文字溢出、占位符错乱、回退错误。排查时记录当前语言与问题 Key（不记录敏感内容），修复后回归全部语言。

## 第 6 节 多语言优化方案

- Key 命名规范 `模块_控件_含义`（如 `Login_Btn_Save`），不用中文当键；
- 术语库 `BuildGlossary()` 固定 PLC / HMI / Modbus / OPC UA 等工业术语；
- `TextCache` 高频文本缓存（带容量上限），异步加载与预加载避免切换卡顿；
- 资源分层（基础/模块/动态）、缺失自动扫描、废弃 Key 定期清理。

## 运行

在 EplStudio 菜单「C# 进阶课程 → C# 多语言与本地化六节实训」打开工程按 F5，或在课程目录运行本样例；`--all` 参数一次性执行六节并打印自检结果。
