# EPL 时间与日期能力多窗口实训台

## 学习目标

对照 C# 常用 DateTime / TimeSpan / DateTimeOffset 清单：当前时间三态、属性分解、Add 增加时间、Subtract 计算时间差、ToString 控制显示格式、Parse/TryParse/TryParseExact 解析、TimeSpan 间隔与 DateTimeOffset 时区。全部离线运行，不访问网络与设备。

**本工程是多窗口综合工作台**：一个总览窗体 + 六个按能力分类的子窗口，用 `Xxx.窗口打开;` 互相跳转。每个子窗口都是「输入 → 校验 → 处理 → 输出 → 边界说明」的完整闭环，全部离线运行。

## 你给的 C# 常用时间清单 → EPL 能力对照

| 分类 | C# 写法 | EPL 对应 | 状态 |
|---|---|---|---|
| 本机当前时间 | `DateTime.Now` | 日期时间.当前 / 现在 | 本轮新增 |
| UTC 时间 | `DateTime.UtcNow` | 日期时间.UTC | 本轮新增 |
| 今天日期 | `DateTime.Today` | 日期时间.今天 | 本轮新增 |
| 年 / 月 / 日 | `.Year / .Month / .Day` | 时刻.年 / 月 / 日 | 本轮新增 |
| 时 / 分 / 秒 | `.Hour / .Minute / .Second` | 时刻.时 / 分 / 秒 | 本轮新增 |
| 星期 | `.DayOfWeek` | 时刻.星期 | 本轮新增 |
| 加年 / 加月 | `AddYears() / AddMonths()` | 加年() / 加月() | 本轮新增 |
| 加天 / 加小时 / 加分 | `AddDays() / AddHours() / AddMinutes()` | 加天() / 加小时() / 加分() | 本轮新增 |
| 计算时间差 | `Subtract()` | 时间差() / 减() | 本轮新增 |
| 日期格式 | `ToString("yyyy-MM-dd")` | ToString("yyyy-MM-dd") | 已支持 |
| 时间格式 | `ToString("HH:mm:ss")` | ToString("HH:mm:ss") | 已支持 |
| 日期和时间 | `ToString("yyyy-MM-dd HH:mm:ss")` | ToString("yyyy-MM-dd HH:mm:ss") | 已支持 |
| 斜杠日期 | `ToString("yyyy/MM/dd")` | ToString("yyyy/MM/dd") | 已支持 |
| 完整月份 / 星期 | `ToString("MMMM") / ToString("dddd")` | 同名格式串（随区域设置变化） | 已支持 |
| 转换为时间 | `DateTime.Parse()` | 日期时间.Parse() / 解析() | 已支持 |
| 安全转换 | `DateTime.TryParse()` | 日期时间.TryParse() / 安全解析() | 已支持 |
| 按指定格式解析 | `DateTime.TryParseExact()` | 日期时间.按格式解析(文本, 格式, 结果) | 本轮新增 |
| 时间间隔 | `TimeSpan` | 时间间隔 / TimeSpan | 本轮新增 |
| 总天 / 时 / 分 | `.TotalDays / .TotalHours / .TotalMinutes` | 总天数 / 总小时数 / 总分钟数 | 本轮新增 |
| 由数值创建间隔 | `TimeSpan.FromDays() / FromHours() / FromMinutes()` | 时间间隔.由天数创建() / 由小时数创建() / 由分钟数创建() | 本轮新增 |
| 带时区时间 | `DateTimeOffset` | 带时区时间 / DateTimeOffset | 本轮新增 |
| 转本地 / 转 UTC | `ToLocalTime() / ToUniversalTime()` | 转本地时间() / 转UTC时间() | 本轮新增 |
| 时区偏移 | `.Offset` | 时区偏移 | 本轮新增 |
| 静态工具 | `IsLeapYear / DaysInMonth / Compare` | 是否闰年 / 月天数 / 比较 | 本轮新增 |
| 边界值 | `MinValue / MaxValue / TimeSpan.Zero` | 最小值 / 最大值 / 零 | 本轮新增 |

三个重点已专门做成子窗口并配断言：

1. **Add 增加时间**：`增加时间Lab` 演示加年 / 加月 / 加天 / 加小时 / 加分 / 加秒与跨年进位。
2. **Subtract 计算时间差**：`时间差与间隔Lab` 演示 `时间差()` 与 `TotalDays / TotalHours / TotalMinutes`。
3. **ToString 控制显示格式**：`格式化显示Lab` 演示六类格式串；`解析转换Lab` 对比 `Parse` / `TryParse` / `TryParseExact`。

## 子窗口

