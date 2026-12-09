#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DiagnosticsAndPerformanceLab;

public sealed record LogEntry(string Level, string Message, string TimestampUtc);

public interface ILogSink { void Write(LogEntry entry); }

public sealed class MemoryLogSink : ILogSink
{
    public List<LogEntry> Entries { get; } = new();
    public void Write(LogEntry entry) => Entries.Add(entry);
}

public sealed class StructuredLogger
{
    private readonly ILogSink _sink;
    public StructuredLogger(ILogSink sink) => _sink = sink ?? throw new ArgumentNullException(nameof(sink));

    public void Info(string message, DateTime utc)
        => _sink.Write(new LogEntry("INFO", DiagnosticsRules.Redact(message),
            utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture)));

    public void Error(string message, DateTime utc)
        => _sink.Write(new LogEntry("ERROR", DiagnosticsRules.Redact(message),
            utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture)));
}

public static class DiagnosticsRules
{
    private static readonly Regex SecretPattern = new(
        @"(?i)(password|passwd|apikey|token|secret)\s*[=:]\s*\S+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>日志脱敏：把凭据值整体替换，避免把敏感信息写进日志或共享配置。</summary>
    public static string Redact(string? message)
        => message is null ? "" : SecretPattern.Replace(message, "$1=***");

    /// <summary>Stopwatch + 当前线程分配字节，返回可观测但非基准的测量值。</summary>
    public static (double Milliseconds, long AllocatedBytes) Measure(Action action)
    {
        if (action is null) throw new ArgumentNullException(nameof(action));
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        action();
        watch.Stop();
        long after = GC.GetAllocatedBytesForCurrentThread();
        return (watch.Elapsed.TotalMilliseconds, after - before);
    }

    public static string DescribeStructuredLogging()
        => "结构化日志把级别、消息、UTC 时间拆成字段，便于检索与聚合；不要靠字符串拼接，也不要把密码、令牌写进消息。";

    public static string DescribeMeasurement()
        => "Stopwatch 测墙钟时间、GetAllocatedBytesForCurrentThread 测分配；二者都不是 BenchmarkDotNet 基准，不能用于选型结论。";
}
