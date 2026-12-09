#nullable enable annotations
using System.Text;
using OrmComparison;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

string workspace = Path.Combine(Path.GetTempPath(), $"EplStudio-OrmComparison-{Guid.NewGuid():N}");
Directory.CreateDirectory(workspace);
string efDatabase = Path.Combine(workspace, "ef-core.sqlite");
string dapperDatabase = Path.Combine(workspace, "dapper.sqlite");

try
{
    var efStore = new EfCoreWorkOrderStore(efDatabase);
    var dapperStore = new DapperWorkOrderStore(dapperDatabase);
    efStore.Initialize();
    dapperStore.Initialize();

    DateTime now = DateTime.UtcNow;
    WorkOrderDraft[] drafts =
    [
        WorkOrderRules.Normalize("P-101", "更换轴承", now),
        WorkOrderRules.Normalize("C-204", "检查护罩", now.AddMinutes(1)),
        WorkOrderRules.Normalize("A-010", "压力表校验", now.AddMinutes(2))
    ];

    bool runAll = args.Contains("--all", StringComparer.Ordinal);
    bool efWritten = false;
    bool dapperWritten = false;

    Console.WriteLine("C# ORM 对照：EF Core 与 Dapper（本机临时 SQLite）");
    while (true)
    {
        if (!runAll)
        {
            Console.WriteLine();
            Console.WriteLine("1 - EF Core 写入并查询    2 - Dapper 写入并查询");
            Console.WriteLine("3 - 两种实现结果对照      0 - 退出并清理临时数据库");
            Console.Write("请选择：");
            string? choice = Console.ReadLine();
            if (choice is null || choice == "0" || (choice.Length == 0 && Console.IsInputRedirected))
                break;

            switch (choice)
            {
                case "1":
                    if (!efWritten)
                    {
                        efStore.AddBatch(drafts);
                        efWritten = true;
                    }
                    PrintRecords("EF Core", efStore.GetAll());
                    continue;
                case "2":
                    if (!dapperWritten)
                    {
                        dapperStore.AddBatch(drafts);
                        dapperWritten = true;
                    }
                    PrintRecords("Dapper", dapperStore.GetAll());
                    continue;
                case "3":
                    if (!efWritten || !dapperWritten)
                    {
                        Console.WriteLine("请先执行 1 和 2，再查看对照结果。");
                        continue;
                    }
                    Console.WriteLine("[对照] " + WorkOrderRules.DescribeComparison(
                        efStore.GetAll(), dapperStore.GetAll()));
                    continue;
                default:
                    Console.WriteLine("请输入 0、1、2 或 3。");
                    continue;
            }
        }

        efStore.AddBatch(drafts);
        dapperStore.AddBatch(drafts);
        PrintRecords("EF Core", efStore.GetAll());
        PrintRecords("Dapper", dapperStore.GetAll());
        Console.WriteLine("[对照] " + WorkOrderRules.DescribeComparison(efStore.GetAll(), dapperStore.GetAll()));
        break;
    }
}
catch (Exception exception)
{
    Console.WriteLine($"[失败] {exception.Message}");
    Environment.ExitCode = 1;
}
finally
{
    Directory.Delete(workspace, recursive: true);
}

static void PrintRecords(string label, IReadOnlyList<WorkOrderEntity> records)
{
    Console.WriteLine($"[{label}] 查询到 {records.Count} 条工单：");
    foreach (WorkOrderEntity record in records)
        Console.WriteLine($"  {record.Id} | {record.DeviceId} | {record.Description} | {WorkOrderRules.FormatTimestamp(record.CreatedAtUtc)}");
}
