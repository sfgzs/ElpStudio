# C# 综合实训：离线维修工单

本工程把前面课程中的配置、日志、ADO.NET/SQLite、事务、异步和模块化组合起来，构建一个可重复运行的离线工作流。没有生产连接串、PLC/网络请求或凭据。每次启动会在系统临时目录创建唯一数据库，结束时删除；保留输出用于复查时请改用自己创建的安全副本目录并遵守清理步骤。

## 在 EplStudio 中运行

此工程使用 EplStudio 原生 `project.json` C# 工程；不依赖 Visual Studio `.csproj`。从“文件 → 教学案例 → C# 与 .NET → 配置、日志与数据库综合实训”打开工程，首次生成时 EplStudio 会从 NuGet 还原 SQLite 与 Hosting 包。按 F5 运行。

预期日志包含实训开始、两条带结构化字段的工单和完成数量，最后显示 `[通过]`。执行期间会等待配置指定的模拟延迟，然后在一个 SQLite 事务中写入两条工单。可用 IDE 停止按钮中断运行；数据库失败会明确记录错误。临时数据库在结束时清理。

## 配置分层

`Host.CreateApplicationBuilder(args)` 使用 .NET 通用主机默认配置顺序，后加载的来源覆盖前面的值：`appsettings.json` → 环境变量 → 命令行参数。EplStudio 以工程目录作为 C# 程序工作目录，因此本地教学配置可被正确读取。当前可调模拟延迟（毫秒）范围是 0–2000；可在启动 EplStudio 前设置 `EPLSTUDIO_DEMO__SIMULATION__DELAYMILLISECONDS` 环境变量覆盖默认值。非法或越界配置会清楚报错，不会静默回退。

非法或越界配置会清楚报错，不会静默回退到默认值。`appsettings.json` 中的日志级别可由环境变量/命令行按通用主机配置规则覆盖。不要把密码或密钥放进 appsettings、命令行或源码；真实机密应由部署环境的密钥管理系统提供。

## 模块和调试路线

- `Program.cs`：通用主机、依赖注入、配置、日志和可清理临时路径的组合入口。
- `WorkshopSettings.cs`：配置读取与范围验证。
- `WorkshopRunner.cs`：应用用例；记录开始/完成日志，执行异步等待，并调用数据访问模块。
- `SqliteWorkOrderStore.cs`：本案例内的独立数据访问实现，提供事务迁移、参数绑定和类型化读取；与前置 SQLite 案例保持相同的教学实现。
- `appsettings.json`：非机密默认设置及控制台日志级别。

建议在 EplStudio 的 C# 编辑器中将 `WorkshopRunner.RunAsync` 设为断点（F9）；比较配置来源、观察参数化 SQL 输入和事务边界，再用无效设置或停止运行检查失败/取消路径。日志为控制台结构化事件，不记录凭据。生成、运行和调试均由 EplStudio 原生工程流程完成；本案例不提供 Visual Studio 发布项目。
