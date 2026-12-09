namespace OrmComparison;

/// <summary>教学输入模型：尚未持久化的工单草稿。</summary>
public sealed class WorkOrderDraft
{
    public WorkOrderDraft(string deviceId, string description, DateTime createdAtUtc)
    {
        DeviceId = deviceId;
        Description = description;
        CreatedAtUtc = createdAtUtc;
    }

    public string DeviceId { get; }
    public string Description { get; }
    public DateTime CreatedAtUtc { get; }
}

/// <summary>持久化模型：EF Core 与 Dapper 都映射到 WorkOrders 表。</summary>
public sealed class WorkOrderEntity
{
    public long Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
