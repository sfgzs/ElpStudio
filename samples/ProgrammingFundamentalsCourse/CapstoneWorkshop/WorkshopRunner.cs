using Microsoft.Extensions.Logging;

public sealed class WorkshopRunner(
    SqliteWorkOrderStore store,
    WorkshopSettings settings,
    ILogger<WorkshopRunner> logger)
{
    public async Task<IReadOnlyList<WorkOrderRecord>> RunAsync(CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(logger);

        logger.LogInformation("Starting offline capstone; simulated delay is {DelayMilliseconds} ms", settings.DelayMilliseconds);
        store.Initialize();
        await Task.Delay(settings.DelayMilliseconds, cancellationToken);

        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        store.AddBatch([
            new WorkOrderDraft("P-101", "综合实训：点检循环泵", createdAt),
            new WorkOrderDraft("C-204", "综合实训：检查输送机护罩", createdAt),
        ]);

        IReadOnlyList<WorkOrderRecord> records = store.GetAll();
        if (records.Count != 2)
            throw new InvalidDataException($"综合实训预期写入 2 条工单，实际为 {records.Count} 条。");

        foreach (WorkOrderRecord record in records)
            logger.LogInformation("Work order {WorkOrderId} for device {DeviceId}: {Description}",
                record.Id, record.DeviceId, record.Description);

        logger.LogInformation("Offline capstone completed with {WorkOrderCount} work orders", records.Count);
        return records;
    }
}
