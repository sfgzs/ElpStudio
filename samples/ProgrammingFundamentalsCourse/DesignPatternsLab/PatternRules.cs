using System;
using System.Collections.Generic;
using System.Linq;

namespace DesignPatternsLab;

public sealed record WorkOrder(string DeviceId, string Description, string Status = "待处理");

public interface IWorkOrderRepository
{
    void Add(WorkOrder order);
    IReadOnlyList<WorkOrder> FindByStatus(string status);
}

public sealed class InMemoryWorkOrderRepository : IWorkOrderRepository
{
    private readonly List<WorkOrder> _items = new();
    public void Add(WorkOrder order)
    {
        if (order is null) throw new ArgumentNullException(nameof(order));
        _items.Add(order);
    }
    public IReadOnlyList<WorkOrder> FindByStatus(string status)
        => _items.Where(o => o.Status == status).ToList();
}

public interface IDiscountStrategy { decimal Apply(decimal amount); }
public sealed class RegularDiscount : IDiscountStrategy { public decimal Apply(decimal amount) => amount; }
public sealed class VipDiscount : IDiscountStrategy { public decimal Apply(decimal amount) => amount * 0.9m; }

public static class StrategyFactory
{
    public static IDiscountStrategy Create(string customerType) => customerType switch
    {
        "vip" => new VipDiscount(),
        "regular" => new RegularDiscount(),
        _ => throw new ArgumentException("未知客户类型：" + customerType, nameof(customerType))
    };
}

/// <summary>装饰器：不改仓储实现，只在外层记录调用。</summary>
public sealed class LoggingRepository : IWorkOrderRepository
{
    private readonly IWorkOrderRepository _inner;
    public LoggingRepository(IWorkOrderRepository inner)
        => _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public List<string> Calls { get; } = new();

    public void Add(WorkOrder order)
    {
        Calls.Add("Add:" + order.DeviceId);
        _inner.Add(order);
    }

    public IReadOnlyList<WorkOrder> FindByStatus(string status)
    {
        Calls.Add("Find:" + status);
        return _inner.FindByStatus(status);
    }
}

public static class PatternRules
{
    public static decimal Quote(string customerType, decimal amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        return StrategyFactory.Create(customerType).Apply(amount);
    }

    public static IReadOnlyList<WorkOrder> PendingOrders(IWorkOrderRepository repository)
    {
        if (repository is null) throw new ArgumentNullException(nameof(repository));
        return repository.FindByStatus("待处理");
    }
}
