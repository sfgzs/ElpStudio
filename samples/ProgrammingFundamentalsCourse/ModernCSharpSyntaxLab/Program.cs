#nullable enable annotations
using System;
using System.Text;
using System.Collections.Generic;
using ModernCSharpSyntaxLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 现代语法：record / 模式匹配 / 迭代器 / Span");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 record 与 init");
    Console.WriteLine("2 switch 表达式与模式匹配");
    Console.WriteLine("3 yield 迭代器");
    Console.WriteLine("4 可空类型与 Span");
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
    var a = new DeviceReading("P-101", 23.5) { Tag = "点检" };
    var b = new DeviceReading("P-101", 23.5) { Tag = "点检" };
    Console.WriteLine($"a = {a}");
    Console.WriteLine($"a == b（值相等）= {ModernSyntaxRules.IsRecordValueEqual(a, b)}，ReferenceEquals = {ReferenceEquals(a, b)}");
    Console.WriteLine(ModernSyntaxRules.IsRecordValueEqual(a, b) && !ReferenceEquals(a, b) ? "[通过] record 值相等" : "[失败] record 值相等");
}

static void Lesson2()
{
    Console.WriteLine($"Classify(23.5) = {ModernSyntaxRules.Classify(23.5)}");
    Console.WriteLine($"Classify(35) = {ModernSyntaxRules.Classify(35)}");
    Console.WriteLine($"Describe(null) = {ModernSyntaxRules.Describe(null)}");
    Console.WriteLine("Describe(阀门) = " + ModernSyntaxRules.Describe("阀门"));
    Console.WriteLine($"Describe(7) = {ModernSyntaxRules.Describe(7)}");
    Console.WriteLine(ModernSyntaxRules.Classify(23.5) == "正常" && ModernSyntaxRules.Describe(null) == "空引用" ? "[通过] 模式匹配" : "[失败] 模式匹配");
}

static void Lesson3()
{
    IEnumerable<int> squares = ModernSyntaxRules.Iterate(5);
    Console.WriteLine("调用 Iterate(5) 时未执行任何循环；枚举后：" + string.Join(", ", squares));
    Console.WriteLine(string.Join(",", squares) == "0,1,4,9,16" ? "[通过] 延迟迭代" : "[失败] 延迟迭代");
}

static void Lesson4()
{
    int? parsed = ModernSyntaxRules.ParseNullable("42");
    int? missing = ModernSyntaxRules.ParseNullable("abc");
    int sum = ModernSyntaxRules.SumSpan(new[] { 1, 2, 3, 4 });
    Console.WriteLine($"ParseNullable(42) = {parsed}，ParseNullable(abc) = {(missing.HasValue ? missing.ToString() : "null")}");
    Console.WriteLine($"SumSpan(1..4) = {sum}");
    Console.WriteLine(parsed == 42 && !missing.HasValue && sum == 10 ? "[通过] 可空与 Span" : "[失败] 可空与 Span");
}
