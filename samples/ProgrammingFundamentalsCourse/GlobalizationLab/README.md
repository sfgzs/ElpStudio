# C# 区域文化与 UTC：数字、日期和排序

`DesignerLocalizationWorkbench` 是 WPF 界面层的多语言切换；本案例是**控制台层的深入对照**：同一份数据在不同 `CultureInfo` 下如何显示，以及为什么持久化必须用 UTC + `InvariantCulture`。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。纯内存计算，不读系统时区数据库、不访问网络。

| 课 | 内容 |
|---|---|
| 1 | `1234.50` 在 `zh-CN` / `en-US` / `de-DE` / Invariant 下的数字格式 |
| 2 | UTC 短日期与固定偏移换算（东八区） |
| 3 | `StringComparer.Create(culture, ...)` 区域排序差异 |
| 4 | UTC / InvariantCulture 原则与边界 |

## 教学要点

- **德式分隔符最有教学价值**：`de-DE` 把 `1234.50` 写成 `1.234,50`，与 `en-US` 的 `1,234.50` 完全相反。若用当前区域设置解析持久化数据，会直接读错。
- **显示 vs 存储**：`FormatDate` / `FormatNumber` 面向人；`OrmComparison` 的 UTC 时间戳、`DesignerLocalizationWorkbench` 的 `FormatUtc`、`PricingRules` 的 `InvariantCulture` 修复都遵循「存储用稳定格式」。
- **固定偏移而非系统时区 ID**：Windows 用 `China Standard Time`，Linux 用 `Asia/Shanghai`，`FindSystemTimeZoneById` 跨平台会抛异常；本例用 `AddHours(8)` 演示换算，生产项目应显式处理时区转换库与夏令时。
- `IsSupported` 用白名单，未知文化回退到 Invariant，避免把无效文化名直接传给格式化 API。

## 边界

不涵盖夏令时、`TimeZoneInfo` 完整 API、日历系统（如农历/回历）、双向文本与右到左布局、字符串规范化（Normalization）或 ICU 版本差异。
