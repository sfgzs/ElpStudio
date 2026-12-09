# EPL 字符串能力多窗口实训台

## 学习目标

把 C# 常用字符串操作清单逐类搬到 EPL：取值/索引、查找判断、提取拆分、修改整理、大小写、判空、插值与格式化、拼接、比较、编码、填充对齐、规范化，以及 Parse/TryParse 安全对比。六个子窗口全部离线运行，输入 → 校验 → 处理 → 输出 → 边界说明。

**本工程是多窗口综合工作台**：一个总览窗体 + 六个按能力分类的子窗口，用 `Xxx.窗口打开;` 互相跳转。每个子窗口都是「输入 → 校验 → 处理 → 输出 → 边界说明」的完整闭环，全部离线运行。

## 你给的 C# 常用分类 → EPL 能力对照

| 分类 | C# 写法 | EPL 对应 | 状态 |
|---|---|---|---|
| 取值 | `Length、[i]` | 文本变量.Length / 文本变量[索引]；[i] 返回 char | 已支持 |
| 查找判断 | `Contains / StartsWith / EndsWith / IndexOf / LastIndexOf` | 含中文别名 包含 / 开头是 / 结尾是 / 查找位置 / 查找末位置 | 已支持 |
| 提取拆分 | `Substring / Split` | Split 按字面分隔符；多分隔符用 正则.分割 | 已支持 |
| 修改整理 | `Replace / Trim / TrimStart / TrimEnd` | 另补 Remove / Insert；Trim 系只去空白 | 已支持 |
| 大小写 | `ToUpper / ToLower` | 另补 ToUpperInvariant / ToLowerInvariant | 已支持 |
| 判断空值 | `IsNullOrEmpty / IsNullOrWhiteSpace` | 文本.判空 / 文本.判空白；文本.空文本 取空串 | 已支持 |
| 字符串插值 | `$""` | 本轮新增；{{ }} 输出花括号，洞内可写 ToString(格式) | 本轮新增 |
| 格式化 | `string.Format` | 文本.格式化 | 本轮新增 |
| 拼接 | `string.Concat / string.Join` | 文本.拼接 / 文本.连接，另有 + 与插值 | 本轮新增 |
| 比较 | `== / Equals / CompareTo` | 实例方法与 文本.比较(甲, 乙, 真) 忽略大小写 | 本轮新增 |
| 去除前缀后缀 | `TrimStart / TrimEnd` | EPL 只去空白；去指定字符请用 Substring / Remove / Replace | 边界说明 |
| 时间格式化 | `ToString("yyyy-MM-dd HH:mm:ss")` | 日期时间 变量；本轮放开 ToString 的 1 个格式参数 | 本轮新增 |
| 数字格式化 | `ToString("F2")` | 小数 / 整数 变量；F2/N2/P1/自定义格式均可用 | 本轮新增 |
| 解析转换 | `int.Parse / int.TryParse` | 整数.Parse / 整数.TryParse；TryParse 更安全 | 原有 + 强化教学 |
| 空值处理 | `??` | 本轮新增；配合 文本? / 变量 / 可空返回值 | 本轮新增 |
| 多行字符串 | `@""` | 本轮新增，反斜杠不转义、可跨行 | 本轮新增 |
| 原始字符串 | `"""` | 本轮新增，按逐字语义生成，不解释转义 | 本轮新增 |
| 固定格式 | `$@""` | 本轮新增，插值 + 逐字组合 | 本轮新增 |
| 编码转换 | `Encoding.UTF8.GetBytes` | 编码.UTF8.取字节 / 取文本 / 取字节数 | 本轮新增 |
| 填充对齐 | `PadLeft / PadRight` | 1 参空格填充、2 参指定字符 | 本轮新增 |
| 规范化比较 | `Normalize` | Normalize(FormC/FormD/FormKC/FormKD) | 本轮新增 |

三个重点已专门做成子窗口并配断言：

1. **`$""` 用于插入变量**：`插值与格式化Lab` 演示插值 + `ToString("F2")` 洞内表达式 + `{{ }}` 转义。
2. **`ToString()` 控制时间和数字格式**：`插值与格式化Lab` 演示 F2/N2/P1/自定义与时间格式串。
3. **`TryParse()` 比 `Parse()` 更安全**：`编码与空值Lab` 用同一段非法输入对比两者行为。

## 子窗口

