using System;
using System.Collections.Generic;

namespace MemoryAndDisposalLab;

public sealed class TrackedResource : IDisposable
{
    public TrackedResource(string name) => Name = name;
    public string Name { get; }
    public bool IsDisposed { get; private set; }
    public void Dispose() => IsDisposed = true;
}

public struct ValuePoint { public int X; public int Y; }
public sealed class RefPoint { public int X; public int Y; }

public static class MemoryRules
{
    /// <summary>using 作用域结束自动调用 Dispose，即使 action 抛异常也会释放。</summary>
    public static bool UsingDisposes(Action<TrackedResource> action)
    {
        if (action is null) throw new ArgumentNullException(nameof(action));
        TrackedResource resource;
        using (resource = new TrackedResource("临时资源")) { action(resource); }
        return resource.IsDisposed;
    }

    public static string ValueTypeCopy()
    {
        var a = new ValuePoint { X = 1, Y = 2 };
        var b = a;
        b.X = 99;
        return $"struct 按值复制：b.X={b.X}，a.X 仍是 {a.X}";
    }

    public static string ReferenceTypeCopy()
    {
        var a = new RefPoint { X = 1, Y = 2 };
        var b = a;
        b.X = 99;
        return $"class 按引用复制：b.X={b.X}，a.X 也变成 {a.X}";
    }

    /// <summary>只观测「当前线程」分配字节数，不做精确基准；返回值用于说明「分配确实发生了」。</summary>
    public static long MeasureAllocation(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        long before = GC.GetAllocatedBytesForCurrentThread();
        var list = new List<int>(count);
        for (int i = 0; i < count; i++) list.Add(i);
        long after = GC.GetAllocatedBytesForCurrentThread();
        GC.KeepAlive(list);
        return after - before;
    }

    /// <summary>stackalloc + Span 在栈上分配，不产生托管堆对象。</summary>
    public static int SumStack(int count)
    {
        if (count is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(count));
        Span<int> buffer = stackalloc int[count];
        for (int i = 0; i < count; i++) buffer[i] = i + 1;
        int sum = 0;
        foreach (int value in buffer) sum += value;
        return sum;
    }

    /// <summary>把 int 赋给 object 会装箱；用同一 API 观察托管堆分配。</summary>
    public static long BoxingBytes(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        long before = GC.GetAllocatedBytesForCurrentThread();
        object boxed = 0;
        for (int i = 0; i < count; i++) boxed = i;
        long after = GC.GetAllocatedBytesForCurrentThread();
        GC.KeepAlive(boxed);
        return after - before;
    }
}
