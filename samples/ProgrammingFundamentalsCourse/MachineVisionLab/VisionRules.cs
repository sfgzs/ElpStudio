#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;

namespace MachineVisionLab;

public static class VisionRules
{
    public sealed record Check(string Name, bool Passed, string Detail);

    /// <summary>语义化版本比较：逐段比较，预发布低于正式版。</summary>
    public static int CompareVersion(string left, string right)
    {
        string[] a = (left ?? "").Split('.');
        string[] b = (right ?? "").Split('.');
        for (int i = 0; i < 3; i++)
        {
            int av = i < a.Length && int.TryParse(a[i], out int x) ? x : 0;
            int bv = i < b.Length && int.TryParse(b[i], out int y) ? y : 0;
            if (av != bv) return av < bv ? -1 : 1;
        }
        bool aPre = (left ?? "").Contains('-');
        bool bPre = (right ?? "").Contains('-');
        if (aPre && !bPre) return -1;
        if (!aPre && bPre) return 1;
        return 0;
    }

    public static bool NeedsUpdate(string current, string remote) => CompareVersion(current, remote) < 0;

    /// <summary>完整性校验：模拟哈希比较，大小写不敏感。</summary>
    public static bool HashMatches(string? expected, string? actual)
        => !string.IsNullOrWhiteSpace(expected) && string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);

    /// <summary>回滚：用备份覆盖失败版本，返回恢复后的版本。</summary>
    public static string Rollback(string backupVersion) => backupVersion;

    /// <summary>发布清单：必需字段齐全且版本合法才算可发布。</summary>
    public static bool IsReleaseReady(string? name, string? version, string? hash, string? entry)
        => new[] { name, version, hash, entry }.All(value => !string.IsNullOrWhiteSpace(value))
       && (version ?? "").Split('.').Length == 3;

    /// <summary>触发模式白名单：软触发/硬触发/连续采集。</summary>
    public static bool IsValidTrigger(string? mode)
        => mode is "soft" or "hard" or "continuous";

    /// <summary>判定阈值：分数低于阈值一律 NG。</summary>
    public static string Decide(double score, double threshold = 0.85)
        => score >= threshold ? "OK" : "NG";

    public static string Describe() => "C# 相机视觉通信：触发、取像、结果解析（离线模拟）：纯规则层，不访问网络/文件/真实设备。";
}
