namespace EfCoreMigrationsLab;

public sealed class WorkOrderEntity
{
    public Guid Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public int Priority { get; set; }
    public uint RowVersion { get; set; }
}

public sealed record MigrationReport(int FromVersion, int ToVersion, IReadOnlyList<string> Applied);

public sealed record OrderSnapshot(Guid Id, string DeviceId, string Description, int Priority, uint RowVersion);
