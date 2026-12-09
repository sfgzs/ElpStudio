#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TestingAdvancedLab;

public interface IClock { DateTime UtcNow { get; } }
public sealed class FixedClock : IClock
{
    public FixedClock(DateTime utcNow) => UtcNow = utcNow;
    public DateTime UtcNow { get; }
}

public interface IWorkOrderStore
{
    bool Exists(string deviceId);
    void Save(string deviceId);
}

/// <summary>Fake：带内存状态与调用计数，既不是只返回固定值的 Stub，也不是只校验交互的 Mock。</summary>
public sealed class FakeWorkOrderStore : IWorkOrderStore
{
    public HashSet<string> Items { get; } = new(StringComparer.Ordinal);
    public int SaveCalls { get; private set; }
    public bool FailOnSave { get; set; }

    public bool Exists(string deviceId) => Items.Contains(deviceId);

    public void Save(string deviceId)
    {
        SaveCalls++;
        if (FailOnSave) throw new InvalidOperationException("模拟存储故障");
        Items.Add(deviceId);
    }
}

public sealed class WorkOrderService
{
    private readonly IWorkOrderStore _store;
    private readonly IClock _clock;

    public WorkOrderService(IWorkOrderStore store, IClock clock)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public string Register(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            throw new ArgumentException("设备编号不能为空", nameof(deviceId));
        string id = deviceId.Trim();
        if (_store.Exists(id)) return "重复：设备已有未完成工单";
        _store.Save(id);
        return "已登记 " + id + " @" + _clock.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}

public static class TestingRules
{
    public static string DescribeDoubles()
        => "Stub 只提供固定返回值；Fake 有可工作内存实现；Mock 校验「被调用了几次、用了什么参数」。本例 FakeWorkOrderStore 兼有状态与调用计数。";

    public static string DescribeCoverage()
        => "覆盖率说明哪些代码被执行过，不说明断言是否正确；优先覆盖边界、异常与失败路径，而不是追求 100% 数字。";

    public static string IntegrationBoundary()
        => "单元测试用 Fake 隔离数据库与时间；集成测试再用临时 SQLite 验证真实 SQL。两者都要有，不能互相替代。";
}
