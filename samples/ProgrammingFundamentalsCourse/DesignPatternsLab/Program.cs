#nullable enable annotations
using System;
using System.Text;
using DesignPatternsLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 设计模式入门：策略、工厂、仓储与装饰器");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 策略 + 工厂");
    Console.WriteLine("2 仓储接口与内存实现");
    Console.WriteLine("3 装饰器叠加日志");
    Console.WriteLine("4 SOLID 与练习");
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
    Console.WriteLine("regular 100 -> " + PatternRules.Quote("regular", 100m));
    Console.WriteLine("vip 100 -> " + PatternRules.Quote("vip", 100m));
    try { PatternRules.Quote("unknown", 100m); Console.WriteLine("[失败] 未拒绝未知类型"); }
    catch (ArgumentException) { Console.WriteLine("[通过] 工厂拒绝未知类型"); }
    Console.WriteLine(PatternRules.Quote("vip", 100m) == 90m ? "[通过] 策略可替换" : "[失败] 策略可替换");
}

static void Lesson2()
{
    IWorkOrderRepository repository = new InMemoryWorkOrderRepository();
    repository.Add(new WorkOrder("P-101", "更换轴承"));
    repository.Add(new WorkOrder("P-102", "校准传感器", "已完成"));
    Console.WriteLine("待处理工单数：" + PatternRules.PendingOrders(repository).Count);
    Console.WriteLine(PatternRules.PendingOrders(repository).Count == 1 ? "[通过] 依赖接口而非具体实现" : "[失败] 仓储");
}

static void Lesson3()
{
    var inner = new InMemoryWorkOrderRepository();
    var logged = new LoggingRepository(inner);
    logged.Add(new WorkOrder("P-103", "清理滤网"));
    logged.FindByStatus("待处理");
    Console.WriteLine("调用日志：" + string.Join(" | ", logged.Calls));
    Console.WriteLine(logged.Calls.Count == 2 && inner.FindByStatus("待处理").Count == 1 ? "[通过] 装饰器不改变原行为" : "[失败] 装饰器");
}

static void Lesson4()
{
    Console.WriteLine("[说明] S：仓储只管持久化，策略只管折扣；O：新增客户类型只需加策略；L：两个策略可互相替换；I：接口只有必要方法；D：业务依赖接口，实现可注入。");
    Console.WriteLine("[练习] 新增 member 策略（95 折）并为 PatternRules.Quote 补一条 Theory 用例。");
}
