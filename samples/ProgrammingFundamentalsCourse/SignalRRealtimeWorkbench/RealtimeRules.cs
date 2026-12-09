using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace SignalRRealtimeWorkbench;

/// <summary>用 Channel 复刻 SignalR Hub 的广播扇出；不引入 ASP.NET Core / SignalR NuGet 包。</summary>
public sealed class RealtimeHub
{
    private readonly List<Channel<string>> _subscribers = new();
    private readonly object _gate = new();
    private bool _closed;

    public int SubscriberCount { get { lock (_gate) return _subscribers.Count; } }

    public ChannelReader<string> Subscribe()
    {
        lock (_gate)
        {
            if (_closed) throw new InvalidOperationException("Hub 已停止");
            var channel = Channel.CreateUnbounded<string>();
            _subscribers.Add(channel);
            return channel.Reader;
        }
    }

    public void Publish(string message)
    {
        List<Channel<string>> snapshot;
        lock (_gate) { snapshot = new List<Channel<string>>(_subscribers); }
        foreach (Channel<string> channel in snapshot) channel.Writer.TryWrite(message);
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            foreach (Channel<string> channel in _subscribers) channel.Writer.TryComplete();
        }
    }
}

public static class RealtimeRules
{
    public static string Format(string device, double value, DateTime utc)
        => device + " | " + value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
           + " | " + utc.ToUniversalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    public static bool TryParseSample(string text, out string device, out double value)
    {
        device = "";
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string[] parts = text.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        device = parts[0];
        return double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    public static string DescribeMapping()
        => "Hub.Publish 对应 Clients.All.SendAsync；Subscribe 对应客户端连接；Channel 对应每个连接的发送队列；Stop 对应连接关闭与取消令牌。";

    public static string DescribeDifference()
        => "真实 SignalR 还要处理传输协商（WebSocket / SSE / 长轮询）、重连、分组、粘滞会话与横向扩展背板；本案例只演示单机进程内的广播语义。";
}
