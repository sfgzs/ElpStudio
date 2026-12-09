#nullable enable annotations
using System;
using System.Text;
using DelegatesAndEventsLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 委托、Lambda 与事件");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 委托与 Lambda");
    Console.WriteLine("2 多播委托陷阱");
    Console.WriteLine("3 自定义事件与订阅退订");
    Console.WriteLine("4 WPF 路由事件与 Handled 陷阱");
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
    Func<int, int> 平方 = x => x * x;
    Console.WriteLine($"Apply(7, 平方) = {DelegateRules.Apply(7, 平方)}");
    int chained = DelegateRules.InvokeAll(2, x => x + 3, x => x * 4);
    Console.WriteLine($"链式调用 = {chained}（先 +3 再 ×4，应为 20）");
    Console.WriteLine(chained == 20 && DelegateRules.Apply(7, 平方) == 49 ? "[通过] 委托与链式调用" : "[失败] 委托与链式调用");
}

static void Lesson2()
{
    int last = DelegateRules.ComposeLastResult(5, x => x + 1, x => x * 10);
    Console.WriteLine($"ComposeLastResult = {last}（5×10=50，+1 的返回值被丢弃）");
    var log = DelegateRules.RunActions(("A", () => { }), ("B", () => { }));
    Console.WriteLine("Action 多播日志：" + string.Join(", ", log));
    Console.WriteLine(last == 50 && log.Count == 2 ? "[通过] Func 只返回末值 / Action 全执行" : "[失败] 多播行为");
}

static void Lesson3()
{
    var source = new SignalSource();
    var log = new System.Collections.Generic.List<string>();
    Action<string> handler = m => log.Add("收到：" + m);
    source.Signal += handler;
    source.Raise("P-101");
    Console.WriteLine($"订阅者 = {source.SubscriberCount}，日志 = {string.Join(", ", log)}");
    source.Signal -= handler;
    source.Raise("P-102");
    Console.WriteLine($"退订后订阅者 = {source.SubscriberCount}，日志条数 = {log.Count}");
    Console.WriteLine(log.Count == 1 && source.SubscriberCount == 0 ? "[通过] 订阅 / 退订" : "[失败] 订阅 / 退订");
}

static void Lesson4()
{
    Console.WriteLine(DelegateRules.DescribeRoutedEvent(true));
    Console.WriteLine(DelegateRules.DescribeRoutedEvent(false));
    Console.WriteLine("[说明] EplStudio 设计器旧版把 Button 绑到 MouseLeftButtonUp，ButtonBase 类处理器将其标记为 Handled，实例处理器收不到，程序能启动但点击无反应；Button 必须绑 Click。");
}
