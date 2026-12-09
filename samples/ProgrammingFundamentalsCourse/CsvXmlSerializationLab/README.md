# C# 序列化：CSV、XML 与 UTF-8 BOM

`CSharpBasics` 第 13 课与 `NuGetPackageDemo` 讲了 `System.Text.Json`，但仓库里 `CsvDataGridDemo`、`FileDeskTutorial` 等 EPL 案例的数据格式没有对应的 C# 专题。本案例补齐 CSV / XML / 编码三块。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。全部在内存中做字符串与字节数组往返，**不写文件**。

| 课 | 内容 |
|---|---|
| 1 | CSV 转义（逗号、双引号）与 `ToCsv` / `FromCsv` 往返 |
| 2 | `XDocument` 构造 XML，避免字符串拼接 |
| 3 | UTF-8 BOM 的识别、跳过与 `UTF8Encoding(false)` |
| 4 | 解析器边界与流式读取说明 |

## 教学要点

- **CSV 不是 `Split(',')`**：字段里可能有逗号或引号，`Escape` 负责包裹与引号翻倍，`ParseLine` 是带状态的行解析器。这也是 `CsvDataGridDemo` 里容易出错的地方。
- **XML 用 DOM 构造**：`XElement` 自动处理转义，比拼字符串安全；`FromXml` 只读 `WorkOrder` 节点并给缺失字段回退空串。
- **BOM 要显式处理**：`DecodeUtf8` 跳过前 3 字节；写出用 `new UTF8Encoding(false)`，避免跨工具交换时首字段多出不可见字符。本课程所有控制台入口都显式设置 UTF-8 输出，正是同一条原则。

## 边界

CSV 解析器不支持字段内换行、不支持注释与非逗号分隔符；XML 不处理命名空间、DTD 或架构验证；没有流式大文件读写、没有 `System.Text.Json` / `Newtonsoft.Json` 对照（那是 `NuGetPackageDemo`）。
