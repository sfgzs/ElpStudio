using ConcurrencyWorkshop;
using Xunit;

namespace EplStudio.Tests;

public sealed class ConcurrencyWorkshopTests
{
    [Fact]
    public async Task RunLimitedAsync_KeepsOrderAndRespectsDegree()
    {
        LimitedRunResult result = await ConcurrencyRules.RunLimitedAsync(
            [1, 2, 3, 4, 5, 6, 7, 8], degree: 3, TimeSpan.Zero, CancellationToken.None);

        Assert.Equal(new[] { 1, 4, 9, 16, 25, 36, 49, 64 }, result.Values);
        Assert.InRange(result.MaximumConcurrency, 1, 3);
    }

    [Fact]
    public async Task AggregateViaChannelAsync_SumsAllProducerMessages()
    {
        ChannelAggregate result = await ConcurrencyRules.AggregateViaChannelAsync(
            producerCount: 3, itemsPerProducer: 20, consumerCount: 2, CancellationToken.None);

        Assert.Equal(6630, result.Sum);
        Assert.Equal(60, result.Buckets.Values.Sum());
    }

    [Fact]
    public async Task CollectErrorsAsync_ReportsAllFailuresAndSuccesses()
    {
        ErrorAggregate result = await ConcurrencyRules.CollectErrorsAsync(
            [1, -2, 3, -4, 5], CancellationToken.None);

        Assert.Equal(new[] { 10, 30, 50 }, result.Values);
        Assert.Equal(2, result.Errors.Count);
        Assert.Contains("值 -2", result.Errors[0]);
        Assert.Contains("值 -4", result.Errors[1]);
    }

    [Fact]
    public async Task Rules_RejectInvalidArguments()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ConcurrencyRules.RunLimitedAsync([1], degree: 0, TimeSpan.Zero, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ConcurrencyRules.AggregateViaChannelAsync(0, 1, 1, CancellationToken.None));
    }

    [Fact]
    public async Task Rules_HonorCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ConcurrencyRules.RunLimitedAsync([1, 2], 2, TimeSpan.Zero, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ConcurrencyRules.AggregateViaChannelAsync(2, 2, 1, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ConcurrencyRules.CollectErrorsAsync([1, -1], cancellation.Token));
    }
}
