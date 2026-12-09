using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public class TimerComponentTests
{
    [Fact]
    public void StartRaisesTickAndStopPreventsFurtherCallbacks()
    {
        using var timer = new TimerComponent(20);
        using var ticked = new ManualResetEventSlim();
        int tickCount = 0;
        timer.Tick += (_, _) =>
        {
            if (Interlocked.Increment(ref tickCount) == 1)
            {
                timer.Stop();
                ticked.Set();
            }
        };

        timer.Start();

        Assert.True(ticked.Wait(TimeSpan.FromSeconds(2)));
        Assert.False(timer.IsEnabled);
        Thread.Sleep(60);
        Assert.Equal(1, Volatile.Read(ref tickCount));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(86_400_001)]
    public void IntervalOutsideSupportedRangeIsRejected(int intervalMs)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerComponent(intervalMs));
    }

    [Fact]
    public void StoppedTimerCanBeStartedAgain()
    {
        using var timer = new TimerComponent(20);
        using var ticked = new ManualResetEventSlim();
        int tickCount = 0;
        timer.Tick += (_, _) =>
        {
            if (Interlocked.Increment(ref tickCount) <= 2)
            {
                timer.Stop();
                ticked.Set();
            }
        };

        timer.Start();
        Assert.True(ticked.Wait(TimeSpan.FromSeconds(2)));
        ticked.Reset();
        timer.Start();

        Assert.True(ticked.Wait(TimeSpan.FromSeconds(2)));
        Assert.Equal(2, Volatile.Read(ref tickCount));
        Assert.False(timer.IsEnabled);
    }

    [Fact]
    public void IntervalCanBeChangedWhileRunningAndDisposedTimerCannotRestart()
    {
        using var timer = new TimerComponent(100);
        timer.Start();
        timer.IntervalMs = 25;

        Assert.Equal(25, timer.IntervalMs);
        Assert.True(timer.IsEnabled);

        timer.Dispose();

        Assert.False(timer.IsEnabled);
        Assert.Throws<ObjectDisposedException>(timer.Start);
    }
}
