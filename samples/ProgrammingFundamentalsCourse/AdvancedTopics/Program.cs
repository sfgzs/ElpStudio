using System.Text;
using AdvancedTopics;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var scores = new List<int> { 58, 76, 91, 84, 49 };
string[] passed = AdvancedTopicRules.FormatPassingScores(scores);

Console.WriteLine("LINQ 筛选结果：");
foreach (string result in passed)
    Console.WriteLine(result);

Console.WriteLine($"泛型方法返回：{AdvancedTopicRules.Echo("EPL → C#")}");

Animal[] workers = { new Inspector("小周"), new Technician("小吴") };
foreach (string description in AdvancedTopicRules.DescribeWorkers(workers))
    Console.WriteLine(description);

using (var cancellationDemo = new CancellationTokenSource(TimeSpan.FromMilliseconds(50)))
{
    try
    {
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationDemo.Token);
    }
    catch (OperationCanceledException) when (cancellationDemo.IsCancellationRequested)
    {
        Console.WriteLine("[通过] 取消令牌可中止等待，OperationCanceledException 已按预期处理。");
    }
}

using var cancellation = new CancellationTokenSource();
ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};
Console.CancelKeyPress += cancelHandler;
try
{
    int lineCount = await AdvancedTopicRules.RoundTripTempFileAsync(
        string.Join(Environment.NewLine, passed), cancellation.Token);
    Console.WriteLine($"异步文件读回 {lineCount} 行。");
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    Console.WriteLine("文件练习已取消；临时文件将在清理阶段处理。");
}
catch (IOException exception)
{
    Console.Error.WriteLine($"文件练习失败：{exception.Message}");
}
finally
{
    Console.CancelKeyPress -= cancelHandler;
}
