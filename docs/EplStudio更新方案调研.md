# EplStudio 软件更新功能：GitHub 主流方案调研

> 调研日期：2026-12-08 · 目标：为 EplStudio（WPF + .NET 8 + 中文 UI）选一套真实联网自更新方案

## 一、先分清两件事

你仓库里已有的"更新"全是**教学示例**，离线模拟、不联网：
- `EplUpdateSuiteWorkbench`（6 窗工作台：版本比较/检查更新/哈希校验/备份回滚/发布清单）
- `EplUpdateLessons`、C# 版 `UpdateAndVersioningLab`

而 **EplStudio.App 本体没有任何自我更新机制**（不查 Releases、不下载、不自安装）。
本次要补的是后者：让 IDE 能真实检查新版本 → 下载 → 校验 → 应用。

## 二、主流方案对比

| 维度 | **Velopack** | **NetSparkle** | **AutoUpdater.NET** | **Onova** |
|---|---|---|---|---|
| 定位 | 安装器 + 自更新一体 | 更新框架（带预置 UI） | 更新类库（最简） | 轻量更新框架 |
| 内核/语言 | Rust，跨平台 | C#，跨平台 | C#，仅 WinForms/WPF | C# |
| .NET 支持 | .NET 全版本 | 4.x 需 **.NET 10**；**.NET 8 用 3.0.2** | .NET 5+ | .NET 5+ |
| 更新源 | 自定义 / GitHub Releases | Appcast XML（可托管 GitHub） | 服务器 XML（可 JSON 扩展） | **原生 GitHub Releases resolver** |
| 增量更新 | ✅ delta 包（只下变更） | ❌ 全量 | ❌ 全量 | ❌ 全量 |
| 中文 UI | ✅ 内置 39 语言 | 预置 UI 可配（英文为主） | UI 英文（可自定义模板） | 无内置 UI |
| 完整性校验 | 框架内置 | ✅ **Ed25519 签名**（最强） | checksum（MD5/SHA，非签名） | 哈希 |
| 强制更新 | 支持 | 支持 | ✅ Mandatory/Forced 模式 | 手动实现 |
| 集成成本 | 需改用 `vpk` 打包流水线 | 中（保留现有分发） | **最低（一行代码）** | 低 |
| 维护状态 | 🟢 非常活跃（Squirrel 精神后继） | 🟢 活跃（上周有提交） | 🟡 活跃但最近发布约 7 个月前 | 🟠 **维护模式（仅修 bug）** |
| Star 量级 | 高（社区活跃） | ~840 | ~3100（下载 72 万+） | ~500 |
| 许可 | MIT | MIT | MIT | MIT |

## 三、商用许可核实（已逐一到源确认）

四套方案**全部 MIT**，允许商用、修改、再分发乃至出售，无需付费或开源你的代码：

| 方案 | 许可 | 核实方式 | 商用结论 |
|---|---|---|---|
| **Velopack** | MIT | LICENSE 原文（版权 Velopack Ltd.）| ✅ 免费商用，原文明确允许 "sell copies" |
| **NetSparkle** | MIT | GitHub API `license.spdx_id=MIT` | ✅ 免费商用 |
| **AutoUpdater.NET** | MIT | GitHub API `license.spdx_id=MIT` | ✅ 免费商用 |
| **Onova** | MIT | GitHub API `license.spdx_id=MIT` | ✅ 免费商用（但维护模式，不建议） |

**一个容易误解的点**：Velopack 背后有公司 Velopack Ltd.，它**额外**提供付费的托管/云更新服务，但**开源库本身是 MIT、自托管更新完全免费**——你不买它的云服务也一样能商用。这一点别被"有公司"误导。

> MIT 唯一义务：在你的软件里保留对方的版权声明和许可文本（放进"关于/第三方声明"即可）。四家都适用。

## 四、关键结论

1. **Squirrel.Windows 已死**（4 年多没发版），别选；Velopack 是它的官方精神后继。
2. **Onova 在维护模式**，只修 bug，不建议新项目采用。
3. **NetSparkle 4.x 与你的 .NET 8 不兼容**，必须锁 `3.0.2`——这是选它最大的隐性成本。
4. 三家活跃方案的根本分歧在**分发模型**：
   - 愿意改成"安装器 + 增量更新"流水线 → **Velopack** 最现代，中文开箱即用，delta 省流量。
   - 想保留现有 zip/绿色分发、只加"检查更新"按钮 → **NetSparkle 3.x**（签名最强）或 **AutoUpdater.NET**（最省事）。

## 四、针对 EplStudio 的推荐

**首选：Velopack**，理由：
- 你的软件是中文教学 IDE，Velopack **内置中文**，更新提示开箱即用，不用自己翻译 UI。
- **delta 增量更新**对教学 IDE 这种体积较大的程序很值——用户每次只下变更部分。
- Rust 内核 + 自动迁移，长期维护无忧，是当前 .NET 桌面自更新的事实标准方向。
- 代价：要把发布流程切到 `vpk` 打包（你已有 `Publishing/ReleasePipeline.cs`，改造点集中）。

**次选（若不想改分发模型）：NetSparkle 3.0.2**
- Ed25519 签名校验是四家里最强的防篡改方案，适合分发含编译器/运行库的 IDE。
- 保留你现有的发布方式，只加"检查更新"能力。

**不推荐**：AutoUpdater.NET（无密码学签名，UI 英文需自译，更新节奏偏慢）、Onova（维护模式）、ClickOnce（控制力弱、不适合带编译器的复杂 IDE）。

## 五、待你拍板

1. **分发模型**：愿意切到 Velopack 安装器流水线，还是保留现有 zip 分发只加检查更新？
2. **更新源**：用 GitHub Releases，还是自建服务器 appcast？（你提到"看 GitHub 上别人怎么弄"，倾向 GitHub Releases）
3. **是否要签名校验**：教学软件可放宽，但分发编译器建议至少哈希校验。

定了这三点我就开工：接库 → 加"检查更新"入口 → 下载/校验 → 重启应用。

## 六、参考链接

- Velopack：https://github.com/velopack/velopack · 文档 https://docs.velopack.io/
- NetSparkle：https://github.com/NetSparkleUpdater/NetSparkle
- AutoUpdater.NET：https://github.com/ravibpatel/AutoUpdater.NET
- Onova：https://github.com/Tyrrrz/Onova
- .NET 桌面自更新方案对比：https://cloud.tencent.com.cn/developer/article/2647940
