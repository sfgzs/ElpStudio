using System.Globalization;
using System.Text;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-workorders-{Guid.NewGuid():N}.sqlite");
try
{
    var store = new SqliteWorkOrderStore(databasePath);
    store.Initialize();
    store.Initialize();
    Console.WriteLine("[通过] 使用 user_version 迁移创建表；重复初始化不会重复建表。");

    var firstBatch = new[]
    {
        new WorkOrderDraft("P-101", "更换循环泵轴承", DateTimeOffset.UtcNow),
        new WorkOrderDraft("C-204", "检查输送机护罩", DateTimeOffset.UtcNow),
    };
    store.AddBatch(firstBatch);
    Console.WriteLine("[通过] 两条相关工单在一个事务中提交。");

    try
    {
        store.AddBatch([
            new WorkOrderDraft("A-010", "阀门点检", DateTimeOffset.UtcNow),
            new WorkOrderDraft("   ", "无效设备编号", DateTimeOffset.UtcNow),
        ]);
        throw new InvalidOperationException("无效批次意外成功。");
    }
    catch (ArgumentException)
    {
        if (store.GetAll().Count != 2)
            throw new InvalidOperationException("失败事务留下了部分工单。");
        Console.WriteLine("[通过] 批次校验失败时事务回滚，没有留下部分写入。");
    }

    const string literalInput = "x';DROP TABLE WorkOrders;--";
    store.Add(new WorkOrderDraft(literalInput, "作为普通文本保存", DateTimeOffset.UtcNow));
    IReadOnlyList<WorkOrderRecord> records = store.GetAll();
    WorkOrderRecord storedInput = records.Single(order => order.DeviceId == literalInput);
    if (records.Count != 3 || storedInput.Description != "作为普通文本保存")
        throw new InvalidOperationException("参数绑定或记录读取自测失败。");

    Console.WriteLine("[通过] SQL 参数化：看似 SQL 的输入按字面值保存，没有执行为命令。");
    Console.WriteLine("工单列表：");
    foreach (WorkOrderRecord order in records)
        Console.WriteLine($"#{order.Id} {order.DeviceId} | {order.Description} | {order.CreatedAtUtc.ToString("u", CultureInfo.InvariantCulture)}");
    Console.WriteLine("完成：ADO.NET 连接生命周期、参数绑定、事务与读取已验证。");
}
finally
{
    if (File.Exists(databasePath))
        File.Delete(databasePath);
}
