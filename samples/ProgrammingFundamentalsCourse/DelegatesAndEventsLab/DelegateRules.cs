#nullable enable annotations
using System;
using System.Collections.Generic;

namespace DelegatesAndEventsLab;

public static class DelegateRules
{
    public static int Apply(int value, Func<int, int> transform)
    {
        if (transform is null) throw new ArgumentNullException(nameof(transform));
        return transform(value);
    }

    /// <summary>逐个调用并串接结果；与 Func 多播「只返回最后一个」形成对照。</summary>
    public static int InvokeAll(int start, params Func<int, int>[] transforms)
    {
        if (transforms is null) throw new ArgumentNullException(nameof(transforms));
        int result = start;
        foreach (Func<int, int> transform in transforms) result = transform(result);
        return result;
    }

    /// <summary>Func 多播委托会依次执行，但只保留最后一个返回值。</summary>
    public static int ComposeLastResult(int value, params Func<int, int>[] transforms)
    {
        if (transforms is null) throw new ArgumentNullException(nameof(transforms));
        Func<int, int>? combined = null;
        foreach (Func<int, int> transform in transforms) combined += transform;
        return combined is null ? value : combined(value);
    }

    /// <summary>Action 多播会依次调用所有订阅者；返回执行日志便于断言。</summary>
    public static List<string> RunActions(params (string Name, Action Action)[] actions)
    {
        if (actions is null) throw new ArgumentNullException(nameof(actions));
        var log = new List<string>();
        Action? combined = null;
        foreach ((string name, Action action) in actions)
        {
            string captured = name;
            combined += () => { log.Add(captured); action(); };
        }
        combined?.Invoke();
        return log;
    }

    public static string DescribeRoutedEvent(bool handledByClassHandler)
        => handledByClassHandler
            ? "类处理器把路由事件标记为 Handled 后，后加的实例处理器收不到；Button 应绑 Click 而不是 MouseLeftButtonUp。"
            : "事件未被标记 Handled，实例处理器可以正常收到。";
}

public sealed class SignalSource
{
    public event Action<string>? Signal;

    public void Raise(string message) => Signal?.Invoke(message);

    public int SubscriberCount => Signal?.GetInvocationList().Length ?? 0;
}
