#nullable enable annotations
using Microsoft.EntityFrameworkCore;

namespace IndustrialWebWorkbench;

/// <summary>把 SQLite 访问集中到一处，避免后台仿真与 HTTP 请求并发写库。</summary>
public sealed class IndustrialDataStore
{
    public static readonly IReadOnlyList<DeviceDescriptor> Devices =
    [
        new DeviceDescriptor("P-101", "循环泵"),
        new DeviceDescriptor("C-204", "输送机"),
        new DeviceDescriptor("A-010", "空压机")
    ];

    private readonly string _databasePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public IndustrialDataStore(string databasePath) => _databasePath = databasePath;

    public static bool TryFindDevice(string? deviceId, out DeviceDescriptor device)
    {
        device = Devices.FirstOrDefault(item =>
            string.Equals(item.Id, deviceId?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Devices[0];
        return !string.IsNullOrWhiteSpace(deviceId) &&
               string.Equals(device.Id, deviceId.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public Task InitializeAsync() => ExecuteAsync(async db =>
    {
        await db.Database.EnsureCreatedAsync();
        return true;
    });

    public Task RecordTelemetryAsync(string deviceId, double temperature, double pressure, DateTime createdAtUtc) =>
        ExecuteAsync(async db =>
        {
            db.TelemetryRecords.Add(new TelemetryRecordEntity
            {
                DeviceId = deviceId,
                Temperature = temperature,
                Pressure = pressure,
                CreatedAtUtc = createdAtUtc
            });
            await db.SaveChangesAsync();
            return true;
        });

    public Task<bool> RaiseAlarmIfNoneActiveAsync(string deviceId, string message, DateTime createdAtUtc) =>
        ExecuteAsync(async db =>
        {
            if (await db.Alarms.AnyAsync(alarm => alarm.DeviceId == deviceId && alarm.Status == "active"))
                return false;

            db.Alarms.Add(new AlarmEventEntity
            {
                DeviceId = deviceId,
                Message = message,
                CreatedAtUtc = createdAtUtc,
                Status = "active"
            });
            await db.SaveChangesAsync();
            return true;
        });

    public Task<IReadOnlyList<DeviceStateDto>> GetDeviceStatesAsync() =>
        ExecuteAsync(async db =>
        {
            var states = new List<DeviceStateDto>();
            foreach (DeviceDescriptor device in Devices)
            {
                TelemetryRecordEntity? latest = await db.TelemetryRecords
                    .Where(record => record.DeviceId == device.Id)
                    .OrderByDescending(record => record.CreatedAtUtc)
                    .ThenByDescending(record => record.Id)
                    .FirstOrDefaultAsync();
                bool alarmActive = await db.Alarms.AnyAsync(alarm =>
                    alarm.DeviceId == device.Id && alarm.Status == "active");
                string status = alarmActive ? "alarm" : latest is null ? "unknown" : "normal";
                states.Add(new DeviceStateDto(
                    device.Id,
                    device.Name,
                    latest?.Temperature ?? 0,
                    latest?.Pressure ?? 0,
                    status,
                    latest?.CreatedAtUtc ?? DateTime.MinValue));
            }
            return (IReadOnlyList<DeviceStateDto>)states;
        });

    public Task<IReadOnlyList<TelemetryDto>> GetTelemetryAsync(string deviceId, int take) =>
        ExecuteAsync(async db =>
        {
            List<TelemetryDto> records = await db.TelemetryRecords
                .Where(record => record.DeviceId == deviceId)
                .OrderByDescending(record => record.CreatedAtUtc)
                .ThenByDescending(record => record.Id)
                .Take(take)
                .Select(record => new TelemetryDto(
                    record.DeviceId, record.Temperature, record.Pressure, record.CreatedAtUtc))
                .ToListAsync();
            return (IReadOnlyList<TelemetryDto>)records;
        });

    public Task<WorkOrderDto> AddWorkOrderAsync(string deviceId, string description) =>
        ExecuteAsync(async db =>
        {
            var order = new WorkOrderEntity
            {
                Id = Guid.NewGuid(),
                DeviceId = deviceId,
                Description = description,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.WorkOrders.Add(order);
            await db.SaveChangesAsync();
            return new WorkOrderDto(order.Id, order.DeviceId, order.Description, order.CreatedAtUtc);
        });

    public Task<IReadOnlyList<WorkOrderDto>> GetWorkOrdersAsync() =>
        ExecuteAsync(async db =>
        {
            List<WorkOrderDto> orders = await db.WorkOrders
                .OrderBy(order => order.CreatedAtUtc)
                .Select(order => new WorkOrderDto(
                    order.Id, order.DeviceId, order.Description, order.CreatedAtUtc))
                .ToListAsync();
            return (IReadOnlyList<WorkOrderDto>)orders;
        });

    public Task<IReadOnlyList<AlarmDto>> GetAlarmsAsync() =>
        ExecuteAsync(async db =>
        {
            List<AlarmDto> alarms = await db.Alarms
                .OrderBy(alarm => alarm.CreatedAtUtc)
                .Select(alarm => new AlarmDto(
                    alarm.Id, alarm.DeviceId, alarm.Message, alarm.Status,
                    alarm.CreatedAtUtc, alarm.AcknowledgedAtUtc))
                .ToListAsync();
            return (IReadOnlyList<AlarmDto>)alarms;
        });

    public Task<string> AcknowledgeAlarmAsync(Guid id) =>
        ExecuteAsync(async db =>
        {
            AlarmEventEntity? alarm = await db.Alarms.SingleOrDefaultAsync(item => item.Id == id);
            if (alarm is null)
                return "not_found";
            if (alarm.Status != "active")
                return "already_acknowledged";

            alarm.Status = "acknowledged";
            alarm.AcknowledgedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return "ok";
        });

    private async Task<T> ExecuteAsync<T>(Func<IndustrialDbContext, Task<T>> operation)
    {
        await _gate.WaitAsync();
        try
        {
            await using var db = new IndustrialDbContext(_databasePath);
            return await operation(db);
        }
        finally
        {
            _gate.Release();
        }
    }
}
