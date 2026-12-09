using System.Collections.Concurrent;
using System.Threading.Channels;

namespace ConcurrencyWorkshop;

public sealed record LimitedRunResult(IReadOnlyList<int> Values, int MaximumConcurrency);

public sealed record ChannelAggregate(long Sum, IReadOnlyDictionary<int, int> Buckets);

public sealed record ErrorAggregate(IReadOnlyList<int> Values, IReadOnlyList<string> Errors);

/// <summary>并发行为集中在纯规则里，便于不依赖控制台做确定性测试。</summary>
public static class ConcurrencyRules
{
    public static async Task<LimitedRunResult> RunLimitedAsync(
        IReadOnlyList<int> values,
        int degree,
        TimeSpan workDelay,
        CancellationToken cancellationToken)
    {
        if (degree < 1) throw new ArgumentOutOfRangeException(nameof(degree));

        using var gate = new SemaphoreSlim(degree, degree);
        int active = 0;
        int maximum = 0;

        Task<int>[] tasks = values.Select(async value =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                int current = Interlocked.Increment(ref active);
                int observed;
                do
                {
                    observed = Volatile.Read(ref maximum);
                }
                while (current > observed && Interlocked.CompareExchange(ref maximum, current, observed) != observed);

                try
                {
                    await Task.Delay(workDelay, cancellationToken);
                    return value * value;
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            }
            finally
            {
                gate.Release();
            }
        }).ToArray();

        int[] results = await Task.WhenAll(tasks);
        return new LimitedRunResult(results, maximum);
    }

    public static async Task<ChannelAggregate> AggregateViaChannelAsync(
        int producerCount,
        int itemsPerProducer,
        int consumerCount,
        CancellationToken cancellationToken)
    {
        if (producerCount < 1 || itemsPerProducer < 1 || consumerCount < 1)
            throw new ArgumentOutOfRangeException("counts", "生产者、条目数和消费者都必须大于零。");

        Channel<int> channel = Channel.CreateBounded<int>(new BoundedChannelOptions(64)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
        var buckets = new ConcurrentDictionary<int, int>();
        long sum = 0;
        object sumGate = new();

        Task[] consumers = Enumerable.Range(0, consumerCount).Select(async _ =>
        {
            await foreach (int value in channel.Reader.ReadAllAsync(cancellationToken))
            {
                lock (sumGate) sum += value;
                buckets.AddOrUpdate(value % 3, 1, (_, count) => count + 1);
            }
        }).ToArray();

        Task[] producers = Enumerable.Range(0, producerCount).Select(async producer =>
        {
            for (int index = 1; index <= itemsPerProducer; index++)
                await channel.Writer.WriteAsync(producer * 100 + index, cancellationToken);
        }).ToArray();

        await Task.WhenAll(producers);
        channel.Writer.TryComplete();
        await Task.WhenAll(consumers);

        return new ChannelAggregate(sum, new Dictionary<int, int>(buckets));
    }

    public static async Task<ErrorAggregate> CollectErrorsAsync(
        IReadOnlyList<int> values,
        CancellationToken cancellationToken)
    {
        Task<int>[] tasks = values.Select(async value =>
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            if (value < 0)
                throw new InvalidOperationException($"值 {value} 是模拟失败。");
            return value * 10;
        }).ToArray();

        var successes = new List<int>();
        var errors = new List<string>();
        foreach (Task<int> task in tasks)
        {
            try
            {
                successes.Add(await task);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }
        }

        return new ErrorAggregate(successes, errors);
    }
}
