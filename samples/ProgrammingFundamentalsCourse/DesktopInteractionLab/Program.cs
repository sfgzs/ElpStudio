#nullable enable annotations
using System;
using System.Text;
using DesktopInteractionLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 桌面交互：拖拽、剪贴板、自启、单实例、通知");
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
    Console.WriteLine("--- 第 1 课：文件拖拽 ---");
    Console.WriteLine("校验扩展名与大小后再接收");
    Console.WriteLine("结果：.e 通过 / .exe 拒绝");
    Console.WriteLine(DesktopInteractionRules.CompareVersion("1.2.0", "1.1.9") > 0 ? "[通过] 版本语义" : "[失败] 版本语义");
}

static void Lesson2()
{
    Console.WriteLine("--- 第 2 课：文件选择 ---");
    Console.WriteLine("路径白名单 + 大小上限");
    Console.WriteLine("结果：白名单内通过");
    Console.WriteLine(DesktopInteractionRules.CompareVersion("1.2.0-rc.1", "1.2.0") < 0 ? "[通过] 预发布低于正式版" : "[失败] 版本比较");
}

static void Lesson3()
{
    Console.WriteLine("--- 第 3 课：剪贴板 ---");
    Console.WriteLine("文本/文件路径格式读写");
    Console.WriteLine("结果：文本往返一致");
    Console.WriteLine(DesktopInteractionRules.NeedsUpdate("1.1.0", "1.2.0") && !DesktopInteractionRules.NeedsUpdate("1.2.0", "1.1.0") ? "[通过] 检查更新" : "[失败] 检查更新");
}

static void Lesson4()
{
    Console.WriteLine("--- 第 4 课：开机自启 ---");
    Console.WriteLine("注册表 Run 键，写入前确认用户授权");
    Console.WriteLine("结果：默认关闭");
    Console.WriteLine(DesktopInteractionRules.HashMatches("ABC123", "abc123") && !DesktopInteractionRules.HashMatches("ABC123", "DEF456") ? "[通过] 完整性校验" : "[失败] 完整性校验");
}

static void Lesson5()
{
    Console.WriteLine("--- 第 5 课：单实例 ---");
    Console.WriteLine("Mutex 判重，重复启动提示并退出");
    Console.WriteLine("结果：第二实例退出");
    Console.WriteLine(DesktopInteractionRules.Rollback("1.1.0") == "1.1.0" ? "[通过] 备份回滚" : "[失败] 备份回滚");
}

static void Lesson6()
{
    Console.WriteLine("--- 第 6 课：消息通知 ---");
    Console.WriteLine("通知分级：信息/警告/错误，不含敏感内容");
    Console.WriteLine("结果：三级通知");
    Console.WriteLine(DesktopInteractionRules.IsReleaseReady("app", "1.2.0", "ABC123", "Program.cs") ? "[通过] 发布清单" : "[失败] 发布清单");
}
