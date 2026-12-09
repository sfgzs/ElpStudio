using AdvancedTopics;
using Xunit;

namespace EplStudio.Tests;

public sealed class AdvancedTopicsTests
{
    [Fact]
    public void FormatPassingScores_FiltersAndGradesByThreshold()
    {
        string[] result = AdvancedTopicRules.FormatPassingScores([58, 76, 91, 84, 49]);

        Assert.Equal(new[] { "76 分：合格", "91 分：优秀", "84 分：合格" }, result);
        Assert.Empty(AdvancedTopicRules.FormatPassingScores([1, 59]));
        Assert.Equal(new[] { "91 分：优秀" }, AdvancedTopicRules.FormatPassingScores([76, 91], 90));
    }

    [Fact]
    public void Echo_PreservesInputType()
    {
        Assert.Equal(42, AdvancedTopicRules.Echo(42));
        Assert.Equal("EPL → C#", AdvancedTopicRules.Echo("EPL → C#"));
    }

    [Fact]
    public void DescribeWorkers_UsesPolymorphicOverrides()
    {
        Animal[] workers = { new Inspector("小周"), new Technician("小吴") };

        Assert.Equal(
            new[] { "质检员 小周：抽样检查产品。", "维修员 小吴：维护生产设备。" },
            AdvancedTopicRules.DescribeWorkers(workers));
    }

    [Fact]
    public async Task RoundTripTempFile_ReturnsLineCountAndCleansUp()
    {
        int lineCount = await AdvancedTopicRules.RoundTripTempFileAsync("第一行" + Environment.NewLine + "第二行",
            CancellationToken.None);

        Assert.Equal(2, lineCount);
    }

    [Fact]
    public async Task RoundTripTempFile_HonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            AdvancedTopicRules.RoundTripTempFileAsync("内容", cancellation.Token));
    }
}
