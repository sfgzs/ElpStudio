#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AsyncPitfallsLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 异步进阶：ConfigureAwait / 流式异步 / 超时");
if (Array.Exists(args, a => a == "--all")) { await RunAllAsync(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 ConfigureAwait 与取消");
    Console.WriteLine("2 IAsyncEnumerable 流式消费");
    Console.WriteLine("3 ValueTask 与超时组合");
    Console.WriteLine("4 两个常见陷阱（死锁 / async void）");
    Console.WriteLine("0 运行全部");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": await Lesson1Async(); break;
        case "2": await Lesson2Async(); break;
        case "3": await Lesson3Async(); break;
        case "4": Lesson4(); break;
        case "0": await RunAllAsync(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static async Task RunAllAsync()
{
    await Lesson1Async();
    await Lesson2Async();
    await Lesson3Async();
    Lesson4();
}

static async Task Lesson1Async()
{
    using var cts = new CancellationTokenSource();
    string result = await AsyncRules.LoadAsync(5, cts.Token);
    Console.WriteLine("LoadAsync(5) -> " + result);
    cts.Cancel();
    try { await AsyncRules.LoadAsync(50, cts.Token); Console.WriteLine("[失败] 取消未生效"); }
    catch (OperationCanceledException) { Console.WriteLine("[通过] 取消令牌生效，抛 OperationCanceledException"); }
}

static async Task Lesson2Async()
{
    var items = new List<int>();
    await foreach (int value in AsyncRules.StreamAsync(4)) items.Add(value);
    Console.WriteLine("StreamAsync(4) -> " + string.Join(", ", items));
    Console.WriteLine(string.Join(",", items) == "0,1,4,9" ? "[通过] 流式异步" : "[失败] 流式异步");
}

static async Task Lesson3Async()
{
    int doubled = await AsyncRules.ComputeAsync(21);
    string fast = await AsyncRules.WithTimeoutAsync(Task.FromResult("立即完成"), 1000);
    string slow = await AsyncRules.WithTimeoutAsync(new TaskCompletionSource<string>().Task, 20);
    Console.WriteLine($"ComputeAsync(21) = {doubled}；立即任务 = {fast}；空任务 = {slow}");
    Console.WriteLine(doubled == 42 && fast == "立即完成" && slow.StartsWith("超时") ? "[通过] ValueTask 与超时" : "[失败] ValueTask 与超时");
}

static void Lesson4()
{
    Console.WriteLine(AsyncRules.DescribeDeadlock());
    Console.WriteLine(AsyncRules.DescribeAsyncVoid());
    Console.WriteLine("[说明] 本案例不故意制造死锁，避免阻塞课堂进程；理解原理即可。");
}
