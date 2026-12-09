# C# 发布与 CI 门禁：清单校验演练

`CapstoneWorkshop` 演示了框架依赖发布到干净目录，但没有把「发布前要过哪些检查」变成可重复的步骤。本案例把 `docs/教学案例生产化路线图.md` 阶段 5 的门禁做成一个**可运行的清单校验器**。

## 运行

打开工程按 F5，程序扫描**当前工作目录**的文件，读取 `project.json`，逐项打印 `[通过]` / `[失败]` 与合计。它只读文件、不修改、不联网。若在 EplStudio 里工作目录不是工程目录，会看到必需文件「缺失」，这本身就是教学点：CI 必须显式固定工作目录。

## 检查项

| 检查 | 原因 |
|---|---|
| `project.json` / `README.md` / `Program.cs` 存在 | 最小可复现交付物 |
| 至少一份 `*Rules.cs` | 保证核心行为有可链接到测试项目的纯规则 |
| `Language = csharp`、`Version`、`EntryFile` | 工程元数据完整；**版本号不递增，用户副本不会被升级覆盖** |
| 清单无 `password=` / `apikey` | 凭据不进共享配置 |

`Evaluate` 是纯函数：只接收文件名集合与 JSON 文本，因此可以给单元测试喂任意组合（缺文件、缺版本、含凭据）而不碰真实文件系统。

## 发布要点（讲解，不实际执行）

- 框架依赖发布：`dotnet publish -c Release -r win-x64 --self-contained false`。
- 单文件 / 裁剪：`PublishSingleFile`、`PublishTrimmed`；裁剪与反射、序列化、动态加载冲突，必须先在干净目录实跑验证。
- 分析器：`EnableNETAnalyzers` + `AnalysisLevel`，把警告视为错误是课程既有约定。
- 门禁顺序：清单解析 → 生成代码编译 → 专项测试 → 完整 `EplStudio.Tests` → 干净输出目录实跑 → 依赖许可证记录。

## 边界

本案例**不执行** `dotnet publish`、不生成 NuGet 包、不写 CI 配置文件，也不做真实制品签名；只是把「应该检查什么」固化成可测规则。工作目录差异导致的缺失项不是缺陷，而是说明 CI 必须显式指定路径。