| 窗体 | 标题 | 功能 |
|---|---|---|
| `取值与查找Lab` | 取值与查找判断 | Length、[i] 索引、Substring 截取；Contains / StartsWith / EndsWith / IndexOf / LastIndexOf。 |
| `提取与拆分Lab` | 提取与拆分 | Split 按字面分隔符拆分、正则.分割 按模式拆分；Substring / Remove / Insert / Replace。 |
| `整理与对齐Lab` | 修改整理与填充对齐 | Trim / TrimStart / TrimEnd、ToUpper / ToLower、PadLeft / PadRight、Normalize。 |
| `插值与格式化Lab` | 字符串插值与格式化（重点） | $"" 插值、ToString("F2") 数字格式、时间格式、文本.格式化、{{ }} 转义。 |
| `拼接与比较Lab` | 拼接与规范比较 | + 拼接、文本.拼接 / 文本.连接、== / Equals / CompareTo / 文本.比较、判空。 |
| `编码与空值Lab` | 编码转换、空值与解析 | 编码.UTF8.取字节/取文本/取字节数、?? 空合并、@ 逐字 / 三引号原始 / $@ 组合、Parse vs TryParse。 |

## 本轮补齐与修复

- 新增字符串实例方法：`LastIndexOf`、`Split`、`PadLeft`、`PadRight`、`Insert`、`Remove`、`CompareTo`、`Equals`、`Normalize`、`ToUpperInvariant`、`ToLowerInvariant`、`ToCharArray`，均带中文别名与参数个数校验。
- 新增静态入口：`文本.判空` / `判空白` / `格式化` / `拼接` / `连接` / `比较` / `相等`，以及 `文本.空文本`。
- 新增编码入口：`编码.UTF8.取字节` / `取文本` / `取字节数`（另支持 Unicode / ASCII / UTF32 / Latin1 / BigEndianUnicode）。
- `ToString()` 从「强制 0 参数」放开到「最多 1 个格式字符串参数」。
- 词法层新增 `$""` 插值、`@""` 逐字、`"""..."""` 原始、`$@""` 组合，以及 `??` 空合并运算符。
- 修复：规范声明 `字符串` 是 `string` 别名，但转译器只收集 `文本`/`string`，导致 `字符串` 变量的 `Trim()` / `Length` 报 `EPL3001`。
- 修复：数组/集合/字符串变量的 `Length` / `LongLength` / `Count` 不再被误判为窗体控件属性。

## 关键知识点

- 重点一：$"" 用于插入变量，洞里可以写任意 EPL 表达式（含 ToString("F2")）。
- 重点二：ToString() 用于控制时间和数字格式，本轮把转译器从「强制 0 参数」放开到「最多 1 个格式串」。
- 重点三：TryParse() 比 Parse() 更安全，失败不抛异常且结果变量被设为默认值，处理用户输入优先用它。
- 本轮修掉一个真实不一致：规范声明 字符串 是 string 别名，但转译器只认 文本/string，导致 字符串 变量的 Trim()/Length 报 EPL3001。
- 同一批修复：数组/集合/字符串变量的 Length、LongLength、Count 不再被误判成窗体控件属性。
- EPL 的插值转译为等价的 string.Concat 拼接，语义与 C# 插值一致，但生成代码不直接写出 $ 前缀。
- 原始字符串按 C# 逐字字符串语义生成（不解释转义、双引号写两遍），不实现 C# 原始字符串的缩进裁剪规则。
- 强类型 文本 变量初始化器会保证非 null（Convert.ToString(...) ?? string.Empty），所以 ?? 要配合 文本? / 变量 使用。

## 边界

- 全部离线运行：不访问公网、不连接设备、不写用户目录。
- `Trim` 系只去空白字符，**不能**直接按指定字符去前缀/后缀；请用 `Substring` / `Remove` / `Replace`。
- EPL 插值转译为等价的 `string.Concat` 拼接，语义一致但生成代码不直接写出 `$` 前缀；原始字符串按 C# 逐字字符串语义生成，不实现缩进裁剪。
- 强类型 `文本` 变量初始化器保证非 null，`??` 需配合 `文本?` / `变量` / 可空返回值才有意义。
- `Split` 用字面分隔符、`正则.分割` 用模式；复杂嵌套结构（带引号的 CSV 字段）请写专门解析器。
- 仍不支持：LINQ / Lambda / 泛型定义 / `async-await` / 多维数组 / 自定义构造函数 / 运算符重载 —— 这些属于 `docs/语言规范.md` 第 7 节边界，应切到 C# 路径。

## 自动验证

`EplStringCapabilityTests` 断言新语法的转译结果、参数校验错误与案例清单；`verification-temp/verify_epl_strings.py` 用真实编译宿主构建工作台与控制台课程，要求 `Ok=true`、0 错误 0 警告，并实跑控制台 `--all` 自测。
