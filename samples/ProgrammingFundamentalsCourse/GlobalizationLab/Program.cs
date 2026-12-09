#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Text;
using GlobalizationLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 区域文化与 UTC：数字、日期和排序");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 数字格式对照");
    Console.WriteLine("2 日期与固定偏移换算");
    Console.WriteLine("3 区域排序");
    Console.WriteLine("4 原则与边界");
    Console.WriteLine("0 运行全部");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static void RunAll()
{
    Lesson1();
    Lesson2();
    Lesson3();
    Lesson4();
}

static void Lesson1()
{
    decimal amount = 1234.5m;
    foreach (string culture in new[] { "zh-CN", "en-US", "de-DE", "" })
        Console.WriteLine((culture == "" ? "Invariant" : culture) + " -> " + GlobalizationRules.FormatNumber(amount, culture));
    Console.WriteLine(GlobalizationRules.FormatNumber(amount, "de-DE") == "1.234,50" ? "[通过] 德式分隔符" : "[失败] 数字格式");
}

static void Lesson2()
{
    var utc = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    Console.WriteLine("en-US 短日期：" + GlobalizationRules.FormatDate(utc, "en-US"));
    Console.WriteLine("zh-CN 短日期：" + GlobalizationRules.FormatDate(utc, "zh-CN"));
    Console.WriteLine("东八区显示：" + GlobalizationRules.FormatOffset(utc, 8));
    Console.WriteLine(GlobalizationRules.FormatOffset(utc, 8).Contains("16:00") ? "[通过] 偏移换算" : "[失败] 偏移换算");
}

static void Lesson3()
{
    var words = new[] { "Äpfel", "Apfel", "Zebra", "苹果", "Banana" };
    Console.WriteLine("de-DE 排序：" + string.Join(", ", GlobalizationRules.Sort(words, "de-DE")));
    Console.WriteLine("Invariant 排序：" + string.Join(", ", GlobalizationRules.Sort(words, "")));
    Console.WriteLine(GlobalizationRules.Sort(words, "de-DE").Count == 5 ? "[通过] 区域排序" : "[失败] 区域排序");
}

static void Lesson4()
{
    Console.WriteLine(GlobalizationRules.DescribeInvariant());
    Console.WriteLine(GlobalizationRules.DescribeUtc());
    Console.WriteLine("[说明] 本例只用固定偏移，不调用 TimeZoneInfo.FindSystemTimeZoneById，避免 Windows / Linux 时区 ID 差异。");
}
