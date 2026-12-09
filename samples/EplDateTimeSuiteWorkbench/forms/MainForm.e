引用 main;
引用 MainForm;
引用 当前时间与属性Lab;
引用 增加时间Lab;
引用 时间差与间隔Lab;
引用 格式化显示Lab;
引用 解析转换Lab;
引用 时区与偏移Lab;

子程序 总初始化() {
    设置控件文本("总清单", "1) 本机当前时间：DateTime.Now  [日期时间.当前 / 现在]\n2) UTC 时间：DateTime.UtcNow  [日期时间.UTC]\n3) 今天日期：DateTime.Today  [日期时间.今天]\n4) 年 / 月 / 日：.Year / .Month / .Day  [时刻.年 / 月 / 日]\n5) 时 / 分 / 秒：.Hour / .Minute / .Second  [时刻.时 / 分 / 秒]\n6) 星期：.DayOfWeek  [时刻.星期]\n7) 加年 / 加月：AddYears() / AddMonths()  [加年() / 加月()]\n8) 加天 / 加小时 / 加分：AddDays() / AddHours() / AddMinutes()  [加天() / 加小时() / 加分()]\n9) 计算时间差：Subtract()  [时间差() / 减()]\n10) 日期格式：ToString(\"yyyy-MM-dd\")  [ToString(\"yyyy-MM-dd\")]\n11) 时间格式：ToString(\"HH:mm:ss\")  [ToString(\"HH:mm:ss\")]\n12) 日期和时间：ToString(\"yyyy-MM-dd HH:mm:ss\")  [ToString(\"yyyy-MM-dd HH:mm:ss\")]\n13) 斜杠日期：ToString(\"yyyy/MM/dd\")  [ToString(\"yyyy/MM/dd\")]\n14) 完整月份 / 星期：ToString(\"MMMM\") / ToString(\"dddd\")  [同名格式串（随区域设置变化）]\n15) 转换为时间：DateTime.Parse()  [日期时间.Parse() / 解析()]\n16) 安全转换：DateTime.TryParse()  [日期时间.TryParse() / 安全解析()]\n17) 按指定格式解析：DateTime.TryParseExact()  [日期时间.按格式解析(文本, 格式, 结果)]\n18) 时间间隔：TimeSpan  [时间间隔 / TimeSpan]\n19) 总天 / 时 / 分：.TotalDays / .TotalHours / .TotalMinutes  [总天数 / 总小时数 / 总分钟数]\n20) 由数值创建间隔：TimeSpan.FromDays() / FromHours() / FromMinutes()  [时间间隔.由天数创建() / 由小时数创建() / 由分钟数创建()]\n21) 带时区时间：DateTimeOffset  [带时区时间 / DateTimeOffset]\n22) 转本地 / 转 UTC：ToLocalTime() / ToUniversalTime()  [转本地时间() / 转UTC时间()]\n23) 时区偏移：.Offset  [时区偏移]\n24) 静态工具：IsLeapYear / DaysInMonth / Compare  [是否闰年 / 月天数 / 比较]\n25) 边界值：MinValue / MaxValue / TimeSpan.Zero  [最小值 / 最大值 / 零]");
    设置控件文本("总状态", "已加载 6 个子窗口、25 项能力对照；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "当前时间与属性Lab"; 当前时间与属性Lab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "增加时间Lab"; 增加时间Lab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "时间差与间隔Lab"; 时间差与间隔Lab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "格式化显示Lab"; 格式化显示Lab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "解析转换Lab"; 解析转换Lab.窗口打开; }
子程序 总打开六() { 总当前子窗 = "时区与偏移Lab"; 时区与偏移Lab.窗口打开; }

