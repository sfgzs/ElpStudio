引用 main;
引用 MainForm;
引用 数值与数学Lab;
引用 转换与格式化Lab;
引用 数组工具Lab;
引用 列表操作Lab;
引用 字典与集合Lab;
引用 队列与边界Lab;
引用 格式化进阶Lab;

子程序 总初始化() {
    设置控件文本("总清单", "1）数学函数：Math.Round/Floor/Ceiling/Abs/Sqrt/Pow → 数学.四舍五入/向下取整/…  [本轮新增]\n2）数学常量：Math.PI / Math.E → 数学.圆周率 / 数学.自然常数  [本轮新增]\n3）数值转换：Convert.ToInt32/ToDouble/ToString → 转换.转整数/转小数/转文本  [本轮新增]\n4）安全解析：int.TryParse → 整数.TryParse(文本, 结果变量)  [已支持]\n5）数组工具：Array.Sort/Reverse/IndexOf → 数组.排序/反转/查找位置/存在/清空  [本轮新增]\n6）列表：List<T>.Add/Remove/Sort → 列表<>.添加/移除/排序/数量  [本轮新增中文别名]\n7）字典：Dictionary<K,V> → 字典<>.判断键存在/[文本键]  [本轮修复索引]\n8）不重复集合：HashSet<T> → 集合<>  [本轮纳入集合识别]\n9）队列 / 堆栈：Queue<T> / Stack<T> → 队列<> / 堆栈<>  [本轮新增类型]\n10）格式化：ToString(\"F2\") → 值.ToString(\"F2\")  [已支持]\n11）LINQ / 泛型定义 / async：Where/Select、where T、async-await → EPL 不支持  [走 C# 路径]\n12）.NET 生态：EF Core / ASP.NET / JWT / Docker / Git → 非语言能力  [走 C# 路径]");
    设置控件文本("总状态", "已加载 7 个子窗口、12 项能力对照；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "数值与数学Lab"; 数值与数学Lab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "转换与格式化Lab"; 转换与格式化Lab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "数组工具Lab"; 数组工具Lab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "列表操作Lab"; 列表操作Lab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "字典与集合Lab"; 字典与集合Lab.窗口打开; }
子程序 总打开六() { 总当前子窗 = "队列与边界Lab"; 队列与边界Lab.窗口打开; }

子程序 总打开七() { 总当前子窗 = "格式化进阶Lab"; 格式化进阶Lab.窗口打开; }
