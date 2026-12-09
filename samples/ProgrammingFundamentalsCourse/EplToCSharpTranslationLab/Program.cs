#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Text;
using EplToCSharpTranslationLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("EPL 与 C# 语法对照：逐条翻译与能力边界");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 打印全部对照表");
    Console.WriteLine("2 查询单个主题");
    Console.WriteLine("3 能力边界");
    Console.WriteLine("4 自测与练习");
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
    foreach (TranslationEntry entry in TranslationMap.Entries)
        Console.WriteLine("[" + entry.Topic + "] EPL: " + entry.Epl + "  |  C#: " + entry.CSharp);
    Console.WriteLine("共 " + TranslationMap.Count + " 项，条目完整 = " + TranslationMap.IsComplete());
}

static void Lesson2()
{
    foreach (string topic in new[] { "分支", "LINQ", "泛型", "窗口" })
    {
        TranslationEntry? entry = TranslationMap.Find(topic);
        Console.WriteLine(topic + " -> " + (entry is null ? "未找到" : entry.Note));
    }
    Console.WriteLine(TranslationMap.Find("不存在") is null ? "[通过] 未知主题返回 null" : "[失败] 查询");
}

static void Lesson3()
{
    Console.WriteLine(TranslationMap.DescribeBoundary());
    Console.WriteLine("[说明] 本表对应 ProgrammingFundamentalsCourse/README.md 的 15 项 EPL 课程路线。");
}

static void Lesson4()
{
    Console.WriteLine(TranslationMap.Count >= 15 && TranslationMap.IsComplete() ? "[通过] 对照表完整" : "[失败] 对照表");
    Console.WriteLine("[练习] 给对照表补一条「事件」或「文件」，并加断言确认 EPL 与 C# 两栏都非空。");
}
