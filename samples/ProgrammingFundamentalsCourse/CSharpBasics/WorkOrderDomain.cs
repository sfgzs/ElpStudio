public sealed class Device
{
    public Device(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("设备编号不能为空。", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("设备名称不能为空。", nameof(name));

        Id = id.Trim();
        Name = name.Trim();
    }

    public string Id { get; }
    public string Name { get; }
}

public enum MaintenanceStatus
{
    Open,
    Completed
}

public abstract class MaintenanceOrder(Device device, string description)
{
    public Device Device { get; } = device ?? throw new ArgumentNullException(nameof(device));
    public string Description { get; } = string.IsNullOrWhiteSpace(description)
        ? throw new ArgumentException("工单描述不能为空。", nameof(description))
        : description.Trim();
    public MaintenanceStatus Status { get; private set; } = MaintenanceStatus.Open;
    public abstract string OrderType { get; }

    public void Complete() => Status = MaintenanceStatus.Completed;
}

public sealed class RepairOrder(Device device, string description) : MaintenanceOrder(device, description)
{
    public override string OrderType => "维修";
}

public sealed class InspectionOrder(Device device, string description) : MaintenanceOrder(device, description)
{
    public override string OrderType => "点检";
}

public interface IWorkOrderRepository<T> where T : MaintenanceOrder
{
    void Add(T order);
    IReadOnlyList<T> GetAll();
    IReadOnlyList<T> GetOpenOrders();
}

public sealed class InMemoryWorkOrderRepository<T> : IWorkOrderRepository<T> where T : MaintenanceOrder
{
    private readonly List<T> _orders = new();

    public void Add(T order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (_orders.Any(existing => string.Equals(existing.Device.Id, order.Device.Id, StringComparison.OrdinalIgnoreCase) &&
            existing.Status == MaintenanceStatus.Open && order.Status == MaintenanceStatus.Open &&
            existing.Description.Equals(order.Description, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("相同设备已有内容相同的未完成工单。");

        _orders.Add(order);
    }

    public IReadOnlyList<T> GetAll() => _orders.ToArray();

    public IReadOnlyList<T> GetOpenOrders() => _orders
        .Where(order => order.Status == MaintenanceStatus.Open)
        .OrderBy(order => order.Device.Id, StringComparer.OrdinalIgnoreCase)
        .ToArray();
}
