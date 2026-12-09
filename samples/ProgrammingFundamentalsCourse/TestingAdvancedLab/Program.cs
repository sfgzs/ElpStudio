#nullable enable annotations
using System;
using System.Text;
using TestingAdvancedLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 测试进阶：替身、依赖注入与集成断言");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 用 Fake 与固定时钟隔离依赖");
    Console.WriteLine("2 注入失败路径");
    Console.WriteLine("3 替身分类与覆盖率");
    Console.WriteLine("4 测试分层");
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
    var store = new FakeWorkOrderStore();
    var clock = new FixedClock(new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc));
    var service = new WorkOrderService(store, clock);
    string first = service.Register("P-101");
    string duplicate = service.Register("P-101");
    Console.WriteLine(first);
    Console.WriteLine(duplicate);
    Console.WriteLine(first.StartsWith("已登记") && duplicate.StartsWith("重复") && store.SaveCalls == 1 ? "[通过] Fake 隔离 + 重复保护" : "[失败] Fake 隔离");
}

static void Lesson2()
{
    var failing = new FakeWorkOrderStore { FailOnSave = true };
    var service = new WorkOrderService(failing, new FixedClock(DateTime.UtcNow));
    try { service.Register("P-102"); Console.WriteLine("[失败] 未传播存储异常"); }
    catch (InvalidOperationException e) { Console.WriteLine("[通过] 存储故障可读传播：" + e.Message); }
    Console.WriteLine(failing.Items.Count == 0 ? "[通过] 失败不留下部分数据" : "[失败] 失败留下数据");
}

static void Lesson3()
{
    Console.WriteLine(TestingRules.DescribeDoubles());
    Console.WriteLine(TestingRules.DescribeCoverage());
}

static void Lesson4()
{
    Console.WriteLine(TestingRules.IntegrationBoundary());
    Console.WriteLine("[练习] 为 WorkOrderService.Register 补空输入、纯空格、重复、存储故障四类 Theory 用例，再用临时 SQLite 写一条集成断言。");
}
