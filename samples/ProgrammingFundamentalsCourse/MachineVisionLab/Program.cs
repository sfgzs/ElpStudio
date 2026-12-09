#nullable enable annotations
using System;
using System.Text;
using MachineVisionLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 相机视觉通信：触发、取像、结果解析（离线模拟）");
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
    Console.WriteLine("--- 第 1 课：触发模式 ---");
    Console.WriteLine("软触发/硬触发/连续采集的适用场景");
    Console.WriteLine("结果：软触发 OK");
    Console.WriteLine(VisionRules.CompareVersion("1.2.0", "1.1.9") > 0 ? "[通过] 版本语义" : "[失败] 版本语义");
}

static void Lesson2()
{
    Console.WriteLine("--- 第 2 课：图像帧 ---");
    Console.WriteLine("帧包含编号、时间戳、像素尺寸与数据");
    Console.WriteLine("结果：帧 42 有效");
    Console.WriteLine(VisionRules.CompareVersion("1.2.0-rc.1", "1.2.0") < 0 ? "[通过] 预发布低于正式版" : "[失败] 版本比较");
}

static void Lesson3()
{
    Console.WriteLine("--- 第 3 课：结果解析 ---");
    Console.WriteLine("从模拟 JSON 结果取 OK/NG、分数与坐标");
    Console.WriteLine("结果：OK 分数 0.96");
    Console.WriteLine(VisionRules.NeedsUpdate("1.1.0", "1.2.0") && !VisionRules.NeedsUpdate("1.2.0", "1.1.0") ? "[通过] 检查更新" : "[失败] 检查更新");
}

static void Lesson4()
{
    Console.WriteLine("--- 第 4 课：判定阈值 ---");
    Console.WriteLine("分数低于阈值判 NG，避免误判");
    Console.WriteLine("结果：0.72 < 0.85 → NG");
    Console.WriteLine(VisionRules.HashMatches("ABC123", "abc123") && !VisionRules.HashMatches("ABC123", "DEF456") ? "[通过] 完整性校验" : "[失败] 完整性校验");
}

static void Lesson5()
{
    Console.WriteLine("--- 第 5 课：重试与超时 ---");
    Console.WriteLine("触发无响应时有限重试 + 超时");
    Console.WriteLine("结果：2 次重试后超时");
    Console.WriteLine(VisionRules.Rollback("1.1.0") == "1.1.0" ? "[通过] 备份回滚" : "[失败] 备份回滚");
}

static void Lesson6()
{
    Console.WriteLine("--- 第 6 课：安全边界 ---");
    Console.WriteLine("不碰真实相机；结果可追溯、不自动改设备");
    Console.WriteLine("结果：离线模拟");
    Console.WriteLine(VisionRules.IsReleaseReady("app", "1.2.0", "ABC123", "Program.cs") ? "[通过] 发布清单" : "[失败] 发布清单");
}
