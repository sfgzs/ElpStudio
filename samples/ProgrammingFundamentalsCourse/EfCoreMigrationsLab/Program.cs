#nullable enable annotations
using EfCoreMigrationsLab;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

string workspace = Path.Combine(Path.GetTempPath(), $"EplStudio-EfMigrations-{Guid.NewGuid():N}");
Directory.CreateDirectory(workspace);
string databasePath = Path.Combine(workspace, "work-orders.sqlite");
string backupPath = Path.Combine(workspace, "work-orders.backup.sqlite");
var runner = new MigrationRunner(databasePath);
Guid? lastOrderId = null;
uint lastVersion = 0;

try
{
    Console.WriteLine("C# EF Core 迁移、备份与并发实训（本机临时 SQLite）");
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine("1 - 初始化并升级结构    2 - 新建工单    3 - 乐观并发更新");
        Console.WriteLine("4 - 备份数据库          5 - 从备份恢复  0 - 退出并清理");
        Console.Write("请选择：");
        string? choice = Console.ReadLine();
        if (choice is null || choice == "0" || (choice.Length == 0 && Console.IsInputRedirected))
            break;

        try
        {
            switch (choice)
            {
                case "1":
                {
                    MigrationReport report = await runner.InitializeAsync();
                    Console.WriteLine($"结构版本 {report.FromVersion} → {report.ToVersion}；应用：{string.Join("；", report.Applied.Count == 0 ? new[] { "已是最新" } : report.Applied)}");
                    break;
                }
                case "2":
                {
                    OrderSnapshot order = await runner.AddOrderAsync("P-101", "更换轴承");
                    lastOrderId = order.Id;
                    lastVersion = order.RowVersion;
                    Console.WriteLine($"已创建工单 {order.Id}，行版本 {order.RowVersion}。");
                    break;
                }
                case "3":
                {
                    if (lastOrderId is null)
                    {
                        Console.WriteLine("请先执行 2 创建工单。");
                        break;
                    }
                    bool updated = await runner.TryUpdateAsync(lastOrderId.Value, "更换轴承并复测", lastVersion);
                    if (updated)
                    {
                        lastVersion++;
                        Console.WriteLine($"更新成功，行版本变为 {lastVersion}。再次用旧版本更新会被拒绝。");
                    }
                    else
                    {
                        Console.WriteLine("并发冲突或工单不存在，更新被拒绝；没有伪报成功。");
                    }
                    break;
                }
                case "4":
                    await runner.BackupAsync(backupPath);
                    Console.WriteLine($"备份完成：{backupPath}");
                    break;
                case "5":
                    await runner.RestoreAsync(backupPath);
                    Console.WriteLine("已从备份恢复；结构版本 " + await runner.ReadVersionAsync());
                    break;
                default:
                    Console.WriteLine("请输入 0 到 5。");
                    break;
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[失败] {exception.Message}");
        }
    }
}
finally
{
    Directory.Delete(workspace, recursive: true);
}
