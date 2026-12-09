using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = Environment.CurrentDirectory,
});
var settings = WorkshopSettings.FromConfiguration(builder.Configuration);
string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-capstone-{Guid.NewGuid():N}.sqlite");

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(new SqliteWorkOrderStore(databasePath));
builder.Services.AddSingleton<WorkshopRunner>();

using IHost host = builder.Build();
using var cancellation = new CancellationTokenSource();
ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};
Console.CancelKeyPress += cancelHandler;

try
{
    WorkshopRunner runner = host.Services.GetRequiredService<WorkshopRunner>();
    IReadOnlyList<WorkOrderRecord> records = await runner.RunAsync(cancellation.Token);
    Console.WriteLine($"[通过] 综合实训完成：{records.Count} 条工单已写入临时 SQLite 数据库。");
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    host.Services.GetRequiredService<ILogger<WorkshopRunner>>()
        .LogWarning("综合实训收到取消信号；未提交尚未开始的工单写入。");
    Environment.ExitCode = 1;
}
catch (Exception exception)
{
    host.Services.GetRequiredService<ILogger<WorkshopRunner>>()
        .LogError(exception, "综合实训失败；请检查配置、依赖和 SQLite 错误详情。");
    Environment.ExitCode = 1;
}
finally
{
    Console.CancelKeyPress -= cancelHandler;
    if (File.Exists(databasePath))
        File.Delete(databasePath);
}
