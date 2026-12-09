using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace AsyncPitfallsLab;

public static class AsyncRules
{
    /// <summary>库代码用 ConfigureAwait(false)，避免把延续强制调度回捕获的同步上下文。</summary>
    public static async Task<string> LoadAsync(int delayMs, CancellationToken token)
    {
        await Task.Delay(delayMs, token).ConfigureAwait(false);
        return $"完成：{delayMs} ms";
    }

    public static async IAsyncEnumerable<int> StreamAsync(
        int count, [EnumeratorCancellation] CancellationToken token = default)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            await Task.Delay(1, token).ConfigureAwait(false);
            yield return i * i;
        }
    }

    /// <summary>同步完成路径不需要分配 Task 时用 ValueTask；这里用 Task.Yield 演示异步路径。</summary>
    public static async ValueTask<int> ComputeAsync(int value)
    {
        await Task.Yield();
        return value * 2;
    }

    /// <summary>Task.WhenAny + CancellationTokenSource 实现超时；不擅自取消底层工作。</summary>
    public static async Task<string> WithTimeoutAsync(Task<string> work, int timeoutMs)
    {
        if (work is null) throw new ArgumentNullException(nameof(work));
        using var cts = new CancellationTokenSource(timeoutMs);
        Task completed = await Task.WhenAny(work, Task.Delay(Timeout.Infinite, cts.Token)).ConfigureAwait(false);
        if (completed != work) return "超时：工作仍未完成（本例不取消底层任务）";
        return await work.ConfigureAwait(false);
    }

    public static string DescribeDeadlock()
        => "在 UI / 同步上下文里对 Task 调用 .Result 或 .Wait() 会形成死锁；库代码用 ConfigureAwait(false)，入口一路 async，不要混用阻塞等待。";

    public static string DescribeAsyncVoid()
        => "async void 抛出的异常无法被调用方 try/catch 捕获，通常直接变成进程级未处理异常；除事件处理器外一律返回 async Task。";
}
