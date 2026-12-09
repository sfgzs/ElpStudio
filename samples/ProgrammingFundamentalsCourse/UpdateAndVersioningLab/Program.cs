#nullable enable annotations
using System;
using System.Text;
using UpdateAndVersioningLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 程序更新与版本管理：检查、校验、下载、回滚");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
Console.WriteLine("输入课程序号 1-6，0 运行全部，q 退出。");
while (true)
{
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line?.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "5": Lesson5(); break;
        case "6": Lesson6(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课号。"); break;
    }
}

static void RunAll() { Lesson1(); Lesson2(); Lesson3(); Lesson4(); Lesson5(); Lesson6(); }

static void Lesson1()
{
    Console.WriteLine("--- 第 1 课：版本语义 ---");
    Console.WriteLine("主版本.次版本.修订号与预发布 -beta/-rc 的优先级");
    Console.WriteLine("结果：1.2.0 > 1.1.9");
    Console.WriteLine(UpdateRules.CompareVersion("1.2.0", "1.1.9") > 0 ? "[通过] 版本语义" : "[失败] 版本语义");
}

static void Lesson2()
{
    Console.WriteLine("--- 第 2 课：版本比较 ---");
    Console.WriteLine("Compare 返回负数/0/正数，预发布低于正式版");
    Console.WriteLine("结果：1.2.0-rc.1 < 1.2.0");
    Console.WriteLine(UpdateRules.CompareVersion("1.2.0-rc.1", "1.2.0") < 0 ? "[通过] 预发布低于正式版" : "[失败] 版本比较");
}

static void Lesson3()
{
    Console.WriteLine("--- 第 3 课：检查更新 ---");
    Console.WriteLine("当前版本与远端清单比较，只有更新版才触发");
    Console.WriteLine("结果：发现 1.2.0 可更新");
    Console.WriteLine(UpdateRules.NeedsUpdate("1.1.0", "1.2.0") && !UpdateRules.NeedsUpdate("1.2.0", "1.1.0") ? "[通过] 检查更新" : "[失败] 检查更新");
}

static void Lesson4()
{
    Console.WriteLine("--- 第 4 课：完整性校验 ---");
    Console.WriteLine("下载包用 SHA256 校验，不匹配拒绝安装");
    Console.WriteLine("结果：哈希不匹配 → 拒绝");
    Console.WriteLine(UpdateRules.HashMatches("ABC123", "abc123") && !UpdateRules.HashMatches("ABC123", "DEF456") ? "[通过] 完整性校验" : "[失败] 完整性校验");
}

static void Lesson5()
{
    Console.WriteLine("--- 第 5 课：备份与回滚 ---");
    Console.WriteLine("覆盖前备份旧版本，失败恢复");
    Console.WriteLine("结果：回滚到 1.1.0");
    Console.WriteLine(UpdateRules.Rollback("1.1.0") == "1.1.0" ? "[通过] 备份回滚" : "[失败] 备份回滚");
}

static void Lesson6()
{
    Console.WriteLine("--- 第 6 课：发布清单 ---");
    Console.WriteLine("包名/版本/哈希/入口/大小齐全才可发布");
    Console.WriteLine("结果：清单完整");
    Console.WriteLine(UpdateRules.IsReleaseReady("app", "1.2.0", "ABC123", "Program.cs") ? "[通过] 发布清单" : "[失败] 发布清单");
}
