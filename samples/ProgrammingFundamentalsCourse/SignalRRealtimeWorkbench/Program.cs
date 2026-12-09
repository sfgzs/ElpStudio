#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using SignalRRealtimeWorkbench;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 实时推送：Channel 广播回环（对应 SignalR 概念）");
if (Array.Exists(args, a => a == "--all")) { await RunAllAsync(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 单订阅者广播");
    Console.WriteLine("2 多订阅者扇出");
    Console.WriteLine("3 停止 Hub 与概念对照");
    Console.WriteLine("0 运行全部");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": await Lesson1Async(); break;
        case "2": await Lesson2Async(); break;
        case "3": Lesson3(); break;
        case "0": await RunAllAsync(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static async Task RunAllAsync()
{
    await Lesson1Async();
    await Lesson2Async();
    Lesson3();
}

static async Task Lesson1Async()
{
    var hub = new RealtimeHub();
    var reader = hub.Subscribe();
    string message = RealtimeRules.Format("设备A", 23.5, new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc));
    hub.Publish(message);
    hub.Stop();
    string received = "";
    await foreach (string item in reader.ReadAllAsync()) { received = item; break; }
    Console.WriteLine("发布：" + message);
    Console.WriteLine("收到：" + received);
    Console.WriteLine(received == message ? "[通过] 单订阅者广播" : "[失败] 单订阅者广播");
}

static async Task Lesson2Async()
{
    var hub = new RealtimeHub();
    var readers = new List<System.Threading.Channels.ChannelReader<string>> { hub.Subscribe(), hub.Subscribe(), hub.Subscribe() };
    hub.Publish("P-101 | 24.0 | 08:00:01");
    hub.Stop();
    int total = 0;
    foreach (var reader in readers) { await foreach (string _ in reader.ReadAllAsync()) total++; }
    Console.WriteLine("3 个订阅者共收到 " + total + " 条");
    Console.WriteLine(hub.SubscriberCount == 3 && total == 3 ? "[通过] 广播扇出" : "[失败] 广播扇出");
}

static void Lesson3()
{
    var hub = new RealtimeHub();
    hub.Subscribe();
    hub.Stop();
    try { hub.Subscribe(); Console.WriteLine("[失败] 停止后仍可订阅"); }
    catch (InvalidOperationException) { Console.WriteLine("[通过] 停止后拒绝新订阅"); }
    Console.WriteLine(RealtimeRules.DescribeMapping());
    Console.WriteLine(RealtimeRules.DescribeDifference());
}
