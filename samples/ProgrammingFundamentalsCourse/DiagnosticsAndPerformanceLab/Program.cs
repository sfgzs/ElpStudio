#nullable enable annotations
using System;
using System.Text;
using DiagnosticsAndPerformanceLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 诊断与性能：结构化日志、脱敏与测量");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 结构化日志与字段");
    Console.WriteLine("2 日志脱敏");
    Console.WriteLine("3 耗时与分配测量");
    Console.WriteLine("4 测量边界");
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
    var sink = new MemoryLogSink();
    var logger = new StructuredLogger(sink);
    var now = new DateTime(2026, 1, 1, 8, 30, 0, DateTimeKind.Utc);
    logger.Info("设备 P-101 点检完成", now);
    logger.Error("写入失败：重试 1 次", now);
    foreach (LogEntry entry in sink.Entries)
        Console.WriteLine(entry.Level + " | " + entry.TimestampUtc + " | " + entry.Message);
    Console.WriteLine(sink.Entries.Count == 2 && sink.Entries[0].TimestampUtc.EndsWith("Z") ? "[通过] 结构化条目" : "[失败] 结构化条目");
}

static void Lesson2()
{
    string raw = "连接失败 password=abc123，token=Bearer-XYZ";
    string redacted = DiagnosticsRules.Redact(raw);
    Console.WriteLine("原始：" + raw);
    Console.WriteLine("脱敏：" + redacted);
    Console.WriteLine(!redacted.Contains("abc123") && !redacted.Contains("Bearer-XYZ") ? "[通过] 凭据未进入日志" : "[失败] 脱敏");
}

static void Lesson3()
{
    var result = DiagnosticsRules.Measure(() => { var list = new System.Collections.Generic.List<int>(); for (int i = 0; i < 5000; i++) list.Add(i); });
    Console.WriteLine($"5000 次追加：{result.Milliseconds:F3} ms，分配 {result.AllocatedBytes} 字节");
    Console.WriteLine(result.Milliseconds >= 0 && result.AllocatedBytes > 0 ? "[通过] 测量可观测" : "[失败] 测量");
}

static void Lesson4()
{
    Console.WriteLine(DiagnosticsRules.DescribeStructuredLogging());
    Console.WriteLine(DiagnosticsRules.DescribeMeasurement());
}
