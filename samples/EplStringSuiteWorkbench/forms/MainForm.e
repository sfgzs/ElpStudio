引用 main;
引用 MainForm;
引用 取值与查找Lab;
引用 提取与拆分Lab;
引用 整理与对齐Lab;
引用 插值与格式化Lab;
引用 拼接与比较Lab;
引用 编码与空值Lab;

子程序 总初始化() {
    设置控件文本("总清单", "1) 取值：Length、[i]  [文本变量.Length / 文本变量[索引]；[i] 返回 char]\n2) 查找判断：Contains / StartsWith / EndsWith / IndexOf / LastIndexOf  [含中文别名 包含 / 开头是 / 结尾是 / 查找位置 / 查找末位置]\n3) 提取拆分：Substring / Split  [Split 按字面分隔符；多分隔符用 正则.分割]\n4) 修改整理：Replace / Trim / TrimStart / TrimEnd  [另补 Remove / Insert；Trim 系只去空白]\n5) 大小写：ToUpper / ToLower  [另补 ToUpperInvariant / ToLowerInvariant]\n6) 判断空值：IsNullOrEmpty / IsNullOrWhiteSpace  [文本.判空 / 文本.判空白；文本.空文本 取空串]\n7) 字符串插值：$\"\"  [本轮新增；{{ }} 输出花括号，洞内可写 ToString(格式)]\n8) 格式化：string.Format  [文本.格式化]\n9) 拼接：string.Concat / string.Join  [文本.拼接 / 文本.连接，另有 + 与插值]\n10) 比较：== / Equals / CompareTo  [实例方法与 文本.比较(甲, 乙, 真) 忽略大小写]\n11) 去除前缀后缀：TrimStart / TrimEnd  [EPL 只去空白；去指定字符请用 Substring / Remove / Replace]\n12) 时间格式化：ToString(\"yyyy-MM-dd HH:mm:ss\")  [日期时间 变量；本轮放开 ToString 的 1 个格式参数]\n13) 数字格式化：ToString(\"F2\")  [小数 / 整数 变量；F2/N2/P1/自定义格式均可用]\n14) 解析转换：int.Parse / int.TryParse  [整数.Parse / 整数.TryParse；TryParse 更安全]\n15) 空值处理：??  [本轮新增；配合 文本? / 变量 / 可空返回值]\n16) 多行字符串：@\"\"  [本轮新增，反斜杠不转义、可跨行]\n17) 原始字符串：\"\"\"  [本轮新增，按逐字语义生成，不解释转义]\n18) 固定格式：$@\"\"  [本轮新增，插值 + 逐字组合]\n19) 编码转换：Encoding.UTF8.GetBytes  [编码.UTF8.取字节 / 取文本 / 取字节数]\n20) 填充对齐：PadLeft / PadRight  [1 参空格填充、2 参指定字符]\n21) 规范化比较：Normalize  [Normalize(FormC/FormD/FormKC/FormKD)]");
    设置控件文本("总状态", "已加载 6 个子窗口、21 项能力对照；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "取值与查找Lab"; 取值与查找Lab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "提取与拆分Lab"; 提取与拆分Lab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "整理与对齐Lab"; 整理与对齐Lab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "插值与格式化Lab"; 插值与格式化Lab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "拼接与比较Lab"; 拼接与比较Lab.窗口打开; }
子程序 总打开六() { 总当前子窗 = "编码与空值Lab"; 编码与空值Lab.窗口打开; }

