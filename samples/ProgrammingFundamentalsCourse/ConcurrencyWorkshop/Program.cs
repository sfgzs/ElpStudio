#nullable enable annotations
using ConcurrencyWorkshop;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

Console.WriteLine("C# 并发与聚合实训（本机内存数据，无外部依赖）");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 - Task.WhenAll + 并发度限制    2 - Channel 生产者/消费者聚合");
    Console.WriteLine("3 - 多任务异常聚合              0 - 退出");
    Console.Write("请选择：");
    string? choice = Console.ReadLine();
    if (choice is null || choice == "0" || (choice.Length == 0 && Console.IsInputRedirected))
        break;

    try
    {
        switch (choice)
        {
            case "1":
            {
                LimitedRunResult result = await ConcurrencyRules.RunLimitedAsync(
                    [1, 2, 3, 4, 5, 6, 7, 8], degree: 3,
                    TimeSpan.FromMilliseconds(20), CancellationToken.None);
                Console.WriteLine($"平方结果：{string.Join(", ", result.Values)}；最大并发 {result.MaximumConcurrency}（上限 3）。");
                break;
            }
            case "2":
            {
                ChannelAggregate result = await ConcurrencyRules.AggregateViaChannelAsync(
                    producerCount: 3, itemsPerProducer: 20, consumerCount: 2, CancellationToken.None);
                Console.WriteLine($"Channel 聚合：总和 {result.Sum}，分桶 {string.Join(", ", result.Buckets.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:{pair.Value}"))}。");
                break;
            }
            case "3":
            {
                ErrorAggregate result = await ConcurrencyRules.CollectErrorsAsync(
                    [1, -2, 3, -4, 5], CancellationToken.None);
                Console.WriteLine($"成功：{string.Join(", ", result.Values)}；失败：{string.Join("；", result.Errors)}");
                break;
            }
            default:
                Console.WriteLine("请输入 0、1、2 或 3。");
                break;
        }
    }
    catch (Exception exception)
    {
        Console.WriteLine($"[失败] {exception.Message}");
    }
}
