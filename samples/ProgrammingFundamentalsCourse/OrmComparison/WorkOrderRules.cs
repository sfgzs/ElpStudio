#nullable enable annotations
using System.Globalization;

namespace OrmComparison;

/// <summary>两种数据访问实现共用的校验和对照规则，避免把差异误判为 ORM 行为。</summary>
public static class WorkOrderRules
{
    public const int MaxDeviceIdLength = 32;
    public const int MaxDescriptionLength = 120;

    public static WorkOrderDraft Normalize(string? deviceId, string? description, DateTime createdAtUtc)
    {
        string id = (deviceId ?? string.Empty).Trim();
        string text = (description ?? string.Empty).Trim();
        EnsureValid(id, text);
        return new WorkOrderDraft(id, text, createdAtUtc.ToUniversalTime());
    }

    public static void EnsureValid(WorkOrderDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        EnsureValid(draft.DeviceId, draft.Description);
    }

    private static void EnsureValid(string deviceId, string description)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Trim().Length > MaxDeviceIdLength)
            throw new ArgumentException($"设备编号应为 1-{MaxDeviceIdLength} 个字符", nameof(deviceId));
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > MaxDescriptionLength)
            throw new ArgumentException($"工单描述应为 1-{MaxDescriptionLength} 个字符", nameof(description));
    }

    /// <summary>SQLite 中时间以 TEXT 保存；比较前统一按 UTC 的往返格式处理，避免 Kind 差异。</summary>
    public static string FormatTimestamp(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    public static string DescribeComparison(
        IReadOnlyList<WorkOrderEntity> efCoreRecords,
        IReadOnlyList<WorkOrderEntity> dapperRecords)
    {
        IReadOnlyList<WorkOrderEntity> left = Sort(efCoreRecords);
        IReadOnlyList<WorkOrderEntity> right = Sort(dapperRecords);

        if (left.Count != right.Count)
            return $"结果不同：EF Core {left.Count} 条，Dapper {right.Count} 条";

        for (int index = 0; index < left.Count; index++)
        {
            WorkOrderEntity first = left[index];
            WorkOrderEntity second = right[index];
            if (!string.Equals(first.DeviceId, second.DeviceId, StringComparison.Ordinal)
                || !string.Equals(first.Description, second.Description, StringComparison.Ordinal)
                || !string.Equals(FormatTimestamp(first.CreatedAtUtc), FormatTimestamp(second.CreatedAtUtc), StringComparison.Ordinal))
            {
                return $"结果不同：第 {index + 1} 条记录的字段不一致";
            }
        }

        return $"结果一致：两种实现均返回 {left.Count} 条工单";
    }

    private static IReadOnlyList<WorkOrderEntity> Sort(IEnumerable<WorkOrderEntity> records) =>
        records.OrderBy(record => record.DeviceId, StringComparer.Ordinal)
            .ThenBy(record => FormatTimestamp(record.CreatedAtUtc), StringComparer.Ordinal)
            .ToList();
}
