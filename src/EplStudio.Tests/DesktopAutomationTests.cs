using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class DesktopAutomationTests
{
    [Fact]
    public void LocalAutomationRequiresExplicitVisibleTargetAuthorization()
    {
        var automation = new DesktopAutomation();
        var step = new DesktopAutomation.VisibleAutomationStep("填入", "演示输入框", "本地文本");

        Assert.Throws<InvalidOperationException>(() => automation.RunVisibleLocalSteps(new[] { step }));

        automation.Authorize("演示输入框");
        Assert.True(automation.IsAuthorized);
        Assert.Equal(new[] { "已准备：填入|演示输入框|本地文本" }, automation.RunVisibleLocalSteps(new[] { step }, 0));
    }

    [Fact]
    public void LocalAutomationRejectsUnknownTargetsOversizedTextAndCancellation()
    {
        var automation = new DesktopAutomation();
        automation.Authorize("演示输入框");

        Assert.Throws<InvalidOperationException>(() => automation.RunVisibleLocalSteps(new[]
        {
            new DesktopAutomation.VisibleAutomationStep("填入", "第三方窗口", "文本")
        }, 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => automation.RunVisibleLocalSteps(new[]
        {
            new DesktopAutomation.VisibleAutomationStep("填入", "演示输入框", new string('x', 4097))
        }, 0));

        automation.Cancel();
        Assert.True(automation.IsCancelled);
        Assert.Throws<OperationCanceledException>(() => automation.RunVisibleLocalSteps(new[]
        {
            new DesktopAutomation.VisibleAutomationStep("填入", "演示输入框", "文本")
        }, 0));
    }

    [Fact]
    public void LocalAutomationHasStepLimitAndRejectsInvalidTargets()
    {
        var automation = new DesktopAutomation();
        automation.Authorize("演示输入框");
        var steps = Enumerable.Range(1, 101)
            .Select(index => new DesktopAutomation.VisibleAutomationStep("填入", "演示输入框", index.ToString()))
            .ToArray();

        Assert.Throws<InvalidOperationException>(() => automation.RunVisibleLocalSteps(steps, 0));
        Assert.Throws<ArgumentException>(() => automation.Authorize(""));
    }
}
