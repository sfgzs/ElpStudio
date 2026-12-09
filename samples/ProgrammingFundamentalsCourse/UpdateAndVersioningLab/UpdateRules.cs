#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;

namespace UpdateAndVersioningLab;

public static class UpdateRules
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

    public static string Describe() => "C# 程序更新与版本管理：检查、校验、下载、回滚：纯规则层，不访问网络/文件/真实设备。";
}
