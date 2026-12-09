# EplStringLessons

面向 C# 常用字符串操作清单的 EPL 分课实训（10 课，全部离线、可脚本化自测）。

## 运行

```
--all / 0    运行全部 10 课
1 ~ 10       运行单课
```

每课都有 `[通过]` 断言；任何一条变成 `[失败]` 即视为回归。完整能力对照表与边界说明见 [`../EplStringSuiteWorkbench/README.md`](../EplStringSuiteWorkbench/README.md)。

## 课程

| 课 | 主题 | 对应清单分类 |
|---|---|---|
| 1 | Length 与 `[i]` 索引 | 取值 |
| 2 | Contains / StartsWith / EndsWith / IndexOf / LastIndexOf | 查找判断 |
| 3 | Substring / Split / Remove / Insert / Replace / 正则.分割 | 提取拆分 |
| 4 | Trim 系 / 大小写 / PadLeft / PadRight / Normalize | 修改整理、大小写、填充对齐、规范化 |
| 5 | `$""` 插值、`{{ }}` 转义、`$@""` 组合 | 字符串插值、固定格式 |
| 6 | `ToString("F2")` 与 `ToString("yyyy-MM-dd HH:mm:ss")` | 数字格式化、时间格式化 |
| 7 | 文本.格式化 / 拼接 / 连接、== / Equals / CompareTo / 文本.比较 | 格式化、拼接、比较 |
| 8 | 文本.判空 / 判空白 / 空文本、`??`、`@""`、`"""..."""` | 判断空值、空值处理、多行字符串、原始字符串 |
| 9 | 编码.UTF8.取字节 / 取文本 / 取字节数 | 编码转换 |
| 10 | `TryParse` vs `Parse` 安全性对比 | 解析转换 |

## 三个重点

1. `$""` 用于插入变量（第 5 课），洞内可直接写 `ToString("F2")`。
2. `ToString()` 控制时间和数字格式（第 6 课），本轮把转译器从「强制 0 参数」放开到「最多 1 个格式串」。
3. `TryParse()` 比 `Parse()` 更安全（第 10 课），失败不抛异常。

## 边界

- `Trim` 系只去空白字符，去指定前缀/后缀请用 `Substring` / `Remove` / `Replace`。
- 强类型 `文本` 变量初始化器保证非 null，`??` 要配合 `文本?` / `变量`。
- 原始字符串按 C# 逐字字符串语义生成，不实现缩进裁剪。
- LINQ / Lambda / 泛型定义 / `async-await` 等仍属于 EPL 语言边界，应切 C# 路径。

## 自动验证

`verification-temp/verify_epl_strings.py` 用真实编译宿主构建本案例并实跑 `--all`，要求 0 错误 0 警告、输出无 `[失败]` 与未处理异常。
