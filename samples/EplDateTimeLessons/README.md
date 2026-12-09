# EplDateTimeLessons

面向 C# 常用 DateTime / TimeSpan / DateTimeOffset 清单的 EPL 分课实训（10 课，全部离线、可脚本化自测）。

## 运行

```
--all / 0    运行全部 10 课
1 ~ 10       运行单课
```

每课都有 `[通过]` 断言；任何一条变成 `[失败]` 即视为回归。完整能力对照表与边界说明见 [`../EplDateTimeSuiteWorkbench/README.md`](../EplDateTimeSuiteWorkbench/README.md)。

## 课程

| 课 | 主题 | 对应清单分类 |
|---|---|---|
| 1 | Now / UtcNow / Today | 本机当前时间、UTC 时间、今天日期 |
| 2 | 年 / 月 / 日 / 时 / 分 / 秒 / 星期 | 属性取值 |
| 3 | 加年 / 加月 / 加天 / 加小时 / 加分 / 加秒 | Add 增加时间 |
| 4 | 时间差() 与 TotalDays / TotalHours / TotalMinutes | Subtract 计算时间差 |
| 5 | 由天数/小时数/分钟数创建、加上 / 取反 / 绝对值 | TimeSpan 表示间隔 |
| 6 | yyyy-MM-dd、HH:mm:ss、MMMM、dddd、自定义格式 | ToString 控制显示格式 |
| 7 | `TryParse` vs `Parse` 安全性对比 | Parse 转换时间、TryParse 安全转换 |
| 8 | `按格式解析`（TryParseExact） | 按指定格式解析 |
| 9 | 带时区时间、时区偏移、转本地时间 / 转UTC时间 | DateTimeOffset、ToLocalTime、ToUniversalTime |
| 10 | 最小值 / 最大值、是否闰年、月天数、比较 + 综合复盘 | 静态工具与边界值 |

## 记忆重点

1. **Add** 增加时间（第 3 课）、**Subtract** 计算时间差（第 4 课）、**ToString** 控制显示格式（第 6 课）。
2. **Parse** 转换时间但失败抛异常；**TryParse** 安全转换（第 7 课）；**TimeSpan** 表示间隔（第 4、5 课）。

## 边界

- EPL 语法限制：方法调用后不能直接链式取属性，必须先赋中间变量。
- `ToString("MMMM")` / `ToString("dddd")` 输出随 `CurrentCulture` 变化。
- `DateTime.Now` 每次读取都可能变化，断言用相对范围或固定基准时间。
- LINQ / Lambda / 泛型定义 / `async-await` 等仍属于 EPL 语言边界，应切 C# 路径。

## 自动验证

`verification-temp/verify_epl_datetime.py` 用真实编译宿主构建本案例并实跑 `--all`，要求 0 错误 0 警告、输出无 `[失败]` 与未处理异常。
