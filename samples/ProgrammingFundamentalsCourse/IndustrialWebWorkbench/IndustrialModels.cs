#nullable enable annotations
namespace IndustrialWebWorkbench;

public sealed class DeviceDescriptor
{
    public DeviceDescriptor(string id, string name)
    {
        Id = id;
        Name = name;
    }

    public string Id { get; }
    public string Name { get; }
}

public sealed class TelemetryRecordEntity
{
    public long Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public double Temperature { get; set; }
    public double Pressure { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class WorkOrderEntity
{
    public Guid Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class AlarmEventEntity
{
    public Guid Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string Status { get; set; } = "active";
    public DateTime? AcknowledgedAtUtc { get; set; }
}

public sealed record DeviceStateDto(
    string DeviceId,
    string Name,
    double Temperature,
    double Pressure,
    string Status,
    DateTime UpdatedAtUtc);

public sealed record TelemetryDto(string DeviceId, double Temperature, double Pressure, DateTime CreatedAtUtc);

public sealed record WorkOrderDto(Guid Id, string DeviceId, string Description, DateTime CreatedAtUtc);

public sealed record AlarmDto(
    Guid Id,
    string DeviceId,
    string Message,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? AcknowledgedAtUtc);

public sealed record ApiError(string Error, string Message);