| 窗体 | 标题 | 功能 |
|---|---|---|
| `当前时间与属性Lab` | 当前时间三态与属性分解 | 日期时间.当前 / UTC / 今天；年、月、日、时、分、秒、星期，以及最小值/最大值。 |
| `增加时间Lab` | Add 系列：增加时间 | 加年 / 加月 / 加天 / 加小时 / 加分 / 加秒；跨月跨年进位由 .NET 负责。 |
| `时间差与间隔Lab` | Subtract 时间差与 TimeSpan 间隔 | 时间差() 得间隔；总天数/总小时数/总分钟数；由天数/小时数/分钟数创建间隔。 |
| `格式化显示Lab` | ToString 控制显示格式 | yyyy-MM-dd、HH:mm:ss、日期+时间、斜杠日期、MMMM 完整月份、dddd 完整星期与自定义格式。 |
| `解析转换Lab` | Parse / TryParse / TryParseExact | Parse 失败会抛异常；TryParse 安全转换；按格式解析严格匹配格式串。重点：处理用户输入优先 TryParse。 |
| `时区与偏移Lab` | DateTimeOffset 与本地/UTC 转换 | 带时区时间.当前 / UTC；时区偏移、转本地时间、转UTC时间、无时区时间。 |

## 本轮补齐

- 新增类型别名：`时间间隔 / TimeSpan`、`带时区时间 / 时区时间 / DateTimeOffset`，并把 `时间` 作为 `日期时间` 别名。
- 新增静态属性：`日期时间.当前 / UTC / 今天 / 最小值 / 最大值`、`带时区时间.当前 / UTC`、`时间间隔.零 / 每天刻度`。
- 新增实例属性：年 / 月 / 日 / 时 / 分 / 秒 / 毫秒 / 星期 / 年内第几天 / 日期部分 / 当天时间 / 刻度 / 时间种类 / 天数 / 小时数 / 总天数 / 总小时数 / 总分钟数 / 总秒数 / 总毫秒数 / 时区偏移 / UTC时间 / 本地时间 / 无时区时间。
- 新增实例方法：`加年 / 加月 / 加天 / 加小时 / 加分 / 加秒 / 加毫秒 / 时间差 / 加上 / 取反 / 绝对值 / 转本地时间 / 转UTC时间 / 转文本`，均带中文别名与参数个数校验。
- 新增静态方法：`日期时间.按格式解析`（TryParseExact）、`时间间隔.由天数创建 / 由小时数创建 / 由分钟数创建 / 由秒数创建 / 由毫秒数创建 / 由刻度创建 / 解析 / 安全解析`，以及 `是否闰年 / 月天数 / 比较`。
- 修复：时间值类型变量的成员访问原本会走窗体控件属性分支，报 `EPL3001`；现在先用类型集合放行并映射到 C# 成员名。

## 关键知识点

- **Add** 增加时间、**Subtract** 计算时间差、**ToString** 控制显示格式，是本清单最核心的三组操作。
- **Parse** 转换时间但失败会抛异常；**TryParse** 安全转换，失败返回假且结果变量保持默认值；**TryParseExact** 还要求严格匹配格式串。
- **TimeSpan** 表示间隔：`总天数/总小时数/总分钟数` 是双精度总量，`天数/小时数/分钟数` 是整数分量，二者别混用。
- `DateTime.Now` 每次读取都可能变化，做基准测试请用固定时间文本（本工作台默认 `2026-12-06 13:14:52`）。
- `DateTimeOffset` 带时区偏移，适合跨时区记录；`DateTime` 只有 `Kind`（Utc/Local/Unspecified），不带偏移量。
- EPL 限制：方法调用后**不能**直接链式取属性（如 `间隔.取反().总小时数`），请先赋给中间变量。
- `ToString("MMMM")` / `ToString("dddd")` 的输出随 `CurrentCulture` 变化；`按格式解析` 固定用 `InvariantCulture` 与 `DateTimeStyles.None`。
- 仍属 EPL 语言边界：LINQ / Lambda / 泛型定义 / `async-await` / 自定义构造函数 —— 需要时切到 C# 路径。

## 边界

- 全部离线运行：不访问公网、不连接设备、不写用户目录，`DateTime.Now` 只取本机时钟。
- **EPL 语法限制**：方法调用后不能直接链式取属性（`间隔.取反().总小时数` 会报 `EPL1001`），必须先赋给中间变量。
- `ToString("MMMM")` / `ToString("dddd")` 输出随 `CurrentCulture` 变化；`按格式解析` 固定用 `InvariantCulture` + `DateTimeStyles.None`。
- `日期时间.Parse` 使用 `CurrentCulture`，跨区域输入建议改用 `按格式解析`。
- 仍不支持：LINQ / Lambda / 泛型定义 / `async-await` / 自定义构造函数 / 运算符重载 —— 这些属于 `docs/语言规范.md` 第 7 节边界，应切到 C# 路径。

## 自动验证

`EplDateTimeCapabilityTests` 断言新语法的转译结果、参数校验错误与案例清单；`verification-temp/verify_epl_datetime.py` 用真实编译宿主构建工作台与控制台课程，要求 `Ok=true`、0 错误 0 警告，并实跑控制台 `--all` 自测。
